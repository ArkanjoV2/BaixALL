using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using BaixALL.App.Helpers;
using BaixALL.App.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaixALL.App.ViewModels;

public partial class DownloadItemViewModel : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _thumbnailUrl = string.Empty;

    [ObservableProperty]
    private string _quality = string.Empty;

    [ObservableProperty]
    private string _format = string.Empty;

    [ObservableProperty]
    private string _destinationPath = string.Empty;

    [ObservableProperty]
    private double _progressPercentage;

    [ObservableProperty]
    private string _downloadedSizeText = "0 B";

    [ObservableProperty]
    private string _totalSizeText = "--";

    [ObservableProperty]
    private string _speedText = "--";

    [ObservableProperty]
    private string _etaText = "--";

    [ObservableProperty]
    private DownloadStatus _status = DownloadStatus.Queued;

    [ObservableProperty]
    private string _statusMessage = "Na fila de download...";

    [ObservableProperty]
    private bool _isActive = true;

    [ObservableProperty]
    private bool _isCompleted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsYouTubeAntiBotError))]
    private bool _isFailed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsYouTubeAntiBotError))]
    private YtDlpErrorKind _errorKind;

    public bool IsYouTubeAntiBotError =>
        IsFailed && (ErrorKind == YtDlpErrorKind.YouTubeAntiBot || ErrorKind == YtDlpErrorKind.BrowserCookieReadFailure);

    [ObservableProperty]
    private bool _isCanceled;

    public CancellationTokenSource CancellationTokenSource { get; } = new();

    public DownloadRequest Request { get; init; } = new();

    public Guid? BatchId => Request.BatchId;
    public string? BatchTitle => Request.BatchTitle;
    public int? BatchIndex => Request.BatchIndex;
    public int? BatchTotal => Request.BatchTotal;
    public bool IsBatchItem => Request.IsBatchItem;
    public string BatchBadgeText => IsBatchItem && BatchIndex.HasValue && BatchTotal.HasValue
        ? $"[{BatchIndex.Value:D2}/{BatchTotal.Value:D2}]"
        : string.Empty;

    public PlatformType Platform => Request.Platform;
    public string CanonicalKey => Request.CanonicalKey;
    public string PlatformDisplayName => Platform switch
    {
        PlatformType.YouTube => "YouTube",
        PlatformType.Instagram => "Instagram",
        PlatformType.Twitter => "X / Twitter",
        PlatformType.TikTok => "TikTok",
        _ => "Desconhecido"
    };
    public string PlatformBadgeColor => Platform switch
    {
        PlatformType.YouTube => "#FF4444",
        PlatformType.Instagram => "#F472B6",
        PlatformType.Twitter => "#38BDF8",
        PlatformType.TikTok => "#25F4EE",
        _ => "#94A3B8"
    };
    public string PlatformBackgroundColor => Platform switch
    {
        PlatformType.YouTube => "#331414",
        PlatformType.Instagram => "#331424",
        PlatformType.Twitter => "#0C2538",
        PlatformType.TikTok => "#112A30",
        _ => "#1E293B"
    };

    public event EventHandler? CancelRequested;
    public event EventHandler? RemoveRequested;

    [ObservableProperty]
    private string _formattedFinalFileSize = string.Empty;

    public void UpdateProgress(DownloadProgressReport report)
    {
        if (!IsActive) return;

        Status = report.Status;
        StatusMessage = report.StatusMessage;
        ProgressPercentage = Math.Clamp(report.Percentage, 0, 100);

        DownloadedSizeText = ByteSizeFormatter.Format(report.DownloadedBytes);
        TotalSizeText = report.TotalBytes.HasValue && report.TotalBytes.Value > 0
            ? ByteSizeFormatter.Format(report.TotalBytes.Value)
            : "--";

        SpeedText = ByteSizeFormatter.FormatSpeed(report.SpeedBytesPerSec);
        EtaText = TimeFormatter.FormatEta(report.EtaSeconds);

        UpdateStateBooleans();
    }

    public void MarkCompleted(string finalFilePath)
    {
        ErrorKind = YtDlpErrorKind.Unknown;
        DestinationPath = finalFilePath;
        if (!string.IsNullOrWhiteSpace(finalFilePath))
        {
            var ext = Path.GetExtension(finalFilePath).TrimStart('.').ToUpperInvariant();
            if (!string.IsNullOrEmpty(ext))
            {
                Format = ext;
            }
        }
        Status = DownloadStatus.Completed;
        StatusMessage = "✓ Download concluído com sucesso!";
        ProgressPercentage = 100;
        SpeedText = "--";
        EtaText = "--";

        try
        {
            if (File.Exists(finalFilePath))
            {
                var len = new FileInfo(finalFilePath).Length;
                FormattedFinalFileSize = ByteSizeFormatter.Format(len);
            }
        }
        catch { }

        UpdateStateBooleans();
    }

    public void MarkError(string errorMessage, YtDlpErrorKind errorKind = YtDlpErrorKind.Unknown)
    {
        ErrorKind = errorKind;
        Status = DownloadStatus.Error;
        StatusMessage = errorMessage;
        SpeedText = "--";
        EtaText = "--";
        UpdateStateBooleans();
    }

    public void MarkCanceled()
    {
        Status = DownloadStatus.Canceled;
        StatusMessage = "Download cancelado pelo usuário.";
        SpeedText = "--";
        EtaText = "--";
        UpdateStateBooleans();
    }

    private void UpdateStateBooleans()
    {
        IsCompleted = Status == DownloadStatus.Completed;
        IsFailed = Status == DownloadStatus.Error;
        IsCanceled = Status == DownloadStatus.Canceled;
        IsActive = Status != DownloadStatus.Completed &&
                   Status != DownloadStatus.Error &&
                   Status != DownloadStatus.Canceled;
    }

    [RelayCommand]
    private void Cancel()
    {
        if (!IsActive) return;
        try
        {
            CancellationTokenSource.Cancel();
        }
        catch { }
        CancelRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void OpenFile()
    {
        if (string.IsNullOrWhiteSpace(DestinationPath) || !File.Exists(DestinationPath))
            return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = DestinationPath,
                UseShellExecute = true
            });
        }
        catch { }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        var targetFile = DestinationPath;
        var folder = !string.IsNullOrEmpty(targetFile) && File.Exists(targetFile)
            ? Path.GetDirectoryName(targetFile)
            : Request.DestinationFolder;

        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            return;

        try
        {
            if (!string.IsNullOrEmpty(targetFile) && File.Exists(targetFile))
            {
                // Abre o explorer selecionando o arquivo baixado
                Process.Start("explorer.exe", $"/select,\"{targetFile}\"");
            }
            else
            {
                Process.Start("explorer.exe", $"\"{folder}\"");
            }
        }
        catch { }
    }

    [RelayCommand]
    private void Remove()
    {
        RemoveRequested?.Invoke(this, EventArgs.Empty);
    }
}
