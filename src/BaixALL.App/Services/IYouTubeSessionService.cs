using System;
using BaixALL.App.Models;

namespace BaixALL.App.Services;

public interface IYouTubeSessionService
{
    event EventHandler? SessionChanged;

    YouTubeSessionMode CurrentMode { get; }
    bool HasActiveSession { get; }
    int ImportedCookieCount { get; }

    bool IsFirefoxDetected();
    string GetStatusSummary();

    YouTubeSessionImportResult ImportNetscapeCookiesText(string? rawText);
    YouTubeSessionImportResult ImportCookiesFromFile(string filePath);
    bool EnableFirefoxSession(out string message);
    void ClearSession();

    /// <summary>
    /// Adquire uma concessão efêmera de cookies exclusivamente para o YouTube.
    /// Retorna sempre null para qualquer plataforma diferente de PlatformType.YouTube.
    /// </summary>
    EphemeralCookieLease? TryAcquireLeaseForPlatform(PlatformType platform);
}
