using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BaixALL.App.Models;
using BaixALL.App.Services;
using BaixALL.App.ViewModels;
using Xunit;

namespace BaixALL.Tests;

public class YouTubeSessionAndRecoveryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _settingsPath;
    private readonly string _encryptedStorePath;
    private readonly string _ephemeralTempDir;
    private readonly string _historyPath;

    public YouTubeSessionAndRecoveryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"baixall_ytsess_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _settingsPath = Path.Combine(_tempDir, "settings.json");
        _encryptedStorePath = Path.Combine(_tempDir, "auth", "yt_session.dpapi");
        _ephemeralTempDir = Path.Combine(_tempDir, "auth", "tmp");
        _historyPath = Path.Combine(_tempDir, "history.json");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch { }
    }

    [Fact]
    public void YouTubeSessionService_DefaultsToDisconnectedPublicMode()
    {
        var settings = new SettingsService(settingsFilePath: _settingsPath);
        var svc = new YouTubeSessionService(settings, encryptedStorePath: _encryptedStorePath, ephemeralTempFolder: _ephemeralTempDir);

        Assert.Equal(YouTubeSessionMode.None, svc.CurrentMode);
        Assert.False(svc.HasActiveSession);
        Assert.Equal(0, svc.ImportedCookieCount);
        Assert.Null(svc.TryAcquireLeaseForPlatform(PlatformType.YouTube));
    }

    [Fact]
    public void ImportNetscapeCookiesText_FiltersNonYouTubeDomains_PreservesHttpOnly_EncryptsWithDpapi_AndWipesEphemeralLease()
    {
        var settings = new SettingsService(settingsFilePath: _settingsPath);
        var svc = new YouTubeSessionService(settings, encryptedStorePath: _encryptedStorePath, ephemeralTempFolder: _ephemeralTempDir);

        const string sampleCookies =
            "# Netscape HTTP Cookie File\n" +
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\tPREF\ttz=America.Sao_Paulo\n" +
            "#HttpOnly_.youtube.com\tTRUE\t/\tTRUE\t1893456000\tLOGIN_INFO\tFAKE_YT_LOGIN_TOKEN_ABC123\n" +
            "#HttpOnly_.google.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-1PSID\tFAKE_GOOGLE_PSID_XYZ789\n" +
            ".google.com\tTRUE\t/\tTRUE\t1893456000\tSAPISID\tFAKE_SAPISID_VALUE\n" +
            ".instagram.com\tTRUE\t/\tTRUE\t1893456000\tsessionid\tIG_SECRET_SHOULD_BE_DROPPED\n" +
            ".tiktok.com\tTRUE\t/\tTRUE\t1893456000\tsessionid_ss\tTT_SECRET_SHOULD_BE_DROPPED\n" +
            ".evilyoutube.com\tTRUE\t/\tTRUE\t1893456000\tSID\tSPOOFED_DOMAIN_SHOULD_BE_DROPPED\n" +
            ".x.com\tTRUE\t/\tTRUE\t1893456000\tauth_token\tX_SECRET_SHOULD_BE_DROPPED\n";

        var importResult = svc.ImportNetscapeCookiesText(sampleCookies);

        Assert.True(importResult.Success);
        Assert.True(importResult.HasAuthCookies);
        Assert.Equal(4, importResult.AcceptedCookieCount);
        Assert.Equal(4, importResult.FilteredOutCount);
        Assert.Equal(YouTubeSessionMode.ImportedCookies, svc.CurrentMode);
        Assert.True(svc.HasActiveSession);
        Assert.True(File.Exists(_encryptedStorePath));

        // Confirma que o arquivo persistido em disco está criptografado via DPAPI (não contém texto plano)
        var rawDiskText = Encoding.UTF8.GetString(File.ReadAllBytes(_encryptedStorePath));
        Assert.DoesNotContain("FAKE_YT_LOGIN_TOKEN_ABC123", rawDiskText);
        Assert.DoesNotContain("FAKE_GOOGLE_PSID_XYZ789", rawDiskText);
        Assert.DoesNotContain("Netscape HTTP Cookie File", rawDiskText);

        // Garantia estrita de escopo: NUNCA retorna sessão para Instagram, Twitter, TikTok ou Unknown
        Assert.Null(svc.TryAcquireLeaseForPlatform(PlatformType.Instagram));
        Assert.Null(svc.TryAcquireLeaseForPlatform(PlatformType.Twitter));
        Assert.Null(svc.TryAcquireLeaseForPlatform(PlatformType.TikTok));
        Assert.Null(svc.TryAcquireLeaseForPlatform(PlatformType.Unknown));

        // Adquire lease efêmero para YouTube, verifica conteúdo filtrado e limpeza imediata no Dispose
        string? ephemeralPath;
        using (var lease = svc.TryAcquireLeaseForPlatform(PlatformType.YouTube))
        {
            Assert.NotNull(lease);
            Assert.Null(lease!.BrowserName);
            Assert.False(string.IsNullOrWhiteSpace(lease.TempCookiesFilePath));
            ephemeralPath = lease.TempCookiesFilePath;
            Assert.True(File.Exists(ephemeralPath));

            var decryptedContent = File.ReadAllText(ephemeralPath!);
            Assert.Contains("# Netscape HTTP Cookie File", decryptedContent);
            Assert.Contains("#HttpOnly_.youtube.com\tTRUE\t/\tTRUE\t1893456000\tLOGIN_INFO\tFAKE_YT_LOGIN_TOKEN_ABC123", decryptedContent);
            Assert.Contains("#HttpOnly_.google.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-1PSID\tFAKE_GOOGLE_PSID_XYZ789", decryptedContent);
            Assert.DoesNotContain("IG_SECRET_SHOULD_BE_DROPPED", decryptedContent);
            Assert.DoesNotContain("TT_SECRET_SHOULD_BE_DROPPED", decryptedContent);
            Assert.DoesNotContain("SPOOFED_DOMAIN_SHOULD_BE_DROPPED", decryptedContent);
            Assert.DoesNotContain("X_SECRET_SHOULD_BE_DROPPED", decryptedContent);
        }

        Assert.False(File.Exists(ephemeralPath));

        // ClearSession apaga o arquivo DPAPI e restaura o modo público
        svc.ClearSession();
        Assert.False(File.Exists(_encryptedStorePath));
        Assert.Equal(YouTubeSessionMode.None, svc.CurrentMode);
        Assert.False(svc.HasActiveSession);
    }

    [Fact]
    public void ImportNetscapeCookiesText_RejectsInvalidTextOrForeignOnlyCookies_AndWarnsWhenNoAuthCookiesPresent()
    {
        var settings = new SettingsService(settingsFilePath: _settingsPath);
        var svc = new YouTubeSessionService(settings, encryptedStorePath: _encryptedStorePath, ephemeralTempFolder: _ephemeralTempDir);

        var urlPaste = svc.ImportNetscapeCookiesText("https://www.youtube.com/watch?v=JBl3zhHpnzo");
        Assert.False(urlPaste.Success);
        Assert.False(File.Exists(_encryptedStorePath));

        var foreignOnly = svc.ImportNetscapeCookiesText(".instagram.com\tTRUE\t/\tTRUE\t1893456000\tsessionid\tabc");
        Assert.False(foreignOnly.Success);
        Assert.Equal(1, foreignOnly.FilteredOutCount);
        Assert.False(File.Exists(_encryptedStorePath));

        var visitorOnly = svc.ImportNetscapeCookiesText(".youtube.com\tTRUE\t/\tTRUE\t1893456000\tVISITOR_INFO1_LIVE\txyz");
        Assert.True(visitorOnly.Success);
        Assert.False(visitorOnly.HasAuthCookies);
        Assert.Equal(1, visitorOnly.AcceptedCookieCount);
    }

    [Fact]
    public void EnableFirefoxSession_RespectsFirefoxDetection_AndScopesStrictlyToYouTube()
    {
        var settings = new SettingsService(settingsFilePath: _settingsPath);

        var svcWithoutFirefox = new YouTubeSessionService(
            settings,
            encryptedStorePath: _encryptedStorePath,
            ephemeralTempFolder: _ephemeralTempDir,
            firefoxDetectorOverride: () => false);

        Assert.False(svcWithoutFirefox.EnableFirefoxSession(out var missingMsg));
        Assert.Contains("Firefox", missingMsg);
        Assert.Equal(YouTubeSessionMode.None, svcWithoutFirefox.CurrentMode);

        var svcWithFirefox = new YouTubeSessionService(
            settings,
            encryptedStorePath: _encryptedStorePath,
            ephemeralTempFolder: _ephemeralTempDir,
            firefoxDetectorOverride: () => true);

        Assert.True(svcWithFirefox.EnableFirefoxSession(out _));
        Assert.Equal(YouTubeSessionMode.FirefoxBrowser, svcWithFirefox.CurrentMode);
        Assert.Null(svcWithFirefox.TryAcquireLeaseForPlatform(PlatformType.TikTok));
        Assert.Null(svcWithFirefox.TryAcquireLeaseForPlatform(PlatformType.Instagram));

        using var ytLease = svcWithFirefox.TryAcquireLeaseForPlatform(PlatformType.YouTube);
        Assert.NotNull(ytLease);
        Assert.Equal("firefox", ytLease!.BrowserName);
        Assert.Null(ytLease.TempCookiesFilePath);
    }

    [Fact]
    public void YtDlpErrorClassifier_HandlesActiveSessionAntiBot_BrowserCookieFailures_AndRedactsSessionFilePaths()
    {
        var expiredSession = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: "ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm youre not a bot.",
            HasActiveYouTubeSession: true));

        Assert.Equal(YtDlpErrorKind.YouTubeAntiBot, expiredSession.Kind);
        Assert.Equal(YtDlpErrorClassifier.YouTubeAntiBotWithSessionMessage, expiredSession.UserMessage);

        var firefoxLock = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: "ERROR: could not find firefox cookies database in C:\\Users\\test",
            HasActiveYouTubeSession: true));

        Assert.Equal(YtDlpErrorKind.BrowserCookieReadFailure, firefoxLock.Kind);
        Assert.Equal(YtDlpErrorClassifier.BrowserCookieReadFailureMessage, firefoxLock.UserMessage);

        var sanitized = YtDlpErrorClassifier.SanitizeForLog(
            "cmd: yt-dlp --cookies \"C:\\Users\\Usuario\\AppData\\Local\\BaixALL\\auth\\tmp\\yt_lease_0123456789abcdef.txt\" failed");
        Assert.DoesNotContain("yt_lease_", sanitized);
        Assert.Contains("[REDACTED]", sanitized);
    }

    [Fact]
    public async Task Camada1_StartupSilentUpdateCheck_AndOneClickRecovery_WorkCorrectly()
    {
        var settings = new SettingsService(settingsFilePath: _settingsPath);
        settings.Settings.AutoCheckUpdates = true;
        settings.Settings.AutoUpdateYtDlpOnStartup = false;

        var sessionService = new YouTubeSessionService(
            settings,
            encryptedStorePath: _encryptedStorePath,
            ephemeralTempFolder: _ephemeralTempDir,
            firefoxDetectorOverride: () => true);

        var classification = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: "ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm youre not a bot."));

        var fakeYtDlp = new ConfigurableYtDlpService { NextError = new YtDlpErrorException(classification) };
        var formatService = new FormatSelectionService();
        var platformService = new PlatformService();
        var analysisService = new MediaAnalysisService(fakeYtDlp, formatService, platformService);
        var historyService = new HistoryService(historyFilePath: _historyPath);
        var dispatcher = new ImmediateDispatcherService();
        var downloadService = new DownloadService(fakeYtDlp, historyService, settings, dispatcher);
        var depManager = new FakeDepManager();
        var updateService = new TrackingUpdateService { HasYtDlpUpdate = true, LatestTag = "2026.12.26" };

        var vm = new MainViewModel(
            analysisService,
            formatService,
            downloadService,
            settings,
            depManager,
            updateService,
            historyService,
            dispatcher: dispatcher,
            platformService: platformService,
            mediaAnalysisService: analysisService,
            youTubeSessionService: sessionService);

        vm.DependenciesReady = true;

        // 1. Checagem silenciosa no startup detecta nova versão sem atualizar forçadamente (AutoUpdateYtDlpOnStartup = false)
        await vm.RunSilentStartupUpdateCheckAsync();
        Assert.True(vm.IsYtDlpUpdateAvailable);
        Assert.Equal("2026.12.26", vm.LatestYtDlpVersion);
        Assert.True(vm.ShowBannerQuickUpdateButton);
        Assert.Equal(0, updateService.UpdateCalls);

        // 2. Quando AutoUpdateYtDlpOnStartup = true e sem downloads ativos, atualiza automaticamente
        settings.Settings.AutoUpdateYtDlpOnStartup = true;
        await vm.RunSilentStartupUpdateCheckAsync();
        Assert.Equal(1, updateService.UpdateCalls);
        Assert.False(vm.IsYtDlpUpdateAvailable);

        // 3. Análise que falha com YouTubeAntiBot ativa ações rápidas no banner
        vm.UrlInput = "https://www.youtube.com/watch?v=JBl3zhHpnzo";
        await vm.AnalyzeCommand.ExecuteAsync(null);
        Assert.True(vm.IsYouTubeAntiBotContext);
        Assert.True(vm.ShowBannerQuickUpdateButton);

        // 4. Assistente de sessão: colar cookies atualiza estado da UI imediatamente
        vm.OpenYouTubeSessionAssistant();
        Assert.True(vm.IsYouTubeSessionAssistantVisible);
        var pasteRes = vm.ImportYouTubeCookiesTextInternal(
            "#HttpOnly_.youtube.com\tTRUE\t/\tTRUE\t1893456000\tLOGIN_INFO\tTOKEN123");
        Assert.True(pasteRes.Success);
        Assert.True(vm.HasActiveYouTubeSession);
        Assert.Equal("Success", vm.SessionAssistantFeedbackType);

        // 5. Falha YouTubeAntiBot na fila marca item com IsYouTubeAntiBotError = true, e RetryQueueItem reenfileira com sucesso
        var failedItem = downloadService.EnqueueDownload(new DownloadRequest
        {
            VideoId = "JBl3zhHpnzo",
            VideoUrl = "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            VideoTitle = "Video AntiBot",
            DestinationFolder = _tempDir,
            Platform = PlatformType.YouTube,
            Format = new FormatOption { Label = "1080p", FormatSelector = "best" },
            Container = ContainerOption.DefaultOptions[0]
        }, string.Empty);

        var waitDeadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < waitDeadline && failedItem.IsActive)
        {
            await Task.Delay(20);
        }

        Assert.True(failedItem.IsFailed);
        Assert.Equal(YtDlpErrorKind.YouTubeAntiBot, failedItem.ErrorKind);
        Assert.True(failedItem.IsYouTubeAntiBotError);

        // Agora simula que após conectar sessão o download passa a ter sucesso ao clicar em Tentar Novamente
        var dummyOutput = Path.Combine(_tempDir, "Video AntiBot.mp4");
        File.WriteAllBytes(dummyOutput, new byte[] { 1, 2, 3, 4 });
        fakeYtDlp.NextError = null;
        fakeYtDlp.NextOutputFile = dummyOutput;

        vm.RetryQueueItem(failedItem);
        Assert.Single(downloadService.QueueItems);
        var retriedItem = downloadService.QueueItems.First();
        Assert.NotEqual(failedItem.Id, retriedItem.Id);

        waitDeadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < waitDeadline && retriedItem.IsActive)
        {
            await Task.Delay(20);
        }

        Assert.True(retriedItem.IsCompleted);
        Assert.False(retriedItem.IsYouTubeAntiBotError);
    }

    [Fact]
    public async Task RealYtDlp_AcceptsGeneratedEphemeralNetscapeCookieFile_AndYtDlpServiceNeverLeaksSessionToNonYouTube()
    {
        var settings = new SettingsService(settingsFilePath: _settingsPath);
        var svc = new YouTubeSessionService(settings, encryptedStorePath: _encryptedStorePath, ephemeralTempFolder: _ephemeralTempDir);

        var importRes = svc.ImportNetscapeCookiesText(
            "# Netscape HTTP Cookie File\n" +
            "#HttpOnly_.youtube.com\tTRUE\t/\tTRUE\t1893456000\tLOGIN_INFO\tTEST_TOKEN\n" +
            ".google.com\tTRUE\t/\tTRUE\t1893456000\tSAPISID\tTEST_SAPISID\n");
        Assert.True(importRes.Success);

        // 1. Confirma com o binário real do yt-dlp (quando presente no ambiente/CI) que o arquivo efêmero gerado
        // é 100% compatível com o parser MozillaCookieJar do yt-dlp (--cookies + --load-info-json --simulate)
        var ytDlpExe = Environment.GetEnvironmentVariable("BAIXALL_TEST_YTDLP_EXE");
        if (string.IsNullOrWhiteSpace(ytDlpExe) || !File.Exists(ytDlpExe))
        {
            var localTool = BaixALL.App.Infrastructure.AppConstants.YtDlpExe;
            if (File.Exists(localTool))
            {
                ytDlpExe = localTool;
            }
        }

        if (!string.IsNullOrWhiteSpace(ytDlpExe) && File.Exists(ytDlpExe))
        {
            var fixtureJsonPath = Path.Combine(_tempDir, "yt_sim.json");
            File.WriteAllText(fixtureJsonPath, """
            {
              "id": "JBl3zhHpnzo",
              "title": "Cookie Format Compatibility Test",
              "extractor": "youtube",
              "webpage_url": "https://www.youtube.com/watch?v=JBl3zhHpnzo",
              "formats": [
                { "format_id": "18", "url": "https://example.com/v.mp4", "ext": "mp4", "vcodec": "avc1", "acodec": "mp4a" }
              ]
            }
            """);

            string? leaseFile;
            using (var lease = svc.TryAcquireLeaseForPlatform(PlatformType.YouTube))
            {
                Assert.NotNull(lease);
                leaseFile = lease!.TempCookiesFilePath!;
                Assert.True(File.Exists(leaseFile));

                var procResult = await BaixALL.App.Infrastructure.ProcessRunner.RunAsync(
                    ytDlpExe,
                    new[]
                    {
                        "--encoding", "utf-8",
                        "--no-warnings",
                        "--simulate",
                        "--cookies", leaseFile,
                        "--load-info-json", fixtureJsonPath,
                        "--print", "%(id)s"
                    });

                Assert.True(procResult.IsSuccess, $"yt-dlp rejeitou o arquivo Netscape gerado: {procResult.StandardError}");
                Assert.Equal("JBl3zhHpnzo", procResult.StandardOutput.Trim());
            }

            Assert.False(File.Exists(leaseFile));
        }

        // 2. Verifica que YtDlpService nunca cria lease de cookies para URLs de TikTok/Instagram/X,
        // mesmo que DownloadRequest.Platform estivesse incorretamente marcado como YouTube
        var spySession = new SpyYouTubeSessionService(svc);
        var missingExeDep = new FakeDepManagerWithPath(Path.Combine(_tempDir, "nonexistent_ytdlp.exe"));
        var realYtDlpSvc = new YtDlpService(missingExeDep, youTubeSessionService: spySession);

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            realYtDlpSvc.GetMetadataJsonAsync("https://www.tiktok.com/@user/video/7707063215498399006"));
        Assert.Equal(0, spySession.AcquireCalls);

        // Mesmo quando o processo falha logo em seguida para URL não-YouTube com executável existente,
        // AcquireYouTubeSessionLeaseIfEligible bloqueia antes de consultar o serviço de sessão
        var psExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
        if (File.Exists(psExe))
        {
            var dummyExeDep = new FakeDepManagerWithPath(psExe);
            var ytDlpWithDummyExe = new YtDlpService(dummyExeDep, youTubeSessionService: spySession);

            await Assert.ThrowsAnyAsync<Exception>(() =>
                ytDlpWithDummyExe.DownloadAsync(
                    new DownloadRequest
                    {
                        Platform = PlatformType.YouTube, // Mislabeled de propósito!
                        VideoUrl = "https://www.instagram.com/reel/Chunk8-jurw/",
                        VideoTitle = "Reel",
                        DestinationFolder = _tempDir,
                        Format = new FormatOption { FormatSelector = "best" }
                    },
                    new Progress<DownloadProgressReport>()));

            Assert.Equal(0, spySession.AcquireCalls);
        }
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=JBl3zhHpnzo", true)]
    [InlineData("http://youtube.com/robots.txt", true)]
    [InlineData("file:///C:/Windows/System32/calc.exe", false)]
    [InlineData("cmd.exe /c calc", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("", false)]
    public void TryValidateSafeHttpUri_AllowsOnlyAbsoluteHttpAndHttpsUrls(string input, bool expectedValid)
    {
        var ok = MainViewModel.TryValidateSafeHttpUri(input, out var uri);
        Assert.Equal(expectedValid, ok);
        if (expectedValid)
        {
            Assert.NotNull(uri);
        }
        else
        {
            Assert.Null(uri);
        }
    }

    private sealed class ConfigurableYtDlpService : IYtDlpService
    {
        public Exception? NextError { get; set; }
        public string? NextOutputFile { get; set; }

        public Task<JsonDocument> GetMetadataJsonAsync(string url, CancellationToken ct = default)
        {
            if (NextError != null) return Task.FromException<JsonDocument>(NextError);
            return Task.FromResult(JsonDocument.Parse("{}"));
        }

        public Task<JsonDocument> GetPlaylistMetadataJsonAsync(string playlistUrl, CancellationToken ct = default)
        {
            if (NextError != null) return Task.FromException<JsonDocument>(NextError);
            return Task.FromResult(JsonDocument.Parse("{}"));
        }

        public Task<string> DownloadAsync(DownloadRequest request, IProgress<DownloadProgressReport> progress, CancellationToken ct = default)
        {
            if (NextError != null) return Task.FromException<string>(NextError);
            return Task.FromResult(NextOutputFile ?? string.Empty);
        }
    }

    private sealed class TrackingUpdateService : IUpdateService
    {
        public bool HasYtDlpUpdate { get; set; }
        public string LatestTag { get; set; } = "2026.12.26";
        public int UpdateCalls { get; private set; }

        public Task<UpdateCheckResult> CheckYtDlpUpdateAsync(CancellationToken ct = default)
            => Task.FromResult(new UpdateCheckResult("yt-dlp", "2026.08.19", LatestTag, HasYtDlpUpdate, ""));

        public Task<UpdateCheckResult> CheckDenoUpdateAsync(CancellationToken ct = default)
            => Task.FromResult(new UpdateCheckResult("Deno", "2.0.0", "2.0.0", false, ""));

        public Task<bool> UpdateToolAsync(string toolName, CancellationToken ct = default)
        {
            UpdateCalls++;
            HasYtDlpUpdate = false;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeDepManager : IDependencyManager
    {
        public IReadOnlyList<DependencyItem> GetDependencies() => Array.Empty<DependencyItem>();
        public Task<bool> CheckDependenciesAsync() => Task.FromResult(true);
        public bool AreAllDependenciesInstalled() => true;
        public Task<bool> EnsureAllDependenciesAsync(IProgress<(string ToolName, double Progress, string Status)>? progress = null, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> InstallDependencyByNameAsync(string toolName, IProgress<(string ToolName, double Progress, string Status)>? progress = null, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> UpdateDependencyAsync(string toolName, IProgress<(string ToolName, double Progress, string Status)>? progress = null, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> ValidateDependencyAsync(string toolName) => Task.FromResult(true);
        public string GetYtDlpPath() => "yt-dlp.exe";
        public string GetFFmpegPath() => "ffmpeg.exe";
        public string GetFFprobePath() => "ffprobe.exe";
        public string GetDenoPath() => "deno.exe";
    }

    private sealed class FakeDepManagerWithPath : IDependencyManager
    {
        private readonly string _ytDlpPath;
        public FakeDepManagerWithPath(string ytDlpPath) => _ytDlpPath = ytDlpPath;
        public IReadOnlyList<DependencyItem> GetDependencies() => Array.Empty<DependencyItem>();
        public Task<bool> CheckDependenciesAsync() => Task.FromResult(true);
        public bool AreAllDependenciesInstalled() => true;
        public Task<bool> EnsureAllDependenciesAsync(IProgress<(string ToolName, double Progress, string Status)>? progress = null, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> InstallDependencyByNameAsync(string toolName, IProgress<(string ToolName, double Progress, string Status)>? progress = null, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> UpdateDependencyAsync(string toolName, IProgress<(string ToolName, double Progress, string Status)>? progress = null, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> ValidateDependencyAsync(string toolName) => Task.FromResult(true);
        public string GetYtDlpPath() => _ytDlpPath;
        public string GetFFmpegPath() => "ffmpeg.exe";
        public string GetFFprobePath() => "ffprobe.exe";
        public string GetDenoPath() => "deno.exe";
    }

    private sealed class SpyYouTubeSessionService : IYouTubeSessionService
    {
        private readonly IYouTubeSessionService _inner;
        public int AcquireCalls { get; private set; }
        public SpyYouTubeSessionService(IYouTubeSessionService inner) => _inner = inner;
        public event EventHandler? SessionChanged { add => _inner.SessionChanged += value; remove => _inner.SessionChanged -= value; }
        public YouTubeSessionMode CurrentMode => _inner.CurrentMode;
        public bool HasActiveSession => _inner.HasActiveSession;
        public int ImportedCookieCount => _inner.ImportedCookieCount;
        public bool IsFirefoxDetected() => _inner.IsFirefoxDetected();
        public string GetStatusSummary() => _inner.GetStatusSummary();
        public YouTubeSessionImportResult ImportNetscapeCookiesText(string? rawText) => _inner.ImportNetscapeCookiesText(rawText);
        public YouTubeSessionImportResult ImportCookiesFromFile(string filePath) => _inner.ImportCookiesFromFile(filePath);
        public bool EnableFirefoxSession(out string message) => _inner.EnableFirefoxSession(out message);
        public void ClearSession() => _inner.ClearSession();
        public EphemeralCookieLease? TryAcquireLeaseForPlatform(PlatformType platform)
        {
            AcquireCalls++;
            return _inner.TryAcquireLeaseForPlatform(platform);
        }
    }

    private sealed class ImmediateDispatcherService : IDispatcherService
    {
        public void Invoke(Action action) => action();
        public Task InvokeAsync(Action action)
        {
            action();
            return Task.CompletedTask;
        }
        public Task<T> InvokeAsync<T>(Func<T> func) => Task.FromResult(func());
        public bool CheckAccess() => true;
    }
}
