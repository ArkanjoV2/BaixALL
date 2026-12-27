using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BaixALL.App.Helpers;
using BaixALL.App.Infrastructure;
using BaixALL.App.Models;

namespace BaixALL.App.Services;

public class YtDlpService : IYtDlpService
{
    private readonly IDependencyManager _dependencyManager;
    private readonly ILoggerService? _logger;
    private readonly IYouTubeSessionService? _youTubeSessionService;
    private static readonly PlatformService _platformService = new();
    private static readonly object _fileMoveLock = new();

    public const string ProgressTemplate = "baixall_prog:[%(progress.downloaded_bytes)s/%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s|%(progress._percent_str)s|%(progress.status)s]";

    public YtDlpService(
        IDependencyManager dependencyManager,
        ILoggerService? logger = null,
        IYouTubeSessionService? youTubeSessionService = null)
    {
        _dependencyManager = dependencyManager;
        _logger = logger;
        _youTubeSessionService = youTubeSessionService;
    }

    public async Task<JsonDocument> GetMetadataJsonAsync(string url, CancellationToken ct = default)
    {
        var ytDlpPath = _dependencyManager.GetYtDlpPath();
        if (!File.Exists(ytDlpPath))
        {
            throw new FileNotFoundException("O executável do yt-dlp não está instalado. Verifique as ferramentas.", ytDlpPath);
        }

        var arguments = new List<string>
        {
            "--encoding", "utf-8",
            "-J",
            "--no-playlist",
            "--skip-download",
            "--no-warnings",
            "--no-check-certificates",
            "--ignore-no-formats-error"
        };

        // Adiciona localização do ffmpeg se existir
        var ffmpegDir = Path.GetDirectoryName(_dependencyManager.GetFFmpegPath());
        if (!string.IsNullOrEmpty(ffmpegDir) && Directory.Exists(ffmpegDir))
        {
            arguments.Add("--ffmpeg-location");
            arguments.Add(ffmpegDir);
        }

        var platform = _platformService.DetectPlatform(url);
        using var sessionLease = AcquireYouTubeSessionLeaseIfEligible(platform, url);
        ApplySessionArguments(arguments, sessionLease);

        arguments.Add(url);

        var env = BuildProcessEnvironment();

        _logger?.Info($"Obtendo metadados para URL: {url}");

        var result = await ProcessRunner.RunAsync(
            ytDlpPath,
            arguments,
            environmentVariables: env,
            cancellationToken: ct).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            if (!string.IsNullOrWhiteSpace(result.StandardOutput))
            {
                try
                {
                    var recoveredJson = JsonDocument.Parse(result.StandardOutput);
                    if (recoveredJson.RootElement.TryGetProperty("entries", out _) ||
                        (recoveredJson.RootElement.TryGetProperty("_type", out var t) && t.GetString() == "playlist"))
                    {
                        _logger?.Warning($"yt-dlp retornou exit code não-zero ({result.ExitCode}), mas recuperou JSON estruturado de playlist/coleção.");
                        return recoveredJson;
                    }
                }
                catch
                {
                    // Falha no parse do stdout, prossegue para o erro padrão
                }
            }

            var classification = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
                Platform: platform,
                Url: url,
                StandardError: result.StandardError,
                StandardOutput: result.StandardOutput,
                ExitCode: result.ExitCode,
                Operation: "analyze_video",
                HasActiveYouTubeSession: sessionLease != null));

            _logger?.Error($"Falha ao analisar vídeo [{classification.EffectivePlatform} / {classification.Kind}] (exit {result.ExitCode}). Stderr: {YtDlpErrorClassifier.SanitizeForLog(result.StandardError)} | Stdout: {YtDlpErrorClassifier.SanitizeForLog(TruncateForLog(result.StandardOutput))}");
            throw new YtDlpErrorException(classification);
        }

        try
        {
            var json = JsonDocument.Parse(result.StandardOutput);
            return json;
        }
        catch (JsonException ex)
        {
            _logger?.Error("Falha ao interpretar JSON retornado pelo yt-dlp.", ex);
            throw new InvalidOperationException("Não foi possível interpretar a resposta estruturada do YouTube.", ex);
        }
    }

    public async Task<JsonDocument> GetPlaylistMetadataJsonAsync(string playlistUrl, CancellationToken ct = default)
    {
        var ytDlpPath = _dependencyManager.GetYtDlpPath();
        if (!File.Exists(ytDlpPath))
        {
            throw new FileNotFoundException("O executável do yt-dlp não está instalado. Verifique as ferramentas.", ytDlpPath);
        }

        var arguments = new List<string>
        {
            "--encoding", "utf-8",
            "-J",
            "--flat-playlist",
            "--skip-download",
            "--no-warnings",
            "--no-check-certificates"
        };

        var ffmpegDir = Path.GetDirectoryName(_dependencyManager.GetFFmpegPath());
        if (!string.IsNullOrEmpty(ffmpegDir) && Directory.Exists(ffmpegDir))
        {
            arguments.Add("--ffmpeg-location");
            arguments.Add(ffmpegDir);
        }

        var platform = _platformService.DetectPlatform(playlistUrl);
        using var sessionLease = AcquireYouTubeSessionLeaseIfEligible(platform, playlistUrl);
        ApplySessionArguments(arguments, sessionLease);

        arguments.Add(playlistUrl);

        var env = BuildProcessEnvironment();

        _logger?.Info($"Obtendo metadados estruturados da playlist: {playlistUrl}");

        var result = await ProcessRunner.RunAsync(
            ytDlpPath,
            arguments,
            environmentVariables: env,
            cancellationToken: ct).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            var classification = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
                Platform: platform,
                Url: playlistUrl,
                StandardError: result.StandardError,
                StandardOutput: result.StandardOutput,
                ExitCode: result.ExitCode,
                Operation: "analyze_playlist",
                HasActiveYouTubeSession: sessionLease != null));

            _logger?.Error($"Falha ao analisar playlist [{classification.EffectivePlatform} / {classification.Kind}] (exit {result.ExitCode}). Stderr: {YtDlpErrorClassifier.SanitizeForLog(result.StandardError)} | Stdout: {YtDlpErrorClassifier.SanitizeForLog(TruncateForLog(result.StandardOutput))}");
            throw new YtDlpErrorException(classification);
        }

        try
        {
            var json = JsonDocument.Parse(result.StandardOutput);
            return json;
        }
        catch (JsonException ex)
        {
            _logger?.Error("Falha ao interpretar JSON da playlist retornado pelo yt-dlp.", ex);
            throw new InvalidOperationException("Não foi possível interpretar os dados da playlist do YouTube.", ex);
        }
    }

    public async Task<string> DownloadAsync(
        DownloadRequest request,
        IProgress<DownloadProgressReport> progress,
        CancellationToken ct = default)
    {
        var ytDlpPath = _dependencyManager.GetYtDlpPath();
        if (!File.Exists(ytDlpPath))
        {
            throw new FileNotFoundException("O executável do yt-dlp não está instalado.", ytDlpPath);
        }

        FileHelper.EnsureDirectoryExists(request.DestinationFolder);

        // Cria diretório temporário exclusivo e isolado para este job
        var jobId = Guid.NewGuid().ToString("N");
        var jobTempDir = Path.Combine(Path.GetTempPath(), "BaixALL_Jobs", jobId);
        Directory.CreateDirectory(jobTempDir);

        var outputTemplate = Path.Combine(jobTempDir, "stream.%(ext)s");

        var arguments = new List<string>
        {
            "--encoding", "utf-8",
            "--newline",
            "--no-warnings",
            "--progress-template", ProgressTemplate
        };

        if (request.PlaylistIndex.HasValue && request.PlaylistIndex.Value > 0)
        {
            arguments.Add("--playlist-items");
            arguments.Add(request.PlaylistIndex.Value.ToString());
        }
        else
        {
            arguments.Add("--no-playlist");
        }

        // Aponta para o FFmpeg
        var ffmpegDir = Path.GetDirectoryName(_dependencyManager.GetFFmpegPath());
        if (!string.IsNullOrEmpty(ffmpegDir) && Directory.Exists(ffmpegDir))
        {
            arguments.Add("--ffmpeg-location");
            arguments.Add(ffmpegDir);
        }

        if (request.IsAudioOnly)
        {
            arguments.Add("-f");
            arguments.Add("bestaudio/best");
            arguments.Add("-x");

            if (request.AudioFormat.Id == "mp3")
            {
                arguments.Add("--audio-format");
                arguments.Add("mp3");
                arguments.Add("--audio-quality");
                arguments.Add("0"); // Melhor qualidade VBR MP3 (~320kbps)
            }
            else if (request.AudioFormat.Id == "m4a")
            {
                arguments.Add("--audio-format");
                arguments.Add("m4a");
            }
            else if (request.AudioFormat.Id == "opus")
            {
                arguments.Add("--audio-format");
                arguments.Add("opus");
            }
        }
        else
        {
            // Seleção de formato de vídeo
            arguments.Add("-f");
            arguments.Add(request.Format.FormatSelector);

            if (request.Container != null && !string.IsNullOrWhiteSpace(request.Container.Extension) && request.Container.Id != "auto")
            {
                arguments.Add("--merge-output-format");
                arguments.Add(request.Container.Extension);
                arguments.Add("--remux-video");
                arguments.Add(request.Container.Extension);
            }
            else
            {
                // No modo automático ou padrão, mescla para mp4 ou mkv conforme melhor compatibilidade
                arguments.Add("--merge-output-format");
                arguments.Add("mp4/mkv");
            }
        }

        using var sessionLease = AcquireYouTubeSessionLeaseIfEligible(request.Platform, request.VideoUrl);
        ApplySessionArguments(arguments, sessionLease);

        arguments.Add("-o");
        arguments.Add(outputTemplate);
        arguments.Add(request.VideoUrl);

        var env = BuildProcessEnvironment();

        _logger?.Info($"Iniciando download de '{request.VideoTitle}' no job '{jobId}'");

        progress.Report(new DownloadProgressReport
        {
            Status = DownloadStatus.Preparing,
            StatusMessage = "Preparando conexão...",
            Percentage = 0
        });

        var currentReport = new DownloadProgressReport
        {
            Status = DownloadStatus.Preparing,
            StatusMessage = "Iniciando download..."
        };

        try
        {
            var result = await ProcessRunner.RunAsync(
                ytDlpPath,
                arguments,
                workingDirectory: jobTempDir,
                environmentVariables: env,
                onOutputLine: line =>
                {
                    HandleProgressLine(line, currentReport, progress, request.IsAudioOnly);
                },
                onErrorLine: line =>
                {
                    _logger?.Debug($"yt-dlp stderr: {line}");
                },
                cancellationToken: ct).ConfigureAwait(false);

            if (!result.IsSuccess)
            {
                if (ct.IsCancellationRequested)
                {
                    throw new OperationCanceledException(ct);
                }

                bool isCleanTikTokRequest =
                    request.Platform == PlatformType.TikTok &&
                    !request.IsAudioOnly &&
                    request.Format?.WatermarkStatus == WatermarkStatus.NoWatermark;

                var classification = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
                    Platform: request.Platform,
                    Url: request.VideoUrl,
                    StandardError: result.StandardError,
                    StandardOutput: result.StandardOutput,
                    ExitCode: result.ExitCode,
                    Operation: request.IsAudioOnly ? "download_audio" : "download_video",
                    IsCleanTikTokRequest: isCleanTikTokRequest,
                    HasActiveYouTubeSession: sessionLease != null));

                _logger?.Error($"Falha no download [{classification.EffectivePlatform} / {classification.Kind}] (exit {result.ExitCode}). Stderr: {YtDlpErrorClassifier.SanitizeForLog(result.StandardError)} | Stdout: {YtDlpErrorClassifier.SanitizeForLog(TruncateForLog(result.StandardOutput))}");
                throw new YtDlpErrorException(classification);
            }

            // Localiza o arquivo final resultante dentro do diretório temporário do job
            var generatedFiles = Directory.GetFiles(jobTempDir)
                .Where(f => !f.EndsWith(".part", StringComparison.OrdinalIgnoreCase) &&
                            !f.EndsWith(".ytdl", StringComparison.OrdinalIgnoreCase) &&
                            !f.EndsWith(".temp", StringComparison.OrdinalIgnoreCase) &&
                            !f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var producedFile = generatedFiles.FirstOrDefault();
            if (producedFile == null || !File.Exists(producedFile))
            {
                throw new FileNotFoundException("O arquivo resultante não foi localizado no diretório de processamento.", jobTempDir);
            }

            var actualExtension = Path.GetExtension(producedFile).TrimStart('.');
            if (string.IsNullOrWhiteSpace(actualExtension))
            {
                actualExtension = request.IsAudioOnly
                    ? (request.AudioFormat?.Extension ?? "mp3")
                    : ((request.Container?.Id == "auto" || string.IsNullOrWhiteSpace(request.Container?.Extension)) ? "mp4" : request.Container.Extension);
            }

            // Garante nome de arquivo único e atômico, eliminando race conditions entre downloads concorrentes
            string finalDestinationPath;
            lock (_fileMoveLock)
            {
                finalDestinationPath = FileHelper.GetUniqueFilePath(
                    request.DestinationFolder,
                    request.VideoTitle,
                    actualExtension);

                File.Move(producedFile, finalDestinationPath, overwrite: false);
            }

            progress.Report(new DownloadProgressReport
            {
                Status = DownloadStatus.Completed,
                StatusMessage = "Download concluído!",
                Percentage = 100
            });

            _logger?.Info($"Download concluído com sucesso: {finalDestinationPath}");
            return finalDestinationPath;
        }
        catch (OperationCanceledException)
        {
            _logger?.Warning($"Download de '{request.VideoTitle}' cancelado pelo usuário.");
            progress.Report(new DownloadProgressReport
            {
                Status = DownloadStatus.Canceled,
                StatusMessage = "Download cancelado.",
                Percentage = 0
            });
            throw;
        }
        catch (Exception ex)
        {
            progress.Report(new DownloadProgressReport
            {
                Status = DownloadStatus.Error,
                StatusMessage = ex.Message,
                Percentage = 0
            });
            throw;
        }
        finally
        {
            try
            {
                if (Directory.Exists(jobTempDir))
                {
                    Directory.Delete(jobTempDir, recursive: true);
                }
            }
            catch { }
        }
    }

    public static bool ParseProgressLine(string line, out long downloaded, out long? total, out double speed, out double? eta, out double percent, out string status)
    {
        downloaded = 0;
        total = null;
        speed = 0;
        eta = null;
        percent = 0;
        status = string.Empty;

        if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("baixall_prog:[") || !line.EndsWith("]"))
            return false;

        var inside = line.Substring(14, line.Length - 15);
        var parts = inside.Split('|');
        if (parts.Length < 5) return false;

        // 1. Downloaded / Total
        var sizePart = parts[0];
        var sizeTokens = sizePart.Split('/');
        if (sizeTokens.Length >= 1 && long.TryParse(sizeTokens[0], NumberStyles.Any, CultureInfo.InvariantCulture, out var d))
        {
            downloaded = d;
        }
        if (sizeTokens.Length >= 2 && long.TryParse(sizeTokens[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var t))
        {
            total = t;
        }

        // 2. Speed (bytes/sec)
        if (double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var s))
        {
            speed = s;
        }

        // 3. ETA (sec)
        if (double.TryParse(parts[2], NumberStyles.Any, CultureInfo.InvariantCulture, out var e))
        {
            eta = e;
        }

        // 4. Percent
        var percentStr = parts[3].Replace("%", "").Trim();
        if (double.TryParse(percentStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var p))
        {
            percent = p;
        }

        // 5. Status
        status = parts[4];

        return true;
    }

    private void HandleProgressLine(
        string line,
        DownloadProgressReport current,
        IProgress<DownloadProgressReport> progress,
        bool isAudioOnly)
    {
        if (ParseProgressLine(line, out var downloaded, out var total, out var speed, out var eta, out var percent, out var ytStatus))
        {
            current.DownloadedBytes = downloaded;
            current.TotalBytes = total;
            current.SpeedBytesPerSec = speed;
            current.EtaSeconds = eta;
            current.Percentage = percent;

            if (ytStatus.Equals("finished", StringComparison.OrdinalIgnoreCase))
            {
                current.Status = DownloadStatus.Finalizing;
                current.StatusMessage = "Finalizando processamento...";
            }
            else
            {
                current.Status = isAudioOnly ? DownloadStatus.DownloadingAudio : DownloadStatus.DownloadingVideo;
                current.StatusMessage = isAudioOnly ? "Baixando áudio..." : "Baixando vídeo...";
            }

            progress.Report(current);
            return;
        }

        // Detecta transições pelo output do yt-dlp / ffmpeg
        if (line.Contains("[Merger]") || line.Contains("Merging formats into"))
        {
            current.Status = DownloadStatus.Merging;
            current.StatusMessage = "Mesclando áudio e vídeo (FFmpeg)...";
            progress.Report(current);
        }
        else if (line.Contains("[ExtractAudio]") || line.Contains("Destination:"))
        {
            current.Status = DownloadStatus.Converting;
            current.StatusMessage = "Convertendo faixa de áudio...";
            progress.Report(current);
        }
        else if (line.Contains("[ffmpeg]") || line.Contains("Fixing"))
        {
            current.Status = DownloadStatus.Finalizing;
            current.StatusMessage = "Ajustando container com FFmpeg...";
            progress.Report(current);
        }
    }

    public static string? FindActualOutputFile(string folder, string baseFileName)
    {
        try
        {
            var files = Directory.GetFiles(folder, $"{baseFileName}.*")
                .Where(f => !f.EndsWith(".part") && !f.EndsWith(".ytdl") && !f.EndsWith(".tmp"))
                .ToList();

            return files.FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private static void CleanupPartialFiles(string folder, string baseFileName)
    {
        try
        {
            if (!Directory.Exists(folder)) return;

            var partialFiles = Directory.GetFiles(folder, $"{baseFileName}*")
                .Where(f => f.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".ytdl", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".temp", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
                            System.Text.RegularExpressions.Regex.IsMatch(f, @"\.f\d+\.[^.]+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase));

            foreach (var file in partialFiles)
            {
                FileHelper.SafeDeleteFile(file);
            }
        }
        catch { }
    }

    private Dictionary<string, string> BuildProcessEnvironment()
    {
        var env = new Dictionary<string, string>
        {
            ["PYTHONUTF8"] = "1",
            ["PYTHONIOENCODING"] = "utf-8"
        };
        var currentPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;

        // Inclui diretórios gerenciados de Deno e FFmpeg no PATH do processo filho
        var denoDir = Path.GetDirectoryName(_dependencyManager.GetDenoPath());
        var ffmpegDir = Path.GetDirectoryName(_dependencyManager.GetFFmpegPath());

        var extraPaths = new List<string>();
        if (!string.IsNullOrEmpty(denoDir) && Directory.Exists(denoDir)) extraPaths.Add(denoDir);
        if (!string.IsNullOrEmpty(ffmpegDir) && Directory.Exists(ffmpegDir)) extraPaths.Add(ffmpegDir);

        if (extraPaths.Any())
        {
            env["PATH"] = string.Join(";", extraPaths) + ";" + currentPath;
        }

        return env;
    }

    private EphemeralCookieLease? AcquireYouTubeSessionLeaseIfEligible(PlatformType expectedPlatform, string? url)
    {
        if (_youTubeSessionService == null ||
            expectedPlatform != PlatformType.YouTube ||
            string.IsNullOrWhiteSpace(url) ||
            _platformService.DetectPlatform(url) != PlatformType.YouTube)
        {
            return null;
        }

        return _youTubeSessionService.TryAcquireLeaseForPlatform(PlatformType.YouTube);
    }

    private static void ApplySessionArguments(List<string> arguments, EphemeralCookieLease? lease)
    {
        if (lease == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(lease.TempCookiesFilePath))
        {
            arguments.Add("--cookies");
            arguments.Add(lease.TempCookiesFilePath);
        }
        else if (!string.IsNullOrWhiteSpace(lease.BrowserName))
        {
            arguments.Add("--cookies-from-browser");
            arguments.Add(lease.BrowserName);
        }
    }

    private static string TruncateForLog(string? text, int maxLength = 2048)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        return text.Length <= maxLength ? text : text[..maxLength] + "...[truncado]";
    }

    public static string ParseYtDlpError(string? rawError, bool isCleanTikTokRequest = false)
    {
        return YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            StandardError: rawError,
            IsCleanTikTokRequest: isCleanTikTokRequest)).UserMessage;
    }

    public static string ParseYtDlpError(
        string? rawError,
        PlatformType platform,
        string? url = null,
        bool isCleanTikTokRequest = false,
        string? standardOutput = null,
        int? exitCode = null,
        string? operation = null)
    {
        return YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: platform,
            Url: url,
            StandardError: rawError,
            StandardOutput: standardOutput,
            ExitCode: exitCode,
            Operation: operation,
            IsCleanTikTokRequest: isCleanTikTokRequest)).UserMessage;
    }
}
