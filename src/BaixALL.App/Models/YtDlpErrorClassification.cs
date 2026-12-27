using System;

namespace BaixALL.App.Models;

public enum YtDlpErrorKind
{
    Unknown = 0,
    YouTubeAntiBot = 1,
    AuthenticationRequired = 2,
    AgeRestricted = 3,
    RateLimited = 4,
    NetworkError = 5,
    VideoUnavailable = 6,
    FormatUnavailable = 7,
    TikTokCleanSourceUnavailable = 8,
    InstagramStoryAuthentication = 9,
    TikTokRestricted = 10,
    NoVideoFormats = 11,
    LinkExpired = 12,
    PrivateContent = 13,
    ContentRemoved = 14,
    InvalidUrl = 15,
    AccessDenied = 16,
    DiskFull = 17,
    BrowserCookieReadFailure = 18
}

public sealed record YtDlpErrorContext(
    PlatformType Platform = PlatformType.Unknown,
    string? Url = null,
    string? StandardError = null,
    string? StandardOutput = null,
    int? ExitCode = null,
    string? Operation = null,
    bool IsCleanTikTokRequest = false,
    bool HasActiveYouTubeSession = false);

public sealed record YtDlpErrorClassification(
    YtDlpErrorKind Kind,
    string UserMessage,
    PlatformType EffectivePlatform,
    string? DiagnosticHint = null);

public sealed class YtDlpErrorException : InvalidOperationException
{
    public YtDlpErrorClassification Classification { get; }

    public YtDlpErrorException(YtDlpErrorClassification classification)
        : base(classification.UserMessage)
    {
        Classification = classification;
    }

    public YtDlpErrorException(YtDlpErrorClassification classification, Exception innerException)
        : base(classification.UserMessage, innerException)
    {
        Classification = classification;
    }
}
