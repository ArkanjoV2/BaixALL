using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using BaixALL.App.Helpers;
using BaixALL.App.Infrastructure;
using BaixALL.App.Models;
using BaixALL.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace BaixALL.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IYoutubeService _youtubeService;
    private readonly IFormatSelectionService _formatSelectionService;
    private readonly IDownloadService _downloadService;
    private readonly ISettingsService _settingsService;
    private readonly IDependencyManager _dependencyManager;
    private readonly IUpdateService _updateService;
    private readonly IYouTubeSessionService _youTubeSessionService;
    private readonly IDispatcherService? _dispatcher;
    private readonly ILoggerService? _logger;
    private readonly IPlatformService _platformService;
    private readonly IMediaAnalysisService? _mediaAnalysisService;

    public SettingsViewModel SettingsVm { get; }
    public HistoryViewModel HistoryVm { get; }
    public DependenciesViewModel DependenciesVm { get; }

    [ObservableProperty]
    private string _urlInput = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAnalyze))]
    private bool _isAnalyzing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoActiveContent))]
    private bool _hasVideoInfo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VideoPlatformDisplayName))]
    [NotifyPropertyChangedFor(nameof(VideoPlatformBadgeColor))]
    [NotifyPropertyChangedFor(nameof(VideoPlatformBackgroundColor))]
    [NotifyPropertyChangedFor(nameof(ShowWatermarkWarning))]
    [NotifyPropertyChangedFor(nameof(ShowUnknownWatermarkNotice))]
    private VideoInfo? _videoInfo;

    public string VideoPlatformDisplayName => VideoInfo?.Platform switch
    {
        PlatformType.Instagram => "Instagram",
        PlatformType.Twitter => "X / Twitter",
        PlatformType.TikTok => "TikTok",
        _ => "YouTube"
    };

    public string VideoPlatformBadgeColor => VideoInfo?.Platform switch
    {
        PlatformType.Instagram => "#F472B6",
        PlatformType.Twitter => "#38BDF8",
        PlatformType.TikTok => "#25F4EE",
        _ => "#FF4444"
    };

    public string VideoPlatformBackgroundColor => VideoInfo?.Platform switch
    {
        PlatformType.Instagram => "#331424",
        PlatformType.Twitter => "#0C2538",
        PlatformType.TikTok => "#112A30",
        _ => "#331414"
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoActiveContent))]
    private bool _hasPlaylistInfo;

    [ObservableProperty]
    private PlaylistInfo? _playlistInfo;

    public bool HasNoActiveContent => !HasVideoInfo && !HasPlaylistInfo;

    public ObservableCollection<FormatOption> BatchFormatOptions { get; } = new();

    [ObservableProperty]
    private FormatOption? _selectedBatchFormat;

    [ObservableProperty]
    private bool _isBatchAudioOnlyMode;

    [ObservableProperty]
    private bool _createPlaylistSubfolder = true;

    [ObservableProperty]
    private bool _isHybridUrlDetected;

    [ObservableProperty]
    private string _hybridPlaylistNotice = string.Empty;

    public ObservableCollection<PlaylistItemInfo> PlaylistItems { get; } = new();

    public ObservableCollection<FormatOption> FormatOptions { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowWatermarkWarning))]
    private FormatOption? _selectedFormat;

    public ObservableCollection<ContainerOption> ContainerOptions { get; } = new();

    [ObservableProperty]
    private ContainerOption? _selectedContainer;

    public ObservableCollection<AudioFormatOption> AudioFormatOptions { get; } = new();

    [ObservableProperty]
    private AudioFormatOption? _selectedAudioFormat;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowWatermarkWarning))]
    [NotifyPropertyChangedFor(nameof(ShowUnknownWatermarkNotice))]
    private bool _isAudioOnlyMode;

    [ObservableProperty]
    private bool _allowWatermarkedDownload;

    public bool ShowWatermarkWarning =>
        (VideoInfo?.HasOnlyWatermarkedSource == true || SelectedFormat?.RequiresWatermarkConsent == true) && !IsAudioOnlyMode;

    public bool ShowUnknownWatermarkNotice =>
        VideoInfo?.Platform == PlatformType.TikTok &&
        VideoInfo?.WatermarkStatus == WatermarkStatus.Unknown &&
        !IsAudioOnlyMode;

    partial void OnAllowWatermarkedDownloadChanged(bool value)
    {
        if (value && SelectedFormat == null && VideoInfo?.HasOnlyWatermarkedSource == true)
        {
            SelectedFormat = FormatOptions.FirstOrDefault(x => x.RequiresWatermarkConsent);
        }
    }

    [ObservableProperty]
    private string _destinationFolder = string.Empty;

    [ObservableProperty]
    private string _statusNotification = string.Empty;

    [ObservableProperty]
    private bool _hasStatusNotification;

    [ObservableProperty]
    private string _statusType = "Info"; // "Info", "Success", "Warning", "Error"

    [ObservableProperty]
    private string _currentTab = "Downloader"; // "Downloader", "Queue", "History", "Settings", "Dependencies"

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAnalyze))]
    [NotifyPropertyChangedFor(nameof(ShowSetupPrompt))]
    private bool _dependenciesReady;

    [ObservableProperty]
    private bool _isInitialSetupVisible;

    [ObservableProperty]
    private bool _canRetryAnalysis;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBannerQuickUpdateButton))]
    private bool _isYtDlpUpdateAvailable;

    [ObservableProperty]
    private string _latestYtDlpVersion = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBannerQuickUpdateButton))]
    private bool _isUpdatingYtDlpQuick;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBannerQuickUpdateButton))]
    private bool _isYouTubeAntiBotContext;

    public bool ShowBannerQuickUpdateButton =>
        (IsYtDlpUpdateAvailable || IsYouTubeAntiBotContext) && !IsUpdatingYtDlpQuick;

    [ObservableProperty]
    private bool _isYouTubeSessionAssistantVisible;

    [ObservableProperty]
    private bool _hasActiveYouTubeSession;

    [ObservableProperty]
    private string _youTubeSessionStatusSummary = "Desconectada — Modo público padrão (nenhum cookie é enviado)";

    [ObservableProperty]
    private bool _isFirefoxDetected;

    [ObservableProperty]
    private string _sessionAssistantFeedback = string.Empty;

    [ObservableProperty]
    private string _sessionAssistantFeedbackType = "Info";

    [ObservableProperty]
    private bool _hasSessionAssistantFeedback;

    public bool CanAnalyze => DependenciesReady && !IsAnalyzing;
    public bool ShowSetupPrompt => !DependenciesReady;

    public ObservableCollection<DownloadItemViewModel> QueueItems => _downloadService.QueueItems;
    public ObservableCollection<BatchProgressViewModel> ActiveBatches { get; } = new();

    public int ActiveDownloadsCount => QueueItems.Count(x => x.IsActive);

    public bool HasActiveDownloads => _downloadService.HasActiveDownloads;

    private System.Threading.CancellationTokenSource? _analysisCts;

    public void CancelAllDownloads() => _downloadService.CancelAllDownloads();

    public MainViewModel(
        IYoutubeService youtubeService,
        IFormatSelectionService formatSelectionService,
        IDownloadService downloadService,
        ISettingsService settingsService,
        IDependencyManager dependencyManager,
        IUpdateService updateService,
        IHistoryService historyService,
        IDispatcherService? dispatcher = null,
        ILoggerService? logger = null,
        IPlatformService? platformService = null,
        IMediaAnalysisService? mediaAnalysisService = null,
        IYouTubeSessionService? youTubeSessionService = null)
    {
        _youtubeService = youtubeService;
        _formatSelectionService = formatSelectionService;
        _downloadService = downloadService;
        _settingsService = settingsService;
        _dependencyManager = dependencyManager;
        _updateService = updateService;
        _youTubeSessionService = youTubeSessionService ?? new YouTubeSessionService(_settingsService, logger);
        _dispatcher = dispatcher;
        _logger = logger;
        _platformService = platformService ?? new PlatformService();
        _mediaAnalysisService = mediaAnalysisService ?? (_youtubeService as IMediaAnalysisService);

        SettingsVm = new SettingsViewModel(_settingsService, _dependencyManager, updateService, _downloadService, _logger, _youTubeSessionService);
        SettingsVm.OpenSessionAssistantRequested += (_, _) => OpenYouTubeSessionAssistant();
        _youTubeSessionService.SessionChanged += (_, _) => RefreshSessionAssistantState();
        RefreshSessionAssistantState();
        HistoryVm = new HistoryViewModel(historyService, dispatcher, _logger);
        DependenciesVm = new DependenciesViewModel(_dependencyManager, updateService, _downloadService, _logger);

        DependenciesVm.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(DependenciesViewModel.AreAllInstalled))
            {
                DependenciesReady = DependenciesVm.AreAllInstalled;
            }
        };

        DependenciesVm.AllReady += (_, _) =>
        {
            DependenciesReady = true;
            IsInitialSetupVisible = false;
            ShowNotification("Todas as ferramentas estão prontas! Cole a URL para começar.", "Success");
        };

        DependenciesVm.CloseRequested += (_, _) =>
        {
            IsInitialSetupVisible = false;
            DependenciesReady = _dependencyManager.AreAllDependenciesInstalled();
        };

        DestinationFolder = _settingsService.Settings.DownloadFolder;

        // Inicializa containers
        foreach (var c in ContainerOption.DefaultOptions)
            ContainerOptions.Add(c);
        SelectedContainer = ContainerOptions.FirstOrDefault();

        // Inicializa formatos de áudio
        foreach (var a in AudioFormatOption.DefaultOptions)
            AudioFormatOptions.Add(a);
        SelectedAudioFormat = AudioFormatOptions.FirstOrDefault();

        foreach (var item in _downloadService.QueueItems)
        {
            item.PropertyChanged += OnQueueItemPropertyChanged;
        }
        UpdateBatchProgress();

        _downloadService.QueueItems.CollectionChanged += (s, e) =>
        {
            OnPropertyChanged(nameof(ActiveDownloadsCount));
            if (e.NewItems != null)
            {
                foreach (DownloadItemViewModel item in e.NewItems)
                {
                    item.PropertyChanged += OnQueueItemPropertyChanged;
                }
            }
            if (e.OldItems != null)
            {
                foreach (DownloadItemViewModel item in e.OldItems)
                {
                    item.PropertyChanged -= OnQueueItemPropertyChanged;
                }
            }
            UpdateBatchProgress();
        };
    }

    public async Task InitializeStartupAsync()
    {
        _logger?.Info("Inicializando BaixALL e verificando dependências...");
        await DependenciesVm.CheckAsync();
        DependenciesReady = DependenciesVm.AreAllInstalled;

        if (!DependenciesReady)
        {
            // Não remove o conteúdo da Home! Mantém a Home visível com banner e exibe o modal
            CurrentTab = "Downloader";
            IsInitialSetupVisible = true;
            ShowNotification("Componentes necessários ausentes. O BaixALL pode instalá-los automaticamente.", "Warning");
        }
        else
        {
            IsInitialSetupVisible = false;
            if (_settingsService.Settings.AutoPasteClipboard)
            {
                TryAutoPasteFromClipboard();
            }

            if (_settingsService.Settings.AutoCheckUpdates)
            {
                _ = RunSilentStartupUpdateCheckAsync();
            }
        }
    }

    public async Task RunSilentStartupUpdateCheckAsync()
    {
        try
        {
            var ytCheck = await _updateService.CheckYtDlpUpdateAsync();
            if (!ytCheck.HasUpdate)
            {
                return;
            }

            IsYtDlpUpdateAvailable = true;
            LatestYtDlpVersion = ytCheck.LatestVersion;

            if (_settingsService.Settings.AutoUpdateYtDlpOnStartup && !_downloadService.HasActiveDownloads)
            {
                await QuickUpdateYtDlpAsync();
            }
            else if (!HasStatusNotification)
            {
                ShowNotification(
                    $"Nova versão do yt-dlp disponível ({ytCheck.LatestVersion}). Manter atualizado evita bloqueios e falhas de extração no YouTube.",
                    "Info");
            }
        }
        catch (Exception ex)
        {
            _logger?.Warning($"Verificação silenciosa de atualização do yt-dlp falhou: {ex.Message}");
        }
    }

    public void TryAutoPasteFromClipboard()
    {
        try
        {
            if (Clipboard.ContainsText())
            {
                var text = Clipboard.GetText()?.Trim();
                if (!string.IsNullOrWhiteSpace(text) && _platformService.IsSupportedUrl(text) && string.IsNullOrWhiteSpace(UrlInput))
                {
                    UrlInput = text;
                    _ = AnalyzeAsync();
                }
            }
        }
        catch { }
    }

    [RelayCommand]
    public async Task AnalyzeAsync()
    {
        if (string.IsNullOrWhiteSpace(UrlInput))
        {
            ShowNotification("Por favor, cole a URL de um conteúdo do YouTube, Instagram, X/Twitter ou TikTok.", "Warning");
            return;
        }

        var detectedPlatform = _platformService.DetectPlatform(UrlInput);
        if (!_platformService.IsSupportedUrl(UrlInput))
        {
            var unsupportedMsg = detectedPlatform switch
            {
                PlatformType.TikTok => UrlValidator.IsTikTokPhotoUrl(UrlInput)
                    ? "Publicações compostas apenas por fotos/slideshows do TikTok não são suportadas nesta versão."
                    : "A URL informada do TikTok não aponta para um vídeo público individual suportado (perfis, lives e Stories não são suportados).",
                _ => "A URL informada não pertence a uma plataforma suportada (YouTube, Instagram, X/Twitter ou TikTok)."
            };
            ShowNotification(unsupportedMsg, "Error");
            return;
        }

        if (!DependenciesReady && !_dependencyManager.AreAllDependenciesInstalled())
        {
            IsInitialSetupVisible = true;
            ShowNotification("Instale os componentes necessários antes de analisar conteúdos.", "Warning");
            return;
        }

        var platform = detectedPlatform;

        // Se for URL pura de playlist do YouTube, analisa a playlist diretamente
        if (platform == PlatformType.YouTube && UrlValidator.IsPurePlaylistUrl(UrlInput))
        {
            await AnalyzePlaylistInternalAsync(UrlInput);
            return;
        }

        // Se for URL híbrida (vídeo com lista associada do YouTube)
        IsHybridUrlDetected = platform == PlatformType.YouTube && UrlValidator.IsHybridUrl(UrlInput);
        HybridPlaylistNotice = IsHybridUrlDetected ? "Esta URL pertence a uma playlist do YouTube." : string.Empty;

        IsAnalyzing = true;
        HasVideoInfo = false;
        HasPlaylistInfo = false;
        CanRetryAnalysis = false;
        AllowWatermarkedDownload = false;
        ClearNotification();

        _analysisCts?.Cancel();
        _analysisCts?.Dispose();
        _analysisCts = new System.Threading.CancellationTokenSource();
        var ct = _analysisCts.Token;

        try
        {
            if (_mediaAnalysisService != null)
            {
                var result = await _mediaAnalysisService.AnalyzeAsync(UrlInput, ct);
                if (result.IsCollection && result.Collection != null)
                {
                    PlaylistInfo = result.Collection;
                    PlaylistItems.Clear();
                    foreach (var item in result.Collection.Items)
                    {
                        PlaylistItems.Add(item);
                    }

                    BatchFormatOptions.Clear();
                    foreach (var opt in _formatSelectionService.BuildBatchFormatOptions())
                    {
                        BatchFormatOptions.Add(opt);
                    }
                    SelectedBatchFormat = BatchFormatOptions.FirstOrDefault();
                    HasPlaylistInfo = true;

                    ShowNotification($"{result.Collection.Title} ({result.Collection.TotalVideosCount} mídias)", "Success");
                    return;
                }

                if (result.Video != null)
                {
                    VideoInfo = result.Video;
                }
            }
            else
            {
                var info = await _youtubeService.AnalyzeVideoAsync(UrlInput, ct);
                VideoInfo = info;
            }

            if (VideoInfo != null)
            {
                // Preenche opções de formato
                FormatOptions.Clear();
                var options = _formatSelectionService.BuildFormatOptions(VideoInfo);
                foreach (var opt in options)
                {
                    FormatOptions.Add(opt);
                }

                if (VideoInfo.Platform == PlatformType.TikTok && VideoInfo.WatermarkStatus == WatermarkStatus.Watermarked)
                {
                    // Não seleciona automaticamente formato com marca-d'água
                    SelectedFormat = null;
                    HasVideoInfo = true;
                    OnPropertyChanged(nameof(ShowWatermarkWarning));
                    OnPropertyChanged(nameof(ShowUnknownWatermarkNotice));
                    ShowNotification("Não foi encontrada fonte sem marca-d'água para este vídeo. Confirme explicitamente caso deseje baixar a versão com marca-d'água.", "Warning");
                }
                else if (VideoInfo.Platform == PlatformType.TikTok && VideoInfo.WatermarkStatus == WatermarkStatus.Unknown)
                {
                    // Não seleciona automaticamente formato de estado desconhecido como se fosse fonte limpa
                    SelectedFormat = null;
                    HasVideoInfo = true;
                    OnPropertyChanged(nameof(ShowWatermarkWarning));
                    OnPropertyChanged(nameof(ShowUnknownWatermarkNotice));

                    bool hasDownloadableUnknownVideoOption = FormatOptions.Any(
                        o => !o.IsAudioOnly && o.WatermarkStatus == WatermarkStatus.Unknown && !string.IsNullOrWhiteSpace(o.FormatSelector));

                    if (hasDownloadableUnknownVideoOption)
                    {
                        ShowNotification("Não foi possível confirmar a ausência de marca-d'água nos metadados deste vídeo. Selecione manualmente uma qualidade caso deseje baixar.", "Warning");
                    }
                    else
                    {
                        ShowNotification("Não foi possível confirmar a ausência de marca-d'água e nenhum formato não verificado possui identificador utilizável para download seguro.", "Warning");
                    }
                }
                else
                {
                    SelectedFormat = FormatOptions.FirstOrDefault(x => x.IsBestQuality) ?? FormatOptions.FirstOrDefault();
                    HasVideoInfo = true;
                    OnPropertyChanged(nameof(ShowWatermarkWarning));
                    OnPropertyChanged(nameof(ShowUnknownWatermarkNotice));
                    ShowNotification($"Vídeo encontrado: {VideoInfo.Title}", "Success");
                }
            }
        }
        catch (OperationCanceledException)
        {
            ShowNotification("Análise cancelada pelo usuário.", "Info");
            HasVideoInfo = false;
        }
        catch (Exception ex)
        {
            _logger?.Error($"Erro ao analisar '{UrlInput}' no método AnalyzeAsync: {ex.GetType().FullName}: {ex.Message}", ex);

            CanRetryAnalysis = true;
            string friendlyMessage = ex switch
            {
                ArgumentException argEx => argEx.Message,
                YtDlpErrorException ytEx => ytEx.Message,
                InvalidOperationException invEx => invEx.Message,
                _ => YtDlpErrorClassifier.Classify(new YtDlpErrorContext(
                    Platform: _platformService.DetectPlatform(UrlInput),
                    Url: UrlInput,
                    StandardError: ex.Message,
                    Operation: "analyze_video")).UserMessage
            };

            ShowNotification(friendlyMessage, "Error");
            if (ex is YtDlpErrorException ytErr &&
                (ytErr.Classification.Kind == YtDlpErrorKind.YouTubeAntiBot ||
                 ytErr.Classification.Kind == YtDlpErrorKind.BrowserCookieReadFailure))
            {
                IsYouTubeAntiBotContext = true;
            }
            HasVideoInfo = false;
        }
        finally
        {
            IsAnalyzing = false;
            _analysisCts?.Dispose();
            _analysisCts = null;
        }
    }

    [RelayCommand]
    public void CancelAnalysis()
    {
        if (IsAnalyzing && _analysisCts != null)
        {
            try
            {
                ShowNotification("Cancelando análise...", "Info");
                _analysisCts.Cancel();
            }
            catch { }
        }
    }

    public async Task AnalyzePlaylistInternalAsync(string url)
    {
        IsAnalyzing = true;
        HasVideoInfo = false;
        HasPlaylistInfo = false;
        CanRetryAnalysis = false;
        ClearNotification();

        _analysisCts?.Cancel();
        _analysisCts?.Dispose();
        _analysisCts = new System.Threading.CancellationTokenSource();
        var ct = _analysisCts.Token;

        try
        {
            var info = await _youtubeService.AnalyzePlaylistAsync(url, ct);
            PlaylistInfo = info;

            BatchFormatOptions.Clear();
            var batchOpts = _formatSelectionService.BuildBatchFormatOptions();
            foreach (var opt in batchOpts)
            {
                BatchFormatOptions.Add(opt);
            }
            SelectedBatchFormat = BatchFormatOptions.FirstOrDefault(x => x.IsBestQuality) ?? BatchFormatOptions.FirstOrDefault();

            PlaylistItems.Clear();
            foreach (var item in info.Items)
            {
                item.PropertyChanged += OnPlaylistItemPropertyChanged;
                PlaylistItems.Add(item);
            }

            info.UpdateCounts();
            HasPlaylistInfo = true;

            ShowNotification($"Playlist encontrada: {info.Title} ({info.TotalVideosCount} vídeos)", "Success");
        }
        catch (OperationCanceledException)
        {
            ShowNotification("Análise da playlist cancelada pelo usuário.", "Info");
            HasPlaylistInfo = false;
        }
        catch (Exception ex)
        {
            _logger?.Error($"Erro ao analisar playlist '{url}': {ex.GetType().FullName}: {ex.Message}", ex);

            CanRetryAnalysis = true;
            string friendlyMessage = ex switch
            {
                ArgumentException argEx => argEx.Message,
                YtDlpErrorException ytEx => ytEx.Message,
                _ => "Não foi possível carregar a playlist. Verifique se a playlist é pública ou não listada."
            };

            ShowNotification(friendlyMessage, "Error");
            if (ex is YtDlpErrorException ytPlaylistErr &&
                (ytPlaylistErr.Classification.Kind == YtDlpErrorKind.YouTubeAntiBot ||
                 ytPlaylistErr.Classification.Kind == YtDlpErrorKind.BrowserCookieReadFailure))
            {
                IsYouTubeAntiBotContext = true;
            }
            HasPlaylistInfo = false;
        }
        finally
        {
            IsAnalyzing = false;
            _analysisCts?.Dispose();
            _analysisCts = null;
        }
    }

    private void OnPlaylistItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlaylistItemInfo.IsSelected))
        {
            PlaylistInfo?.UpdateCounts();
        }
    }

    [RelayCommand]
    private void SelectAllPlaylistItems()
    {
        if (PlaylistInfo == null) return;
        foreach (var item in PlaylistInfo.Items)
        {
            if (item.IsAvailable) item.IsSelected = true;
        }
        PlaylistInfo.UpdateCounts();
    }

    [RelayCommand]
    private void DeselectAllPlaylistItems()
    {
        if (PlaylistInfo == null) return;
        foreach (var item in PlaylistInfo.Items)
        {
            item.IsSelected = false;
        }
        PlaylistInfo.UpdateCounts();
    }

    [RelayCommand]
    private void InvertPlaylistSelection()
    {
        if (PlaylistInfo == null) return;
        foreach (var item in PlaylistInfo.Items)
        {
            if (item.IsAvailable) item.IsSelected = !item.IsSelected;
        }
        PlaylistInfo.UpdateCounts();
    }

    [RelayCommand]
    private void ClearPlaylist()
    {
        HasPlaylistInfo = false;
        PlaylistInfo = null;
        PlaylistItems.Clear();
        IsHybridUrlDetected = false;
        ClearNotification();
    }

    [RelayCommand]
    private async Task LoadFullPlaylistFromHybridAsync()
    {
        if (!string.IsNullOrWhiteSpace(UrlInput))
        {
            await AnalyzePlaylistInternalAsync(UrlInput);
        }
    }

    public static string GetCanonicalVideoKey(string? url, string? fallbackId = null)
    {
        var id = UrlValidator.ExtractVideoId(url);
        if (!string.IsNullOrWhiteSpace(id))
            return id;
        if (!string.IsNullOrWhiteSpace(fallbackId))
            return fallbackId;
        return url?.Trim().ToLowerInvariant() ?? string.Empty;
    }

    [RelayCommand]
    private void EnqueueSelectedPlaylistItems()
    {
        if (PlaylistInfo == null || SelectedBatchFormat == null)
        {
            ShowNotification("Analise uma playlist antes de iniciar o download em lote.", "Warning");
            return;
        }

        var selected = PlaylistInfo.Items.Where(x => x.IsSelected && x.IsAvailable).ToList();
        if (selected.Count == 0)
        {
            ShowNotification("Nenhum vídeo disponível foi selecionado na playlist.", "Warning");
            return;
        }

        // Deduplicação interna na seleção de itens da playlist por identidade canônica do vídeo
        var distinctSelected = selected
            .GroupBy(x => !string.IsNullOrWhiteSpace(x.CanonicalKey) ? x.CanonicalKey : GetCanonicalVideoKey(x.VideoUrl, x.Id), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        // Evita adicionar vídeos cuja identidade canônica já esteja ativa ou aguardando na fila
        var activeKeys = new System.Collections.Generic.HashSet<string>(
            _downloadService.QueueItems
                .Where(x => x.IsActive)
                .Select(x => !string.IsNullOrWhiteSpace(x.CanonicalKey) ? x.CanonicalKey : GetCanonicalVideoKey(x.Request.VideoUrl)),
            StringComparer.OrdinalIgnoreCase);

        var itemsToEnqueue = distinctSelected
            .Where(x => !activeKeys.Contains(!string.IsNullOrWhiteSpace(x.CanonicalKey) ? x.CanonicalKey : GetCanonicalVideoKey(x.VideoUrl, x.Id)))
            .ToList();
        int skippedDuplicates = distinctSelected.Count - itemsToEnqueue.Count;

        if (itemsToEnqueue.Count == 0)
        {
            ShowNotification("Todos os vídeos selecionados já estão ativos ou aguardando na fila.", "Warning");
            CurrentTab = "Queue";
            return;
        }

        var baseFolder = string.IsNullOrWhiteSpace(DestinationFolder)
            ? AppConstants.DefaultDownloadFolder
            : DestinationFolder;

        var targetFolder = CreatePlaylistSubfolder
            ? Path.Combine(baseFolder, FileHelper.SanitizeFileName(PlaylistInfo.Title))
            : baseFolder;

        FileHelper.EnsureDirectoryExists(targetFolder);

        var isAudioOnly = IsBatchAudioOnlyMode || SelectedBatchFormat.IsAudioOnly;
        var batchId = Guid.NewGuid();
        int total = itemsToEnqueue.Count;

        for (int i = 0; i < itemsToEnqueue.Count; i++)
        {
            var item = itemsToEnqueue[i];
            var request = new DownloadRequest
            {
                VideoId = item.Id,
                VideoUrl = item.VideoUrl,
                VideoTitle = item.Title,
                Channel = item.Channel,
                DestinationFolder = targetFolder,
                Format = SelectedBatchFormat,
                Container = SelectedContainer ?? ContainerOption.DefaultOptions[0],
                AudioFormat = SelectedAudioFormat ?? AudioFormatOption.DefaultOptions[0],
                IsAudioOnly = isAudioOnly,
                BatchId = batchId,
                BatchTitle = PlaylistInfo.Title,
                BatchIndex = i + 1,
                BatchTotal = total,
                PlaylistIndex = item.PlaylistIndex,
                Platform = PlaylistInfo.Platform,
                CanonicalKey = item.CanonicalKey
            };

            _downloadService.EnqueueDownload(request, item.ThumbnailUrl);
        }

        var notifMsg = skippedDuplicates > 0
            ? $"Lote adicionado: {total} vídeo(s) da playlist '{PlaylistInfo.Title}' ({skippedDuplicates} duplicado(s) já na fila ignorados)."
            : $"Lote adicionado à fila: {total} vídeo(s) da playlist '{PlaylistInfo.Title}'";

        ShowNotification(notifMsg, "Success");
        CurrentTab = "Queue";
    }

    [RelayCommand]
    private void PasteAndAnalyze()
    {
        try
        {
            if (Clipboard.ContainsText())
            {
                var text = Clipboard.GetText()?.Trim();
                if (!string.IsNullOrEmpty(text))
                {
                    UrlInput = text;
                    _ = AnalyzeAsync();
                }
            }
        }
        catch (Exception ex)
        {
            ShowNotification("Falha ao acessar área de transferência.", "Warning");
            _logger?.Warning($"Erro ao ler área de transferência: {ex.Message}");
        }
    }

    [RelayCommand]
    private void StartDownload()
    {
        if (VideoInfo == null)
        {
            ShowNotification("Por favor, analise um vídeo antes de iniciar o download.", "Warning");
            return;
        }

        var selectedFmt = SelectedFormat;
        if (IsAudioOnlyMode && selectedFmt == null)
        {
            selectedFmt = FormatOptions.FirstOrDefault(x => x.IsAudioOnly) ?? FormatOptions.FirstOrDefault();
        }

        if (selectedFmt == null)
        {
            if (VideoInfo.Platform == PlatformType.TikTok && VideoInfo.WatermarkStatus == WatermarkStatus.Watermarked)
            {
                ShowNotification("Nenhuma fonte sem marca-d'água foi encontrada para este vídeo. Selecione e confirme explicitamente a opção com marca-d'água (ou baixe somente o áudio) para continuar.", "Warning");
                return;
            }

            if (VideoInfo.Platform == PlatformType.TikTok && VideoInfo.WatermarkStatus == WatermarkStatus.Unknown)
            {
                ShowNotification("O estado da marca-d'água não pôde ser verificado nos metadados. Selecione manualmente uma opção de qualidade (ou baixe somente o áudio) para continuar.", "Warning");
                return;
            }

            ShowNotification("Por favor, analise um vídeo antes de iniciar o download.", "Warning");
            return;
        }

        var isAudioOnly = IsAudioOnlyMode || selectedFmt.IsAudioOnly;
        if (!isAudioOnly && selectedFmt.RequiresWatermarkConsent && !AllowWatermarkedDownload)
        {
            ShowNotification("Confirme explicitamente a caixa de autorização para baixar a versão com marca-d'água.", "Warning");
            return;
        }

        // Verifica duplicata por identidade canônica na fila ativa
        var canonicalKey = !string.IsNullOrWhiteSpace(VideoInfo.CanonicalKey)
            ? VideoInfo.CanonicalKey
            : GetCanonicalVideoKey(VideoInfo.OriginalUrl, VideoInfo.Id);

        if (_downloadService.QueueItems.Any(x => x.IsActive && string.Equals(
            !string.IsNullOrWhiteSpace(x.CanonicalKey) ? x.CanonicalKey : GetCanonicalVideoKey(x.Request.VideoUrl),
            canonicalKey,
            StringComparison.OrdinalIgnoreCase)))
        {
            ShowNotification("Este vídeo já está ativo ou na fila de downloads.", "Warning");
            CurrentTab = "Queue";
            return;
        }

        if (string.IsNullOrWhiteSpace(DestinationFolder))
        {
            DestinationFolder = AppConstants.DefaultDownloadFolder;
        }

        FileHelper.EnsureDirectoryExists(DestinationFolder);

        var request = new DownloadRequest
        {
            VideoId = VideoInfo.Id,
            VideoUrl = VideoInfo.OriginalUrl,
            VideoTitle = VideoInfo.Title,
            Channel = VideoInfo.Channel,
            DestinationFolder = DestinationFolder,
            Format = selectedFmt,
            Container = SelectedContainer ?? ContainerOption.DefaultOptions[0],
            AudioFormat = SelectedAudioFormat ?? AudioFormatOption.DefaultOptions[0],
            IsAudioOnly = isAudioOnly,
            Platform = VideoInfo.Platform,
            CanonicalKey = VideoInfo.CanonicalKey
        };

        _downloadService.EnqueueDownload(request, VideoInfo.ThumbnailUrl);

        ShowNotification($"Download adicionado à fila: '{VideoInfo.Title}'", "Success");
        CurrentTab = "Queue";
    }

    [RelayCommand]
    public void CancelBatch(Guid batchId)
    {
        _downloadService.CancelBatch(batchId);
        var batch = ActiveBatches.FirstOrDefault(b => b.BatchId == batchId);
        var title = batch?.BatchTitle ?? "Lote";
        ShowNotification($"Download do lote '{title}' cancelado.", "Info");
        UpdateBatchProgress();
    }

    private void OnQueueItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DownloadItemViewModel.Status) ||
            e.PropertyName == nameof(DownloadItemViewModel.IsActive) ||
            e.PropertyName == nameof(DownloadItemViewModel.IsCompleted) ||
            e.PropertyName == nameof(DownloadItemViewModel.IsFailed) ||
            e.PropertyName == nameof(DownloadItemViewModel.IsCanceled) ||
            e.PropertyName == nameof(DownloadItemViewModel.ProgressPercentage))
        {
            UpdateBatchProgress();
        }
    }

    public void UpdateBatchProgress()
    {
        void RunUpdate()
        {
            var snapshot = QueueItems.ToList();
            var batchGroups = snapshot
                .Where(x => x.IsBatchItem && x.BatchId.HasValue)
                .GroupBy(x => x.BatchId!.Value)
                .ToList();

            var activeBatchIds = batchGroups.Select(g => g.Key).ToHashSet();

            for (int i = ActiveBatches.Count - 1; i >= 0; i--)
            {
                if (!activeBatchIds.Contains(ActiveBatches[i].BatchId))
                {
                    ActiveBatches.RemoveAt(i);
                }
            }

            foreach (var group in batchGroups)
            {
                var batchId = group.Key;
                var firstItem = group.First();
                var batchVm = ActiveBatches.FirstOrDefault(b => b.BatchId == batchId);

                if (batchVm == null)
                {
                    batchVm = new BatchProgressViewModel
                    {
                        BatchId = batchId,
                        BatchTitle = firstItem.BatchTitle ?? "Lote de Vídeos",
                        TotalItems = firstItem.BatchTotal.GetValueOrDefault(group.Count()),
                        Platform = firstItem.Platform
                    };
                    batchVm.CancelRequested += (_, id) => CancelBatch(id);
                    ActiveBatches.Add(batchVm);
                }

                batchVm.UpdateCounts(group);
            }
        }

        if (_dispatcher != null && !_dispatcher.CheckAccess())
        {
            _dispatcher.Invoke(RunUpdate);
        }
        else
        {
            RunUpdate();
        }
    }

    [RelayCommand]
    private void ChooseFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Selecionar pasta para salvar os vídeos",
            InitialDirectory = Directory.Exists(DestinationFolder) ? DestinationFolder : AppConstants.DefaultDownloadFolder
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            DestinationFolder = dialog.FolderName;
            _settingsService.Settings.DownloadFolder = DestinationFolder;
            _settingsService.SaveSettings();
        }
    }

    [RelayCommand]
    private void SwitchTab(string? tab)
    {
        if (!string.IsNullOrWhiteSpace(tab))
        {
            CurrentTab = tab;
            ClearNotification();
            if (tab == "Dependencies")
            {
                _ = DependenciesVm.CheckAsync();
            }
        }
    }

    [RelayCommand]
    private void ClearCompletedQueue()
    {
        _downloadService.ClearCompleted();
    }

    [RelayCommand]
    private void SetupNow()
    {
        IsInitialSetupVisible = true;
    }

    [RelayCommand]
    private void CloseSetup()
    {
        IsInitialSetupVisible = false;
        DependenciesReady = _dependencyManager.AreAllDependenciesInstalled();
    }

    [RelayCommand]
    private void OpenTools()
    {
        CurrentTab = "Dependencies";
        ClearNotification();
        _ = DependenciesVm.CheckAsync();
    }

    public void RefreshSessionAssistantState()
    {
        HasActiveYouTubeSession = _youTubeSessionService.HasActiveSession;
        YouTubeSessionStatusSummary = _youTubeSessionService.GetStatusSummary();
        IsFirefoxDetected = _youTubeSessionService.IsFirefoxDetected();
        SettingsVm?.RefreshYouTubeSessionState();
    }

    [RelayCommand]
    public async Task QuickUpdateYtDlpAsync()
    {
        if (IsUpdatingYtDlpQuick) return;

        if (_downloadService.HasActiveDownloads)
        {
            ShowNotification("Aguarde ou cancele os downloads em andamento antes de atualizar o yt-dlp.", "Warning");
            return;
        }

        IsUpdatingYtDlpQuick = true;
        ShowNotification("Atualizando yt-dlp para a versão mais recente...", "Info");

        try
        {
            var success = await _updateService.UpdateToolAsync("yt-dlp");
            await DependenciesVm.CheckAsync();
            SettingsVm.LoadFromSettings();

            if (success)
            {
                IsYtDlpUpdateAvailable = false;
                IsYouTubeAntiBotContext = false;
                ShowNotification("yt-dlp atualizado com sucesso! Tente analisar ou baixar novamente.", "Success");
            }
            else
            {
                ShowNotification("Não foi possível atualizar o yt-dlp no momento. Tente novamente na aba Ferramentas.", "Error");
            }
        }
        catch (Exception ex)
        {
            ShowNotification($"Erro ao atualizar yt-dlp: {ex.Message}", "Error");
        }
        finally
        {
            IsUpdatingYtDlpQuick = false;
        }
    }

    [RelayCommand]
    public void OpenYouTubeSessionAssistant()
    {
        RefreshSessionAssistantState();
        HasSessionAssistantFeedback = false;
        SessionAssistantFeedback = string.Empty;
        IsYouTubeSessionAssistantVisible = true;
    }

    [RelayCommand]
    public void CloseYouTubeSessionAssistant()
    {
        IsYouTubeSessionAssistantVisible = false;
    }

    [RelayCommand]
    public void OpenYouTubeRobotsInBrowser()
    {
        TryOpenSafeHttpUrl("https://www.youtube.com/robots.txt");
    }

    [RelayCommand]
    public void OpenUrlInBrowser(string? targetUrl = null)
    {
        var candidate = !string.IsNullOrWhiteSpace(targetUrl)
            ? targetUrl
            : (!string.IsNullOrWhiteSpace(VideoInfo?.OriginalUrl) ? VideoInfo.OriginalUrl : UrlInput);

        if (!TryOpenSafeHttpUrl(candidate))
        {
            ShowNotification("Nenhuma URL HTTP/HTTPS válida disponível para abrir no navegador.", "Warning");
        }
    }

    public static bool TryValidateSafeHttpUri(string? rawUrl, out Uri? safeUri)
    {
        safeUri = null;
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return false;
        }

        if (Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var parsed) &&
            (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps))
        {
            safeUri = parsed;
            return true;
        }

        return false;
    }

    private bool TryOpenSafeHttpUrl(string? rawUrl)
    {
        if (!TryValidateSafeHttpUri(rawUrl, out var safeUri) || safeUri == null)
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = safeUri.AbsoluteUri,
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            _logger?.Warning($"Falha ao abrir URL no navegador padrão: {ex.Message}");
            return false;
        }
    }

    [RelayCommand]
    public void PasteYouTubeSessionFromClipboard()
    {
        string? clipboardText = null;
        try
        {
            if (Clipboard.ContainsText())
            {
                clipboardText = Clipboard.GetText();
            }
        }
        catch (Exception ex)
        {
            _logger?.Warning($"Falha ao ler área de transferência no Assistente de Sessão: {ex.Message}");
            SetAssistantFeedback("Não foi possível acessar a área de transferência do Windows.", "Error");
            return;
        }

        var result = ImportYouTubeCookiesTextInternal(clipboardText);
        if (result.Success)
        {
            try
            {
                Clipboard.Clear();
            }
            catch { }
        }
    }

    public YouTubeSessionImportResult ImportYouTubeCookiesTextInternal(string? rawText)
    {
        var result = _youTubeSessionService.ImportNetscapeCookiesText(rawText);
        RefreshSessionAssistantState();

        var feedbackType = !result.Success
            ? "Error"
            : (result.HasAuthCookies ? "Success" : "Warning");

        SetAssistantFeedback(result.Message, feedbackType);
        return result;
    }

    [RelayCommand]
    private void ImportYouTubeCookiesFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Selecionar arquivo cookies.txt (Formato Netscape)",
            Filter = "Arquivos de Cookies (*.txt)|*.txt|Todos os arquivos (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FileName))
        {
            var result = _youTubeSessionService.ImportCookiesFromFile(dialog.FileName);
            RefreshSessionAssistantState();

            var feedbackType = !result.Success
                ? "Error"
                : (result.HasAuthCookies ? "Success" : "Warning");

            SetAssistantFeedback(result.Message, feedbackType);
        }
    }

    [RelayCommand]
    public void EnableFirefoxYouTubeSession()
    {
        var ok = _youTubeSessionService.EnableFirefoxSession(out var msg);
        RefreshSessionAssistantState();
        SetAssistantFeedback(msg, ok ? "Success" : "Warning");
    }

    [RelayCommand]
    public void DisconnectYouTubeSession()
    {
        _youTubeSessionService.ClearSession();
        RefreshSessionAssistantState();
        SetAssistantFeedback("Sessão desconectada e removida com segurança deste computador.", "Info");
    }

    [RelayCommand]
    public void RetryQueueItem(DownloadItemViewModel? item)
    {
        if (item == null || item.IsActive)
        {
            return;
        }

        var requestCopy = item.Request;
        var thumbCopy = item.ThumbnailUrl;
        _downloadService.RemoveDownload(item.Id);
        _downloadService.EnqueueDownload(requestCopy, thumbCopy);
    }

    private void SetAssistantFeedback(string message, string type)
    {
        SessionAssistantFeedback = message;
        SessionAssistantFeedbackType = type;
        HasSessionAssistantFeedback = !string.IsNullOrWhiteSpace(message);
    }

    public void ShowNotification(string message, string type = "Info")
    {
        StatusNotification = message;
        StatusType = type;
        HasStatusNotification = true;
    }

    [RelayCommand]
    public void ClearNotification()
    {
        HasStatusNotification = false;
        StatusNotification = string.Empty;
        CanRetryAnalysis = false;
        IsYouTubeAntiBotContext = false;
    }
}
