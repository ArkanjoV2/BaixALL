using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BaixALL.App.Infrastructure;
using BaixALL.App.Models;

namespace BaixALL.App.Services;

public class YouTubeSessionService : IYouTubeSessionService
{
    private const string HttpOnlyPrefix = "#HttpOnly_";

    private static readonly byte[] DpapiEntropy =
        Encoding.UTF8.GetBytes("BaixALL.YouTubeSession.DPAPI.v1");

    private static readonly HashSet<string> KnownAuthCookieNames = new(StringComparer.Ordinal)
    {
        "SAPISID",
        "APISID",
        "SSID",
        "HSID",
        "SID",
        "LOGIN_INFO",
        "__Secure-1PSID",
        "__Secure-3PSID",
        "__Secure-1PAPISID",
        "__Secure-3PAPISID"
    };

    private readonly ISettingsService _settingsService;
    private readonly ILoggerService? _logger;
    private readonly string _encryptedStorePath;
    private readonly string _ephemeralTempFolder;
    private readonly Func<bool>? _firefoxDetectorOverride;
    private readonly object _syncLock = new();

    public event EventHandler? SessionChanged;

    public YouTubeSessionService(
        ISettingsService settingsService,
        ILoggerService? logger = null,
        string? encryptedStorePath = null,
        string? ephemeralTempFolder = null,
        Func<bool>? firefoxDetectorOverride = null)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _logger = logger;
        _encryptedStorePath = encryptedStorePath ?? AppConstants.YouTubeEncryptedCookiesPath;
        _ephemeralTempFolder = ephemeralTempFolder ?? AppConstants.EphemeralCookiesTempFolder;
        _firefoxDetectorOverride = firefoxDetectorOverride;

        CleanupStaleEphemeralFiles();
    }

    public YouTubeSessionMode CurrentMode
    {
        get
        {
            lock (_syncLock)
            {
                var mode = _settingsService.Settings.YouTubeSessionMode;
                if (mode == YouTubeSessionMode.ImportedCookies && !File.Exists(_encryptedStorePath))
                {
                    return YouTubeSessionMode.None;
                }
                return mode;
            }
        }
    }

    public bool HasActiveSession => CurrentMode != YouTubeSessionMode.None;

    public int ImportedCookieCount
    {
        get
        {
            lock (_syncLock)
            {
                return CurrentMode == YouTubeSessionMode.ImportedCookies
                    ? _settingsService.Settings.ImportedYouTubeCookieCount
                    : 0;
            }
        }
    }

    public bool IsFirefoxDetected()
    {
        if (_firefoxDetectorOverride != null)
        {
            return _firefoxDetectorOverride();
        }

        try
        {
            var appDataProfiles = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Mozilla", "Firefox", "Profiles");

            bool hasProfileFolder = Directory.Exists(appDataProfiles) &&
                                    Directory.EnumerateDirectories(appDataProfiles).Any();

            var candidateExes = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Mozilla Firefox", "firefox.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Mozilla Firefox", "firefox.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mozilla Firefox", "firefox.exe")
            };

            bool hasExe = candidateExes.Any(File.Exists);
            return hasProfileFolder && hasExe;
        }
        catch
        {
            return false;
        }
    }

    public string GetStatusSummary()
    {
        var mode = CurrentMode;
        return mode switch
        {
            YouTubeSessionMode.ImportedCookies =>
                $"Conectada via cookies protegidos por DPAPI ({ImportedCookieCount} cookie(s) do YouTube/Google)",
            YouTubeSessionMode.FirefoxBrowser =>
                "Conectada via perfil local do Firefox (somente para links do YouTube)",
            _ =>
                "Desconectada — Modo público padrão (nenhum cookie é enviado)"
        };
    }

    public YouTubeSessionImportResult ImportCookiesFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new YouTubeSessionImportResult(
                false, 0, 0, false,
                "O arquivo selecionado não foi encontrado.");
        }

        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Length == 0)
        {
            return new YouTubeSessionImportResult(
                false, 0, 0, false,
                "O arquivo selecionado está vazio.");
        }

        if (fileInfo.Length > 8 * 1024 * 1024)
        {
            return new YouTubeSessionImportResult(
                false, 0, 0, false,
                "O arquivo selecionado excede o limite de segurança (8 MB) para um arquivo cookies.txt.");
        }

        string content;
        try
        {
            content = File.ReadAllText(filePath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            _logger?.Warning($"Falha ao abrir arquivo de cookies selecionado pelo usuário ({ex.GetType().Name}).");
            return new YouTubeSessionImportResult(
                false, 0, 0, false,
                "Não foi possível ler o arquivo selecionado. Verifique as permissões do arquivo.");
        }

        return ImportNetscapeCookiesText(content);
    }

    public YouTubeSessionImportResult ImportNetscapeCookiesText(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return new YouTubeSessionImportResult(
                false, 0, 0, false,
                "Nenhum conteúdo foi encontrado. Copie os cookies no formato Netscape (cookies.txt) e tente novamente.");
        }

        var acceptedLines = new List<string>();
        int filteredOutCount = 0;
        bool hasAuthCookies = false;

        var lines = rawText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd();
            if (string.IsNullOrWhiteSpace(line))
                continue;

            bool isHttpOnlyLine = line.StartsWith(HttpOnlyPrefix, StringComparison.OrdinalIgnoreCase);
            if (!isHttpOnlyLine && line.TrimStart().StartsWith('#'))
            {
                // Comentário normal do cabeçalho Netscape
                continue;
            }

            var parts = line.Split('\t');
            if (parts.Length < 7)
            {
                continue;
            }

            var rawDomainCol = isHttpOnlyLine
                ? parts[0][HttpOnlyPrefix.Length..]
                : parts[0];

            var includeSubdomains = parts[1].Trim();
            var path = parts[2].Trim();
            var secure = parts[3].Trim();
            var expiryStr = parts[4].Trim();
            var cookieName = parts[5].Trim();
            var cookieValue = parts[6];

            if ((!includeSubdomains.Equals("TRUE", StringComparison.OrdinalIgnoreCase) &&
                 !includeSubdomains.Equals("FALSE", StringComparison.OrdinalIgnoreCase)) ||
                (!secure.Equals("TRUE", StringComparison.OrdinalIgnoreCase) &&
                 !secure.Equals("FALSE", StringComparison.OrdinalIgnoreCase)) ||
                !long.TryParse(expiryStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ||
                string.IsNullOrWhiteSpace(path) ||
                string.IsNullOrWhiteSpace(cookieName) ||
                ContainsControlCharacters(cookieName) ||
                ContainsControlCharacters(cookieValue))
            {
                continue;
            }

            if (!IsAllowedYouTubeAuthDomain(rawDomainCol))
            {
                filteredOutCount++;
                continue;
            }

            if (KnownAuthCookieNames.Contains(cookieName))
            {
                hasAuthCookies = true;
            }

            var normalizedDomainCol = isHttpOnlyLine
                ? HttpOnlyPrefix + rawDomainCol.Trim()
                : rawDomainCol.Trim();

            acceptedLines.Add(string.Join(
                "\t",
                normalizedDomainCol,
                includeSubdomains.ToUpperInvariant(),
                path,
                secure.ToUpperInvariant(),
                expiryStr,
                cookieName,
                cookieValue));
        }

        if (acceptedLines.Count == 0)
        {
            var reason = filteredOutCount > 0
                ? $"Foram encontrados {filteredOutCount} cookie(s) de outros sites, mas nenhum cookie válido de youtube.com ou google.com. Exporte os cookies estando na aba do YouTube."
                : "O texto informado não está no formato Netscape (cookies.txt). Use o botão 'Copy' ou 'Export' de uma extensão local de cookies na aba do YouTube.";

            return new YouTubeSessionImportResult(false, 0, filteredOutCount, false, reason);
        }

        var netscapeBuilder = new StringBuilder();
        netscapeBuilder.Append("# Netscape HTTP Cookie File\n");
        netscapeBuilder.Append("# Filtered and protected by BaixALL\n\n");
        foreach (var entry in acceptedLines)
        {
            netscapeBuilder.Append(entry).Append('\n');
        }

        var plainBytes = Encoding.UTF8.GetBytes(netscapeBuilder.ToString());
        try
        {
            var encryptedBytes = ProtectedData.Protect(
                plainBytes,
                DpapiEntropy,
                DataProtectionScope.CurrentUser);

            lock (_syncLock)
            {
                var dir = Path.GetDirectoryName(_encryptedStorePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var tempStore = _encryptedStorePath + ".tmp";
                File.WriteAllBytes(tempStore, encryptedBytes);
                File.Move(tempStore, _encryptedStorePath, overwrite: true);

                _settingsService.Settings.YouTubeSessionMode = YouTubeSessionMode.ImportedCookies;
                _settingsService.Settings.ImportedYouTubeCookieCount = acceptedLines.Count;
                _settingsService.Settings.YouTubeSessionUpdatedAtUtc = DateTime.UtcNow.ToString("O");
                _settingsService.SaveSettings();
            }

            _logger?.Info($"Sessão opcional do YouTube configurada localmente via DPAPI ({acceptedLines.Count} cookies aceitos, {filteredOutCount} de outros domínios descartados).");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
            netscapeBuilder.Clear();
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);

        var filteredNote = filteredOutCount > 0
            ? $" ({filteredOutCount} cookie(s) de outros sites foram descartados automaticamente por segurança.)"
            : string.Empty;

        if (!hasAuthCookies)
        {
            return new YouTubeSessionImportResult(
                true,
                acceptedLines.Count,
                filteredOutCount,
                false,
                $"Foram importados {acceptedLines.Count} cookie(s), porém não foram identificados cookies de conta logada (como LOGIN_INFO ou SAPISID). Caso o bloqueio continue, confirme se você fez login no YouTube antes de exportar.{filteredNote}");
        }

        return new YouTubeSessionImportResult(
            true,
            acceptedLines.Count,
            filteredOutCount,
            true,
            $"Sessão do YouTube conectada e criptografada com sucesso ({acceptedLines.Count} cookies válidos).{filteredNote}");
    }

    public bool EnableFirefoxSession(out string message)
    {
        if (!IsFirefoxDetected())
        {
            message = "Nenhum perfil instalado do Mozilla Firefox foi detectado neste Windows. Utilize a opção de Colar ou Importar cookies.txt (compatível com Chrome, Edge, Brave, Opera e Firefox).";
            return false;
        }

        lock (_syncLock)
        {
            EphemeralCookieLease.WipeAndDeleteFile(_encryptedStorePath);
            _settingsService.Settings.YouTubeSessionMode = YouTubeSessionMode.FirefoxBrowser;
            _settingsService.Settings.ImportedYouTubeCookieCount = 0;
            _settingsService.Settings.YouTubeSessionUpdatedAtUtc = DateTime.UtcNow.ToString("O");
            _settingsService.SaveSettings();
        }

        _logger?.Info("Sessão opcional do YouTube ativada pelo usuário via perfil local do Firefox.");
        SessionChanged?.Invoke(this, EventArgs.Empty);

        message = "Sessão do Firefox ativada para o YouTube! Certifique-se de estar logado no YouTube pelo Firefox.";
        return true;
    }

    public void ClearSession()
    {
        lock (_syncLock)
        {
            EphemeralCookieLease.WipeAndDeleteFile(_encryptedStorePath);
            CleanupStaleEphemeralFiles();

            _settingsService.Settings.YouTubeSessionMode = YouTubeSessionMode.None;
            _settingsService.Settings.ImportedYouTubeCookieCount = 0;
            _settingsService.Settings.YouTubeSessionUpdatedAtUtc = null;
            _settingsService.SaveSettings();
        }

        _logger?.Info("Sessão opcional do YouTube desconectada e removida do disco.");
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public EphemeralCookieLease? TryAcquireLeaseForPlatform(PlatformType platform)
    {
        // Garantia estrita de escopo: NUNCA fornecer sessão para plataformas que não sejam YouTube.
        if (platform != PlatformType.YouTube)
        {
            return null;
        }

        lock (_syncLock)
        {
            var mode = CurrentMode;
            if (mode == YouTubeSessionMode.None)
            {
                return null;
            }

            if (mode == YouTubeSessionMode.FirefoxBrowser)
            {
                return EphemeralCookieLease.ForBrowser("firefox");
            }

            if (mode == YouTubeSessionMode.ImportedCookies)
            {
                if (!File.Exists(_encryptedStorePath))
                {
                    return null;
                }

                byte[]? plainBytes = null;
                try
                {
                    var encryptedBytes = File.ReadAllBytes(_encryptedStorePath);
                    plainBytes = ProtectedData.Unprotect(
                        encryptedBytes,
                        DpapiEntropy,
                        DataProtectionScope.CurrentUser);

                    Directory.CreateDirectory(_ephemeralTempFolder);
                    var ephemeralPath = Path.Combine(_ephemeralTempFolder, $"yt_lease_{Guid.NewGuid():N}.txt");
                    File.WriteAllBytes(ephemeralPath, plainBytes);
                    return EphemeralCookieLease.ForTempFile(ephemeralPath);
                }
                catch (Exception ex)
                {
                    _logger?.Warning($"Não foi possível descriptografar a sessão local do YouTube ({ex.GetType().Name}). Sessão ignorada.");
                    return null;
                }
                finally
                {
                    if (plainBytes != null)
                    {
                        CryptographicOperations.ZeroMemory(plainBytes);
                    }
                }
            }

            return null;
        }
    }

    public static bool IsAllowedYouTubeAuthDomain(string? domainColumn)
    {
        if (string.IsNullOrWhiteSpace(domainColumn))
        {
            return false;
        }

        var clean = domainColumn.Trim().TrimStart('.').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(clean))
        {
            return false;
        }

        return clean == "youtube.com" ||
               clean.EndsWith(".youtube.com", StringComparison.Ordinal) ||
               clean == "google.com" ||
               clean.EndsWith(".google.com", StringComparison.Ordinal) ||
               clean == "googlevideo.com" ||
               clean.EndsWith(".googlevideo.com", StringComparison.Ordinal) ||
               clean == "youtu.be";
    }

    private static bool ContainsControlCharacters(string value)
    {
        foreach (var ch in value)
        {
            if (char.IsControl(ch))
                return true;
        }
        return false;
    }

    private void CleanupStaleEphemeralFiles()
    {
        try
        {
            if (!Directory.Exists(_ephemeralTempFolder))
                return;

            foreach (var file in Directory.GetFiles(_ephemeralTempFolder))
            {
                EphemeralCookieLease.WipeAndDeleteFile(file);
            }
        }
        catch { }
    }
}
