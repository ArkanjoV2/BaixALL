using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BaixALL.App.Infrastructure;
using BaixALL.App.Models;
using BaixALL.App.Services;
using BaixALL.App.ViewModels;
using Xunit;

namespace BaixALL.Tests;

public class YtDlpErrorClassifierTests
{
    private const string ExpectedAntiBotMessage =
        "O YouTube solicitou uma verificação de segurança para esta conexão ou sessão.\n\n" +
        "O BaixALL não consegue concluir essa verificação automaticamente.\n\n" +
        "Aguarde e tente novamente mais tarde. Se o problema persistir, verifique se o vídeo pode ser reproduzido normalmente na mesma conexão e considere testar outra rede confiável.\n\n" +
        "Essa restrição é aplicada pelo próprio YouTube e não significa necessariamente que o vídeo seja privado ou que esteja indisponível.";

    [Theory]
    [InlineData("ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm youre not a bot.\nThis helps protect our community.\nUse --cookies-from-browser or --cookies for the authentication.")]
    [InlineData("ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm you're not a bot. This helps protect our community. Use --cookies-from-browser or --cookies for the authentication.")]
    [InlineData("ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm you\u2019re not a bot. This helps protect our community. Use --cookies-from-browser or --cookies for the authentication.")]
    [InlineData("ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm you\u2018re not a bot.")]
    [InlineData("ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm you\uFFFDre not a bot. Use --cookies-from-browser or --cookies for the authentication.")]
    [InlineData("ERROR: [youtube] JBl3zhHpnzo: SIGN IN   TO\r\nCONFIRM   YOU\u2019RE\n  NOT    A   BOT.")]
    [InlineData("ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm youre not a bot")]
    [InlineData("ERROR: [youtube] JBl3zhHpnzo: Bot detection triggered")]
    [InlineData("ERROR: [youtube] JBl3zhHpnzo: Playability status LOGIN_REQUIRED")]
    public void Classify_YouTubeAntiBotVariants_ReturnsYouTubeAntiBotWithExactMessage(string rawError)
    {
        var result = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: rawError,
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.YouTubeAntiBot, result.Kind);
        Assert.Equal(PlatformType.YouTube, result.EffectivePlatform);
        Assert.Equal(ExpectedAntiBotMessage, result.UserMessage);
        Assert.DoesNotContain("Stories", result.UserMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Instagram", result.UserMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Deno", result.UserMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("atualizar o BaixALL", result.UserMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("trocar", result.UserMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Classify_YouTubeAntiBot_WhenPlatformIsUnknown_DetectsFromYoutubeExtractorTag()
    {
        const string rawError =
            "ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm youre not a bot.\n" +
            "This helps protect our community.\n" +
            "Use --cookies-from-browser or --cookies for the authentication.";

        var result = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.Unknown,
            Url: null,
            StandardError: rawError,
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.YouTubeAntiBot, result.Kind);
        Assert.Equal(PlatformType.YouTube, result.EffectivePlatform);
        Assert.Equal(ExpectedAntiBotMessage, result.UserMessage);
    }

    [Fact]
    public void Classify_IsolatedBotWordOrCookiesFlag_DoesNotTriggerAntiBotOrInstagramStory()
    {
        var cookiesOnlyYouTube = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: "ERROR: [youtube] JBl3zhHpnzo: Use --cookies-from-browser or --cookies for the authentication.",
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.AuthenticationRequired, cookiesOnlyYouTube.Kind);
        Assert.NotEqual(YtDlpErrorKind.YouTubeAntiBot, cookiesOnlyYouTube.Kind);
        Assert.NotEqual(YtDlpErrorKind.InstagramStoryAuthentication, cookiesOnlyYouTube.Kind);
        Assert.DoesNotContain("Stories", cookiesOnlyYouTube.UserMessage, StringComparison.OrdinalIgnoreCase);

        var isolatedBotWordYouTube = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: "ERROR: [youtube] JBl3zhHpnzo: This video is unavailable. bot",
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.VideoUnavailable, isolatedBotWordYouTube.Kind);
        Assert.NotEqual(YtDlpErrorKind.YouTubeAntiBot, isolatedBotWordYouTube.Kind);

        var cookiesOnlyUnknown = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.Unknown,
            Url: null,
            StandardError: "ERROR: Use --cookies-from-browser or --cookies for the authentication.",
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.AuthenticationRequired, cookiesOnlyUnknown.Kind);
        Assert.NotEqual(YtDlpErrorKind.YouTubeAntiBot, cookiesOnlyUnknown.Kind);
        Assert.NotEqual(YtDlpErrorKind.InstagramStoryAuthentication, cookiesOnlyUnknown.Kind);
        Assert.DoesNotContain("Instagram", cookiesOnlyUnknown.UserMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Stories", cookiesOnlyUnknown.UserMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Classify_InstagramStoryWithAuthError_ReturnsInstagramStoryAuthentication()
    {
        var byExtractorTag = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.Instagram,
            Url: "https://www.instagram.com/stories/example/123456789/",
            StandardError: "ERROR: [instagram:story] 123456789: This content is unreachable. Use --cookies-from-browser",
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.InstagramStoryAuthentication, byExtractorTag.Kind);
        Assert.Contains("Stories do Instagram", byExtractorTag.UserMessage, StringComparison.OrdinalIgnoreCase);

        var byStoryUrlOnly = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.Instagram,
            Url: "https://www.instagram.com/stories/example/987654321/",
            StandardError: "ERROR: [Instagram] 987654321: Login required",
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.InstagramStoryAuthentication, byStoryUrlOnly.Kind);
        Assert.Contains("Stories do Instagram", byStoryUrlOnly.UserMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https://www.instagram.com/reel/Chunk8-jurw/", "ERROR: [Instagram] Chunk8-jurw: Use --cookies-from-browser to authenticate")]
    [InlineData("https://www.instagram.com/reel/Chunk8-jurw/", "ERROR: [Instagram] Chunk8-jurw: This content is unreachable.")]
    [InlineData("https://www.instagram.com/p/AbCdEf/", "ERROR: [Instagram] AbCdEf: Instagram API is not granting access")]
    [InlineData("https://www.instagram.com/p/AbCdEf/", "ERROR: [Instagram] AbCdEf: my story video. Use --cookies-from-browser")]
    public void Classify_InstagramNonStoryWithCookiesOrUnreachable_NeverReturnsStoriesMessage(string url, string rawError)
    {
        var result = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.Instagram,
            Url: url,
            StandardError: rawError,
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.AuthenticationRequired, result.Kind);
        Assert.NotEqual(YtDlpErrorKind.InstagramStoryAuthentication, result.Kind);
        Assert.DoesNotContain("Stories", result.UserMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Classify_OtherPlatformsWithCookies_ReturnsGenericAuthErrorNotInstagramStories()
    {
        var twitterResult = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.Twitter,
            Url: "https://x.com/i/status/1234567890",
            StandardError: "ERROR: [twitter] 1234567890: Use --cookies-from-browser or --cookies",
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.AuthenticationRequired, twitterResult.Kind);
        Assert.NotEqual(YtDlpErrorKind.InstagramStoryAuthentication, twitterResult.Kind);
        Assert.DoesNotContain("Instagram", twitterResult.UserMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Stories", twitterResult.UserMessage, StringComparison.OrdinalIgnoreCase);

        var tiktokResult = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.TikTok,
            Url: "https://www.tiktok.com/@user/video/7707063215498399006",
            StandardError: "ERROR: [TikTok] 7707063215498399006: Use --cookies-from-browser or --cookies",
            ExitCode: 1));

        Assert.Equal(YtDlpErrorKind.AuthenticationRequired, tiktokResult.Kind);
        Assert.DoesNotContain("Instagram", tiktokResult.UserMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Stories", tiktokResult.UserMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Classify_StandardCategories_MapAccurately()
    {
        var rateLimited = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            StandardError: "ERROR: [youtube] abc: HTTP Error 429: Too Many Requests"));
        Assert.Equal(YtDlpErrorKind.RateLimited, rateLimited.Kind);

        var ageRestricted = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            StandardError: "ERROR: [youtube] abc: Sign in to confirm your age. LOGIN_REQUIRED"));
        Assert.Equal(YtDlpErrorKind.AgeRestricted, ageRestricted.Kind);

        var privateVideo = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            StandardError: "ERROR: [youtube] abc: Private video. Sign in if you've been granted access. LOGIN_REQUIRED"));
        Assert.Equal(YtDlpErrorKind.PrivateContent, privateVideo.Kind);

        var unavailable = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            StandardError: "ERROR: [youtube] abc: Video unavailable"));
        Assert.Equal(YtDlpErrorKind.VideoUnavailable, unavailable.Kind);

        var tiktokClean = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.TikTok,
            StandardError: "ERROR: [TikTok] 7707063215498399006: Requested format is not available",
            IsCleanTikTokRequest: true));
        Assert.Equal(YtDlpErrorKind.TikTokCleanSourceUnavailable, tiktokClean.Kind);
        Assert.Equal(YtDlpErrorClassifier.TikTokCleanSourceUnavailableMessage, tiktokClean.UserMessage);

        var tiktokUnknown = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.TikTok,
            StandardError: "ERROR: [TikTok] 7707063215498399006: Requested format is not available",
            IsCleanTikTokRequest: false));
        Assert.Equal(YtDlpErrorKind.FormatUnavailable, tiktokUnknown.Kind);
        Assert.Equal(YtDlpErrorClassifier.GenericFormatUnavailableMessage, tiktokUnknown.UserMessage);

        var networkError = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            StandardError: "ERROR: unable to download video data: getaddrinfo failed"));
        Assert.Equal(YtDlpErrorKind.NetworkError, networkError.Kind);

        var unknownError = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            StandardError: "ERROR: [youtube] abc: Something completely unexpected happened"));
        Assert.Equal(YtDlpErrorKind.Unknown, unknownError.Kind);
        Assert.Equal("[youtube] abc: Something completely unexpected happened", unknownError.UserMessage);
    }

    [Fact]
    public void Classify_WhenErrorAppearsOnlyInStdout_OrOnlyInStderr_OrSplitAcrossLines_DetectsAntiBot()
    {
        var stdoutOnly = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: "",
            StandardOutput: "ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm youre not a bot.",
            ExitCode: 1));
        Assert.Equal(YtDlpErrorKind.YouTubeAntiBot, stdoutOnly.Kind);

        var stderrOnly = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: "ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm\nyou\u2019re not\na bot.",
            StandardOutput: "",
            ExitCode: 1));
        Assert.Equal(YtDlpErrorKind.YouTubeAntiBot, stderrOnly.Kind);

        var splitAcrossStreams = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: "Use --cookies-from-browser or --cookies for the authentication.",
            StandardOutput: "ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm you\uFFFDre not a bot.",
            ExitCode: 1));
        Assert.Equal(YtDlpErrorKind.YouTubeAntiBot, splitAcrossStreams.Kind);
    }

    [Fact]
    public void Classify_SanitizeForLog_RedactsCookieAndAuthorizationValues()
    {
        const string input = "ERROR: request failed\nCookie: session=supersecret\nAuthorization: Bearer tok123";
        var sanitized = YtDlpErrorClassifier.SanitizeForLog(input);

        Assert.DoesNotContain("supersecret", sanitized);
        Assert.DoesNotContain("tok123", sanitized);
        Assert.Contains("[REDACTED]", sanitized);
    }

    [Fact]
    public void NormalizeForMatching_HandlesAllApostropheVariantsAndWhitespace()
    {
        Assert.Equal("sign in to confirm youre not a bot", YtDlpErrorClassifier.NormalizeForMatching("Sign in to confirm you're not a bot"));
        Assert.Equal("sign in to confirm youre not a bot", YtDlpErrorClassifier.NormalizeForMatching("Sign in to confirm you\u2019re not a bot"));
        Assert.Equal("sign in to confirm youre not a bot", YtDlpErrorClassifier.NormalizeForMatching("Sign in to confirm you\u2018re not a bot"));
        Assert.Equal("sign in to confirm youre not a bot", YtDlpErrorClassifier.NormalizeForMatching("Sign in to confirm youre not a bot"));
        Assert.Equal("sign in to confirm youre not a bot", YtDlpErrorClassifier.NormalizeForMatching("Sign  in\r\nto\tconfirm you\uFFFDre not a bot"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProcessRunner_CapturesStderrAndStdoutSeparately_AndClassifiesAntiBotIncludingCp1252Byte92(bool emitToStderr)
    {
        var psExe = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            @"WindowsPowerShell\v1.0\powershell.exe");

        if (!File.Exists(psExe))
        {
            return;
        }

        // Emite byte 0x92 (Windows-1252 para U+2019) diretamente no stream do processo filho,
        // reproduzindo o comportamento real do yt-dlp.exe no Windows quando decodificado como UTF-8.
        var script =
            "$bytes = [byte[]](0x45,0x52,0x52,0x4F,0x52,0x3A,0x20,0x5B,0x79,0x6F,0x75,0x74,0x75,0x62,0x65,0x5D,0x20," +
            "0x4A,0x42,0x6C,0x33,0x7A,0x68,0x48,0x70,0x6E,0x7A,0x6F,0x3A,0x20," +
            "0x53,0x69,0x67,0x6E,0x20,0x69,0x6E,0x20,0x74,0x6F,0x20,0x63,0x6F,0x6E,0x66,0x69,0x72,0x6D,0x20," +
            "0x79,0x6F,0x75,0x92,0x72,0x65,0x20,0x6E,0x6F,0x74,0x20,0x61,0x20,0x62,0x6F,0x74,0x2E,0x0A);" +
            "$extra = [System.Text.Encoding]::ASCII.GetBytes('Use --cookies-from-browser or --cookies for the authentication.' + [char]10);" +
            "$stream = " + (emitToStderr ? "[Console]::OpenStandardError()" : "[Console]::OpenStandardOutput()") + ";" +
            "$stream.Write($bytes, 0, $bytes.Length); $stream.Write($extra, 0, $extra.Length); $stream.Flush(); exit 1";

        var result = await ProcessRunner.RunAsync(
            psExe,
            new[] { "-NoProfile", "-Command", script });

        Assert.False(result.IsSuccess);
        Assert.Equal(1, result.ExitCode);

        var rawStream = emitToStderr ? result.StandardError : result.StandardOutput;
        Assert.Contains('\uFFFD', rawStream);

        var classification = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
            Platform: PlatformType.YouTube,
            Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
            StandardError: result.StandardError,
            StandardOutput: result.StandardOutput,
            ExitCode: result.ExitCode,
            Operation: "download_video"));

        Assert.Equal(YtDlpErrorKind.YouTubeAntiBot, classification.Kind);
        Assert.Equal(ExpectedAntiBotMessage, classification.UserMessage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DownloadService_ForVideoAndAudio_PreservesYouTubeAntiBotErrorMessage(bool isAudioOnly)
    {
        var tempHistFile = Path.Combine(Path.GetTempPath(), $"baixall_hist_ab_{Guid.NewGuid():N}.json");
        try
        {
            var settingsService = new SettingsService();
            settingsService.Settings.MaxConcurrentDownloads = 1;
            var historyService = new HistoryService(historyFilePath: tempHistFile);
            var dispatcher = new DummyDispatcherService();

            var classification = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
                Platform: PlatformType.YouTube,
                Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
                StandardError: "ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm youre not a bot.\nUse --cookies-from-browser or --cookies for the authentication.",
                ExitCode: 1,
                Operation: isAudioOnly ? "download_audio" : "download_video"));

            var mockYtDlp = new FakeErrorYtDlpService(classification);
            var downloadService = new DownloadService(mockYtDlp, historyService, settingsService, dispatcher);

            var item = downloadService.EnqueueDownload(new DownloadRequest
            {
                VideoId = "JBl3zhHpnzo",
                VideoUrl = "https://www.youtube.com/watch?v=JBl3zhHpnzo",
                VideoTitle = isAudioOnly ? "YouTube Audio" : "YouTube Video",
                DestinationFolder = Path.GetTempPath(),
                Platform = PlatformType.YouTube,
                IsAudioOnly = isAudioOnly,
                Format = new FormatOption { Label = "1080p", FormatSelector = "bestvideo+bestaudio/best" },
                AudioFormat = AudioFormatOption.DefaultOptions[0],
                Container = ContainerOption.DefaultOptions[0]
            }, string.Empty);

            var timeout = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < timeout && item.IsActive)
            {
                await Task.Delay(20);
            }

            Assert.True(item.IsFailed);
            Assert.Equal(ExpectedAntiBotMessage, item.StatusMessage);
            Assert.DoesNotContain("Stories", item.StatusMessage, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(tempHistFile)) File.Delete(tempHistFile);
        }
    }

    [Fact]
    public async Task MainViewModel_AnalyzeAndPlaylist_PreserveYouTubeAntiBotErrorMessage()
    {
        var tempHistFile = Path.Combine(Path.GetTempPath(), $"baixall_hist_vm_{Guid.NewGuid():N}.json");
        try
        {
            var classification = YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
                Platform: PlatformType.YouTube,
                Url: "https://www.youtube.com/watch?v=JBl3zhHpnzo",
                StandardError: "ERROR: [youtube] JBl3zhHpnzo: Sign in to confirm youre not a bot.\nUse --cookies-from-browser or --cookies for the authentication.",
                ExitCode: 1));

            var mockYtDlp = new FakeErrorYtDlpService(classification);
            var formatService = new FormatSelectionService();
            var platformService = new PlatformService();
            var analysisService = new MediaAnalysisService(mockYtDlp, formatService, platformService);
            var settingsService = new SettingsService();
            var historyService = new HistoryService(historyFilePath: tempHistFile);
            var dispatcher = new DummyDispatcherService();
            var downloadService = new DownloadService(mockYtDlp, historyService, settingsService, dispatcher);
            var depManager = new FakeDependencyManager();
            var updateService = new FakeUpdateService();

            var vm = new MainViewModel(
                analysisService,
                formatService,
                downloadService,
                settingsService,
                depManager,
                updateService,
                historyService,
                dispatcher: dispatcher,
                platformService: platformService,
                mediaAnalysisService: analysisService);

            vm.DependenciesReady = true;
            vm.UrlInput = "https://www.youtube.com/watch?v=JBl3zhHpnzo";
            await vm.AnalyzeCommand.ExecuteAsync(null);
            Assert.Equal("Error", vm.StatusType);
            Assert.Equal(ExpectedAntiBotMessage, vm.StatusNotification);

            await vm.AnalyzePlaylistInternalAsync("https://www.youtube.com/playlist?list=PLtest123456");
            Assert.Equal("Error", vm.StatusType);
            Assert.Equal(ExpectedAntiBotMessage, vm.StatusNotification);
        }
        finally
        {
            if (File.Exists(tempHistFile)) File.Delete(tempHistFile);
        }
    }

    private sealed class FakeErrorYtDlpService : IYtDlpService
    {
        private readonly YtDlpErrorClassification _classification;

        public FakeErrorYtDlpService(YtDlpErrorClassification classification)
        {
            _classification = classification;
        }

        public Task<JsonDocument> GetMetadataJsonAsync(string url, CancellationToken ct = default)
            => Task.FromException<JsonDocument>(new YtDlpErrorException(_classification));

        public Task<JsonDocument> GetPlaylistMetadataJsonAsync(string playlistUrl, CancellationToken ct = default)
            => Task.FromException<JsonDocument>(new YtDlpErrorException(_classification));

        public Task<string> DownloadAsync(DownloadRequest request, IProgress<DownloadProgressReport> progress, CancellationToken ct = default)
            => Task.FromException<string>(new YtDlpErrorException(_classification));
    }

    private sealed class FakeDependencyManager : IDependencyManager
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

    private sealed class FakeUpdateService : IUpdateService
    {
        public Task<UpdateCheckResult> CheckYtDlpUpdateAsync(CancellationToken ct = default)
            => Task.FromResult(new UpdateCheckResult("yt-dlp", "1.0", "1.0", false, string.Empty));
        public Task<UpdateCheckResult> CheckDenoUpdateAsync(CancellationToken ct = default)
            => Task.FromResult(new UpdateCheckResult("deno", "1.0", "1.0", false, string.Empty));
        public Task<bool> UpdateToolAsync(string toolName, CancellationToken ct = default)
            => Task.FromResult(true);
    }

    private sealed class DummyDispatcherService : IDispatcherService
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
