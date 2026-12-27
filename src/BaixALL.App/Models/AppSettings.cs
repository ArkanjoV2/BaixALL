using BaixALL.App.Infrastructure;

namespace BaixALL.App.Models;

public class AppSettings
{
    public string DownloadFolder { get; set; } = AppConstants.DefaultDownloadFolder;
    public int MaxConcurrentDownloads { get; set; } = 1;
    public string DefaultQuality { get; set; } = "best";
    public string DefaultContainer { get; set; } = "auto";
    public string DefaultAudioFormat { get; set; } = "best";
    public string Theme { get; set; } = "System"; // "System", "Dark", "Light"
    public bool AutoCheckUpdates { get; set; } = true;
    public bool AutoUpdateYtDlpOnStartup { get; set; } = false;
    public bool AutoPasteClipboard { get; set; } = true;
    public YouTubeSessionMode YouTubeSessionMode { get; set; } = YouTubeSessionMode.None;
    public int ImportedYouTubeCookieCount { get; set; } = 0;
    public string? YouTubeSessionUpdatedAtUtc { get; set; }
}
