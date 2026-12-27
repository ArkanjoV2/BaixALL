using System;
using System.IO;
using System.Security.Cryptography;

namespace BaixALL.App.Models;

public enum YouTubeSessionMode
{
    None = 0,
    ImportedCookies = 1,
    FirefoxBrowser = 2
}

public sealed record YouTubeSessionImportResult(
    bool Success,
    int AcceptedCookieCount,
    int FilteredOutCount,
    bool HasAuthCookies,
    string Message);

/// <summary>
/// Representa uma concessão efêmera de sessão para uma invocação única do yt-dlp no YouTube.
/// Ao ser descartada, sobrescreve com zeros e remove imediatamente qualquer arquivo temporário em disco.
/// </summary>
public sealed class EphemeralCookieLease : IDisposable
{
    private bool _disposed;

    public string? TempCookiesFilePath { get; }
    public string? BrowserName { get; }

    private EphemeralCookieLease(string? tempCookiesFilePath, string? browserName)
    {
        TempCookiesFilePath = tempCookiesFilePath;
        BrowserName = browserName;
    }

    public static EphemeralCookieLease ForTempFile(string tempCookiesFilePath)
        => new(tempCookiesFilePath, null);

    public static EphemeralCookieLease ForBrowser(string browserName)
        => new(null, browserName);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (string.IsNullOrWhiteSpace(TempCookiesFilePath))
            return;

        WipeAndDeleteFile(TempCookiesFilePath);
    }

    internal static void WipeAndDeleteFile(string path)
    {
        try
        {
            if (!File.Exists(path))
                return;

            var length = new FileInfo(path).Length;
            if (length > 0 && length <= 16 * 1024 * 1024)
            {
                var zeros = new byte[(int)length];
                CryptographicOperations.ZeroMemory(zeros);
                File.WriteAllBytes(path, zeros);
            }

            File.Delete(path);
        }
        catch
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch { }
        }
    }
}
