using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Core.Hypergryph;
using Starward.Features.Background;
using Starward.Features.CloudGame;
using Starward.Features.GameInstall;
using Starward.Features.Mods;
using Starward.Features.Overlay;
using Starward.Features.Shade;
using Starward.Features.ViewHost;
using Starward.GameInstall;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.System;


namespace Starward.Features.GameLauncher;

public sealed partial class GameLauncherPage : PageBase
{

    private readonly ILogger<GameLauncherPage> _logger = AppConfig.GetLogger<GameLauncherPage>();

    private readonly GameLauncherService _gameLauncherService = AppConfig.GetService<GameLauncherService>();

    private readonly GameInstallService _gameInstallService = AppConfig.GetService<GameInstallService>();

    private readonly HoYoPlayService _hoYoPlayService = AppConfig.GetService<HoYoPlayService>();

    private readonly HypergryphServerSwitchService _hypergryphServerSwitchService = AppConfig.GetService<HypergryphServerSwitchService>();


    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _dispatchTimer;


    public GameLauncherPage()
    {
        this.InitializeComponent();
        _dispatchTimer = DispatcherQueue.CreateTimer();
        _dispatchTimer.Interval = TimeSpan.FromMilliseconds(100);
        _dispatchTimer.Tick += UpdateGameInstallTaskProgress;
        _processTimer = DispatcherQueue.CreateTimer();
        _processTimer.Interval = TimeSpan.FromSeconds(1);
        _processTimer.Tick += CheckGameExited;
    }



    protected override void OnLoaded()
    {
        InitializeGameFeature();
        CheckGameVersion();
        UpdateGameInstallTask();
        CheckCloudGame();
        _ = InitializeGameServerAsync();
        WeakReferenceMessenger.Default.Register<GameInstallPathChangedMessage>(this, OnGameInstallPathChanged);
        WeakReferenceMessenger.Default.Register<MainWindowStateChangedMessage>(this, OnMainWindowStateChanged);
        WeakReferenceMessenger.Default.Register<RemovableStorageDeviceChangedMessage>(this, OnRemovableStorageDeviceChanged);
        WeakReferenceMessenger.Default.Register<GameInstallTaskStartedMessage>(this, OnGameInstallTaskStarted);
    }



    protected override void OnUnloaded()
    {
        CancelPageOperations();
        WeakReferenceMessenger.Default.UnregisterAll(this);
        _processTimer.Tick -= CheckGameExited;
        _processTimer.Stop();
        _dispatchTimer.Tick -= UpdateGameInstallTaskProgress;
        _dispatchTimer.Stop();
    }



    public bool IsOfficialWebsiteVisible => GetOfficialWebsiteUri(CurrentGameBiz) is not null;

    public bool IsStandaloneHypergryphAnnouncementVisible => HypergryphGameRegistry.HasCapability(CurrentGameBiz, HypergryphGameCapabilityKind.AnnouncementWindow);

    public bool IsSklandCommunityVisible => GetSklandCommunityUri(CurrentGameBiz) is not null;

    public bool IsHypergryphServerSwitchVisible => HypergryphServerSwitchService.IsSupported(CurrentGameBiz);

    public bool IsModWorkspaceVisible { get; private set; }

    private ModWorkspaceWindow? _modWorkspace;

    [RelayCommand]
    private void OpenModWorkspace()
    {
        if (_modWorkspace is not null)
        {
            _modWorkspace.Show();
            return;
        }
        var window = new ModWorkspaceWindow(CurrentGameId, GameInstallPath);
        _modWorkspace = window;
        window.Closed += (_, _) => _modWorkspace = null;
        window.CenterInScreen(980, 740);
        window.Activate();
    }


    private void InitializeGameFeature()
    {
        GameFeatureConfig feature = GameFeatureConfig.FromGameId(CurrentGameId);
        if (feature.SupportCloudGame)
        {
            Button_CloudGame.Visibility = Visibility.Visible;
        }
        OnPropertyChanged(nameof(IsOfficialWebsiteVisible));
        OnPropertyChanged(nameof(IsStandaloneHypergryphAnnouncementVisible));
        OnPropertyChanged(nameof(IsSklandCommunityVisible));
        OnPropertyChanged(nameof(IsHypergryphServerSwitchVisible));
        try
        {
            IsModWorkspaceVisible = CurrentGameId is not null && ModSettings.Current.FindAdapter(CurrentGameBiz) is not null;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogError(ex, "Read Mod workspace configuration");
            InAppToast.MainWindow?.Error(ex, "读取 Mod 工作区配置失败");
        }
        OnPropertyChanged(nameof(IsModWorkspaceVisible));
    }



    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InstalledLocateGameEnabled), nameof(CanLaunchMod))]
    public partial GameState GameState { get; set; }



    [RelayCommand]
    private async Task ClickStartGameButtonAsync()
    {
        if (UnloadCancellationToken.IsCancellationRequested) return;
        switch (GameState)
        {
            case GameState.None:
                break;
            case GameState.StartGame:
                await StartGameAsync();
                break;
            case GameState.GameIsRunning:
                break;
            case GameState.InstallGame:
                await InstallGameAsync();
                break;
            case GameState.LocateGame:
                await LocateGameAsync();
                break;
            case GameState.Installing:
                await ChangeGameInstallTaskStateAsync();
                break;
            case GameState.UpdateGame:
                await UpdateGameAsync();
                break;
            case GameState.UpdatePlugin:
                await UpdatePluginAsync();
                break;
            case GameState.ResumeDownload:
                await ResumeDownloadAsync();
                break;
            case GameState.ComingSoon:
                break;
            case GameState.Reservation:
                await OpenReservationUrlAsync();
                break;
            case GameState.HotUpdate:
                await HotUpdateAsync();
                break;
            default:
                break;
        }
    }




    #region Game Server


    public List<GameServerConfig>? GameServers { get; set => SetProperty(ref field, value); }

    [ObservableProperty]
    public partial GameServerConfig? SelectedGameServer { get; set; }
    partial void OnSelectedGameServerChanged(GameServerConfig? oldValue, GameServerConfig? newValue)
    {
        if (oldValue is not null && newValue is not null)
        {
            AppConfig.LastGameIdOfBH3Global = newValue.GameId;
            WeakReferenceMessenger.Default.Send(new BH3GlobalGameServerChangedMessage(newValue.GameId));
        }
    }


    /// <summary>
    /// 初始化区服选项，仅崩坏三国际服使用
    /// </summary>
    /// <returns></returns>
    private async Task InitializeGameServerAsync()
    {
        try
        {
            if (CurrentGameBiz == GameBiz.bh3_global)
            {
                GameInfo? gameInfo = await _hoYoPlayService.GetGameInfoAsync(CurrentGameId, UnloadCancellationToken);
                if (UnloadCancellationToken.IsCancellationRequested) return;
                if (gameInfo?.GameServerConfigs?.Count > 0)
                {
                    GameServers = gameInfo.GameServerConfigs;
                    if (GameServers.FirstOrDefault(x => x.GameId == CurrentGameId.Id) is GameServerConfig config)
                    {
                        SelectedGameServer = config;
                    }
                    else
                    {
                        SelectedGameServer = GameServers.FirstOrDefault();
                        if (SelectedGameServer is not null)
                        {
                            AppConfig.LastGameIdOfBH3Global = SelectedGameServer.GameId;
                            WeakReferenceMessenger.Default.Send(new BH3GlobalGameServerChangedMessage(SelectedGameServer.GameId));
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Initialize game server");
        }
    }



    #endregion



    #region Game Version


    public string? GameInstallPath
    {
        get;
        set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(CanLaunchMod)); }
    }

    /// <summary>
    /// 可移动存储设备提示
    /// </summary>
    public bool IsInstallPathRemovableTipEnabled { get; set => SetProperty(ref field, value); }

    /// <summary>
    /// 已安装？定位游戏
    /// </summary>
    public bool InstalledLocateGameEnabled => GameState is GameState.InstallGame && !IsInstallPathRemovableTipEnabled;

    /// <summary>
    /// 预下载按钮是否可用
    /// </summary>
    public bool IsPredownloadButtonEnabled { get; set => SetProperty(ref field, value); }

    /// <summary>
    /// 预下载是否完成
    /// </summary>
    public bool IsPredownloadFinished { get; set => SetProperty(ref field, value); }

    private Version? localGameVersion;

    private Version? latestGameVersion;

    private string? reservationUrl;


    /// <summary>
    /// 是否显示 DX12 选项
    /// </summary>
    public bool IsDX12OptionVisible { get; set => SetProperty(ref field, value); }


    /// <summary>
    /// DX12 配置
    /// </summary>
    public GameDXConfig? DXConfig { get; set => SetProperty(ref field, value); }


    /// <summary>
    /// 启用 DX12
    /// </summary>
    private bool _enableDX12;
    public bool EnableDX12
    {
        get => _enableDX12; set
        {
            if (SetProperty(ref _enableDX12, value))
            {
                AppConfig.SetEnableDX12(CurrentGameId, value);
            }
        }
    }


    private CancellationTokenSource? _checkGameVersionTokenSource;



    private async void CheckGameVersion()
    {
        if (UnloadCancellationToken.IsCancellationRequested) return;
        _checkGameVersionTokenSource?.Cancel();
        using var check = CancellationTokenSource.CreateLinkedTokenSource(UnloadCancellationToken);
        _checkGameVersionTokenSource = check;
        CancellationToken cancellation = check.Token;

        // 缓存命中或底层忽略取消时，仍需阻止旧请求写回页面。
        async Task<T> CurrentAsync<T>(Task<T> task)
        {
            T value = await task;
            cancellation.ThrowIfCancellationRequested();
            return value;
        }

        OnPropertyChanged(nameof(CanLaunchMod));
        try
        {
            string? path = GameLauncherService.GetGameInstallPath(CurrentGameId, out bool storageRemoved);
            if (storageRemoved || !string.Equals(path, GameInstallPath, StringComparison.OrdinalIgnoreCase))
            {
                GameProcess = null;
                RunningGameTime = null;
            }
            GameInstallPath = path;
            Button_PlayTime.Visibility = Visibility.Visible;
            IsInstallPathRemovableTipEnabled = storageRemoved;
            IsPredownloadButtonEnabled = _gameInstallService.GetGameInstallTask(CurrentGameId)?.Operation == GameInstallOperation.Predownload;
            IsPredownloadFinished = false;
            IsDX12OptionVisible = false;
            reservationUrl = null;
            localGameVersion = null;
            latestGameVersion = null;
            if (CurrentGameBiz.IsHypergryph() || CurrentGameBiz.IsLocalOnly())
            {
                GameState uninstalledState = GameLauncherService.CanInstallGamePackage(CurrentGameBiz) ? GameState.InstallGame
                    : GameLauncherService.CanDirectLaunchGame(CurrentGameBiz) ? GameState.LocateGame : GameState.Unsupported;
                if (GameInstallPath is null || storageRemoved)
                {
                    if (AppConfig.GetEnableThirdPartyTool(CurrentGameId) && File.Exists(GameLauncherService.GetThirdPartyToolPath(CurrentGameId)))
                    {
                        GameState = GameState.StartGame;
                    }
                    else
                    {
                        GameState = uninstalledState;
                    }
                    return;
                }
                bool isHypergryphExeExists = GameLauncherService.CanDirectLaunchGame(CurrentGameBiz)
                    && await CurrentAsync(_gameLauncherService.IsGameExeExistsAsync(CurrentGameId, cancellation: cancellation));
                if (isHypergryphExeExists || (AppConfig.GetEnableThirdPartyTool(CurrentGameId) && File.Exists(GameLauncherService.GetThirdPartyToolPath(CurrentGameId))))
                {
                    GameState = GameState.StartGame;
                    bool running = await CurrentAsync(CheckGameRunningAsync(cancellation));
                    if (isHypergryphExeExists && !running && GameLauncherService.CanInstallGamePackage(CurrentGameBiz))
                    {
                        localGameVersion = await CurrentAsync(_gameLauncherService.GetLocalGameVersionAsync(CurrentGameId, cancellation: cancellation));
                        (latestGameVersion, _) = await CurrentAsync(_gameLauncherService.GetLatestGameVersionAsync(CurrentGameId, cancellation));
                        if (GameState != GameState.GameIsRunning && latestGameVersion is not null && (localGameVersion is null || latestGameVersion > localGameVersion))
                        {
                            GameState = GameState.UpdateGame;
                        }
                    }
                }
                else
                {
                    GameState = GameLauncherService.CanInstallGamePackage(CurrentGameBiz) ? GameState.ResumeDownload : uninstalledState;
                }
                return;
            }
            if (GameInstallPath is null || storageRemoved)
            {
                if (await CurrentAsync(CheckGameReservationAsync(cancellation)))
                {
                    Button_PlayTime.Visibility = Visibility.Collapsed;
                    GameState = GameState.Reservation;
                }
                else
                {
                    GameState = GameState.InstallGame;
                }
                return;
            }
            bool isGameExeExists = await CurrentAsync(_gameLauncherService.IsGameExeExistsAsync(CurrentGameId, cancellation: cancellation));
            localGameVersion = await CurrentAsync(_gameLauncherService.GetLocalGameVersionAsync(CurrentGameId, cancellation: cancellation));
            if (isGameExeExists && localGameVersion != null)
            {
                GameState = GameState.StartGame;
            }
            else
            {
                GameState = GameState.ResumeDownload;
                return;
            }
            bool gameRunning = await CurrentAsync(CheckGameRunningAsync(cancellation));
            (latestGameVersion, var predownloadGameVersion) = await CurrentAsync(_gameLauncherService.GetLatestGameVersionAsync(CurrentGameId, cancellation));
            if (!gameRunning && GameState != GameState.GameIsRunning && latestGameVersion > localGameVersion)
            {
                GameState = GameState.UpdateGame;
                return;
            }
            if (predownloadGameVersion > localGameVersion)
            {
                IsPredownloadButtonEnabled = true;
                IsPredownloadFinished = await CurrentAsync(_gameLauncherService.CheckPreDownloadFinishedAsync(CurrentGameId, cancellation: cancellation));
            }
            await CheckDX12ConfigAsync(cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (GameState is not GameState.GameIsRunning)
            {
                if (await CurrentAsync(_gameLauncherService.CheckPluginUpdateAsync(CurrentGameId, cancellation: cancellation)))
                {
                    GameState = GameState.UpdatePlugin;
                }
                else
                {
                    try
                    {
                        if (await CurrentAsync(_gameLauncherService.CheckGenshinHotUpdateAsync(CurrentGameId, cancellation: cancellation)))
                        {
                            GameState = GameState.HotUpdate;
                        }
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "CheckGenshinHotUpdateAsync");
                        if (ex.Message.Contains("CutsceneDispatchInfo"))
                        {
                            InAppToast.MainWindow?.Warning(Lang.StartGameButton_HotUpdate, Lang.GameLauncherSettingDialog_CutsceneResourceManifestIsUnavailable);
                        }
                        else
                        {
                            InAppToast.MainWindow?.Warning(Lang.GameLauncherPage_HotUpdateCheckFailed, ex.Message);
                        }
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (miHoYoApiException ex) when (!cancellation.IsCancellationRequested && ex.ReturnCode is -100 or -403)
        {
            if (ex.ReturnCode is -100)
            {
                InAppToast.MainWindow?.Warning(null, Lang.InstallGameDialog_LoginExpiredPleaseLogInAgain);
            }
            if (ex.ReturnCode is -403)
            {
                InAppToast.MainWindow?.Warning(null, Lang.InstallGameDialog_CurrentAccountDoesnTHaveBetaTestingAccess);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Check game version");
        }
        finally
        {
            if (ReferenceEquals(_checkGameVersionTokenSource, check))
            {
                _checkGameVersionTokenSource = null;
                OnPropertyChanged(nameof(CanLaunchMod));
            }
        }
    }


    private async Task<bool> CheckGameReservationAsync(CancellationToken cancellation)
    {
        try
        {
            var gameInfo = await _hoYoPlayService.GetGameInfoAsync(CurrentGameId, cancellation);
            if (cancellation.IsCancellationRequested || gameInfo is null)
            {
                return false;
            }
            if (gameInfo.DisplayStatus is GameInfoDisplayStatus.LAUNCHER_GAME_DISPLAY_STATUS_RESERVATION_ENABLED)
            {
                reservationUrl = gameInfo.Reservation?.Link;
                return true;
            }
        }
        catch { }
        return false;
    }


    private async Task OpenReservationUrlAsync()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(reservationUrl))
            {
                await Launcher.LaunchUriAsync(new(reservationUrl));
            }
        }
        catch { }
    }


    /// <summary>
    /// 检查 DX12 配置
    /// </summary>
    /// <returns></returns>
    private async Task CheckDX12ConfigAsync(CancellationToken cancellation)
    {
        try
        {
            var gameConfig = await _hoYoPlayService.GetGameConfigAsync(CurrentGameId, cancellation);
            if (!cancellation.IsCancellationRequested && gameConfig?.EnableDxSwitch is true)
            {
                var config = await _hoYoPlayService.GetDXConfigAsync(CurrentGameId, GPUInfoHelper.GetGPUInfos(), cancellation);
                if (cancellation.IsCancellationRequested) return;
                DXConfig = config;
                if (DXConfig?.EnableDXSwitch is true && !DXConfig.AutoMode)
                {
                    IsDX12OptionVisible = true;
                    _enableDX12 = AppConfig.GetEnableDX12(CurrentGameId) ?? DXConfig.UseDX12ByDefault;
                    OnPropertyChanged(nameof(EnableDX12));
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Check DX12 config");
        }
    }


    /// <summary>
    /// 显示 DX12 说明对话框
    /// </summary>
    private async void Hyperlink_DX12Intro_Click(Hyperlink sender, HyperlinkClickEventArgs args)
    {
        if (DXConfig is not null)
        {
            await new DX12IntroDialog { GameDXConfig = DXConfig, XamlRoot = this.XamlRoot }.ShowAsync();
        }
    }


    /// <summary>
    /// 定位游戏路径
    /// </summary>
    /// <returns></returns>
    private async Task LocateGameAsync()
    {
        try
        {
            string? folder = await FileDialogHelper.PickFolderAsync(this.XamlRoot);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                if (DriveHelper.GetDriveType(folder) is DriveType.Network && !new Uri(folder).IsUnc)
                {
                    InAppToast.MainWindow?.Warning(null, Lang.InstallGameDialog_MappedNetworkDrivesAreNotSupportedPleaseUseANetworkSharePathStartingWithDoubleBackslashes, 0);
                }
                else
                {
                    await _gameLauncherService.ValidateLocatedGameAsync(CurrentGameId, folder, UnloadCancellationToken);
                    await _gameInstallService.ChangePathAsync(CurrentGameId, folder,
                        () => _gameLauncherService.ChangeGameInstallPath(CurrentGameId, folder));
                    WeakReferenceMessenger.Default.Send(new GameInstallPathChangedMessage());
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Locate game");
            InAppToast.MainWindow?.Error(ex);
        }
    }


    /// <summary>
    /// 定位游戏路径
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="args"></param>
    private async void Hyperlink_LocateGame_Click(Hyperlink sender, HyperlinkClickEventArgs args)
    {
        await LocateGameAsync();
    }


    private void OnGameInstallPathChanged(object _, GameInstallPathChangedMessage message)
    {
        if (DispatcherQueue is not null && !DispatcherQueue.HasThreadAccess)
        {
            DispatcherQueue.TryEnqueue(() => OnGameInstallPathChanged(_, message));
            return;
        }
        CheckGameVersion();
        UpdateGameInstallTask();
    }


    private void OnMainWindowStateChanged(object _, MainWindowStateChangedMessage message)
    {
        try
        {
            if (message.Activate && (message.ElapsedOver(TimeSpan.FromMinutes(10)) || message.IsCrossingHour))
            {
                CheckGameVersion();
            }
        }
        catch { }
    }


    private void OnRemovableStorageDeviceChanged(object _, RemovableStorageDeviceChangedMessage message)
    {
        try
        {
            CheckGameVersion();
        }
        catch { }
    }


    #endregion



    #region Start Game

    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _processTimer;


    [ObservableProperty]
    private partial Process? GameProcess { get; set; }


    partial void OnGameProcessChanged(Process? oldValue, Process? newValue)
    {
        _processTimer.Stop();
        if (newValue != null && !UnloadCancellationToken.IsCancellationRequested)
        {
            _processTimer.Start();
            RunningGameInfo = $"{newValue.ProcessName}.exe ({newValue.Id})";
            RunningGameService.AddRuninngGame(CurrentGameBiz, newValue);
            if (CurrentGameBiz.Game is GameBiz.hyg)
            {
                GameLauncherService.FreePlanetClipCursor();
            }
        }
        else
        {
            RunningGameInfo = null;
            _logger.LogInformation("Game process exited");
        }
    }


    public string? RunningGameInfo { get; set => SetProperty(ref field, value); }


    public string? RunningGameTime { get; set => SetProperty(ref field, value); }


    private async Task<bool> CheckGameRunningAsync(CancellationToken cancellation)
    {
        try
        {
            var process = await _gameLauncherService.GetGameProcessAsync(CurrentGameId, cancellation);
            cancellation.ThrowIfCancellationRequested();
            GameProcess = process;
            if (GameProcess != null)
            {
                GameState = GameState.GameIsRunning;
                RunningGameTime = TimeSpanToString(DateTime.Now - GameProcess.StartTime);
                _logger.LogInformation("Game is running ({name}, {pid})", GameProcess.ProcessName, GameProcess.Id);
                return true;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Check running game {GameId}.", CurrentGameId);
        }
        return false;
    }


    private void CheckGameExited(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        if (GameProcess is not { } process || UnloadCancellationToken.IsCancellationRequested)
        {
            sender.Stop();
            return;
        }
        try
        {
            if (process.HasExited)
            {
                GameProcess = null;
                RunningGameTime = null;
                CheckGameVersion();
            }
            else
            {
                RunningGameTime = TimeSpanToString(DateTime.Now - process.StartTime);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Read running game state.");
        }
    }


    private static string TimeSpanToString(TimeSpan value)
    {
        return $"{value.Days * 24 + value.Hours:D2}:{value.Minutes:D2}:{value.Seconds:D2}";
    }


    [RelayCommand]
    private void OpenHypergryphAnnouncementWindow()
    {
        try
        {
            if (!HypergryphGameRegistry.HasCapability(CurrentGameBiz, HypergryphGameCapabilityKind.AnnouncementWindow))
            {
                return;
            }
            new ArknightsAnnouncementWindow(CurrentGameBiz)
            {
                ParentWindowHandle = (nint)this.XamlRoot.ContentIslandEnvironment.AppWindowId.Value,
            }.Activate();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Open Hypergryph announcement window {GameBiz}", CurrentGameBiz);
        }
    }


    [RelayCommand]
    private async Task OpenOfficialWebsiteAsync()
    {
        try
        {
            Uri? uri = GetOfficialWebsiteUri(CurrentGameBiz);
            if (uri is not null)
            {
                await Launcher.LaunchUriAsync(uri);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Open official website {GameBiz}", CurrentGameBiz);
        }
    }


    [RelayCommand]
    private async Task OpenSklandCommunityAsync()
    {
        try
        {
            Uri? uri = GetSklandCommunityUri(CurrentGameBiz);
            if (uri is not null)
            {
                await Launcher.LaunchUriAsync(uri);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Open Skland community {GameBiz}", CurrentGameBiz);
        }
    }


    [RelayCommand]
    private async Task OpenHypergryphServerSwitchSettingAsync()
    {
        if (!HypergryphServerSwitchService.IsSupported(CurrentGameBiz))
        {
            return;
        }
        await new GameLauncherSettingDialog { CurrentGameId = this.CurrentGameId, InitialTabIndex = 1, XamlRoot = this.XamlRoot }.ShowAsync();
    }


    private static Uri? GetOfficialWebsiteUri(GameBiz gameBiz)
    {
        string? url = gameBiz.Value switch
        {
            GameBiz.arknights_cn or GameBiz.arknights_bilibili => "https://ak.hypergryph.com/",
            GameBiz.arknights_global => "https://www.arknights.global/",
            GameBiz.endfield_cn or GameBiz.endfield_bilibili => "https://endfield.hypergryph.com/",
            GameBiz.endfield_global => "https://endfield.gryphline.com/",
            _ => null,
        };
        return url is null ? null : new Uri(url);
    }


    private static Uri? GetSklandCommunityUri(GameBiz gameBiz)
    {
        string? url = gameBiz.Value switch
        {
            GameBiz.arknights_cn or GameBiz.arknights_bilibili => "https://www.skland.com/game/arknights",
            GameBiz.endfield_cn or GameBiz.endfield_bilibili => "https://www.skland.com/game/endfield",
            _ => null,
        };
        return url is null ? null : new Uri(url);
    }


    private async Task<bool> TrySwitchHypergryphServerAsync()
    {
        if (!HypergryphServerSwitchService.IsSupported(CurrentGameBiz))
        {
            return true;
        }
        string? payloadPath = AppConfig.GetHypergryphServerSwitchPayloadPath(CurrentGameBiz);
        if (string.IsNullOrWhiteSpace(payloadPath))
        {
            return true;
        }
        try
        {
            var gameId = CurrentGameId;
            string? registeredPath = GameLauncherService.GetGameInstallPath(gameId);
            string? installPath = registeredPath;
            string? exeName = GameLauncherService.GetGameExeName(CurrentGameBiz);
            string? expectedExecutablePath = string.IsNullOrWhiteSpace(installPath) || string.IsNullOrWhiteSpace(exeName)
                ? null
                : Path.Join(installPath, exeName);
            if (string.IsNullOrWhiteSpace(installPath) && AppConfig.GetEnableThirdPartyTool(CurrentGameId))
            {
                string? customLaunchPath = GameLauncherService.GetThirdPartyToolPath(CurrentGameId);
                if (File.Exists(customLaunchPath))
                {
                    installPath = Path.GetDirectoryName(customLaunchPath);
                    expectedExecutablePath = customLaunchPath;
                }
            }
            LocalServerSwitchPlan plan = _hypergryphServerSwitchService.CreatePlan(CurrentGameBiz, installPath, payloadPath, expectedExecutablePath);
            if (_hypergryphServerSwitchService.IsExpectedGameRunning(plan))
            {
                InAppToast.MainWindow?.Warning(null, "Close the game before switching server files.");
                return false;
            }
            string content = string.Format(
                Lang.GameLauncherPage_ServerSwitchConfirm,
                plan.Files.Count,
                FormatServerSwitchBytes(plan.TotalBytes),
                plan.PayloadPath,
                plan.GameRootPath,
                plan.ExistingTargetFileCount);
            var dialog = new ContentDialog
            {
                Title = Lang.Common_Attention,
                Content = new TextBlock { Text = content, TextWrapping = TextWrapping.Wrap },
                PrimaryButtonText = Lang.Common_Confirm,
                SecondaryButtonText = Lang.Common_Cancel,
                DefaultButton = ContentDialogButton.Secondary,
                XamlRoot = this.XamlRoot,
            };
            if (await dialog.ShowAsync() is not ContentDialogResult.Primary)
            {
                return false;
            }
            bool StillSelected() => !UnloadCancellationToken.IsCancellationRequested
                && GameInstallIdentity.Comparer.Equals(gameId, CurrentGameId)
                && string.Equals(registeredPath, GameLauncherService.GetGameInstallPath(gameId), StringComparison.OrdinalIgnoreCase)
                && string.Equals(payloadPath, AppConfig.GetHypergryphServerSwitchPayloadPath(CurrentGameBiz), StringComparison.OrdinalIgnoreCase)
                && (registeredPath is not null || (AppConfig.GetEnableThirdPartyTool(gameId)
                    && string.Equals(expectedExecutablePath, GameLauncherService.GetThirdPartyToolPath(gameId), StringComparison.OrdinalIgnoreCase)))
                && GameDirectory.Resolve(installPath!).Equals(plan.GameRootPath, StringComparison.OrdinalIgnoreCase)
                && GameDirectory.Resolve(payloadPath).Equals(plan.PayloadPath, StringComparison.OrdinalIgnoreCase);
            if (!StillSelected()) return false;
            await _hypergryphServerSwitchService.SwitchAsync(plan, UnloadCancellationToken, StillSelected);
            return StillSelected();
        }
        catch (OperationCanceledException) when (UnloadCancellationToken.IsCancellationRequested || App.Current.IsExiting)
        {
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hypergryph server switch failed for {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
            return false;
        }
    }


    private static string FormatServerSwitchBytes(long bytes)
    {
        const double KB = 1024;
        const double MB = KB * 1024;
        const double GB = MB * 1024;
        return bytes switch
        {
            >= (long)GB => $"{bytes / GB:F2} GB",
            >= (long)MB => $"{bytes / MB:F2} MB",
            >= (long)KB => $"{bytes / KB:F2} KB",
            _ => $"{bytes} B",
        };
    }


    public bool IsModLaunchIdle { get; private set => SetProperty(ref field, value); } = true;
    public string ModLaunchLabel { get; private set; } = "Mod 启动";

    private void SetModLaunchLabel(string label)
    {
        ModLaunchLabel = label;
        OnPropertyChanged(nameof(ModLaunchLabel));
    }
    private bool ModTargetReady => _checkGameVersionTokenSource is null && GameState == GameState.StartGame && !string.IsNullOrWhiteSpace(GameInstallPath);
    public bool CanLaunchMod => IsModLaunchIdle && ModTargetReady;

    private void SetModLaunching(bool launching)
    {
        IsModLaunchIdle = !launching;
        OnPropertyChanged(nameof(CanLaunchMod));
        SetModLaunchLabel(launching ? "等待游戏…" : "Mod 启动");
    }

    [RelayCommand]
    private async Task LaunchModAsync()
    {
        if (!CanLaunchMod || !IsModWorkspaceVisible || GameInstallPath is not { } path) return;
        var game = CurrentGameId;
        var token = UnloadCancellationToken;
        SetModLaunching(true);
        try
        {
            var mods = AppConfig.GetService<ModManagementService>();
            var (target, environment, launchConfirmed) = await Task.Run(() =>
            {
                var installation = mods.GetInstallation(game.GameBiz, path);
                var profile = mods.GetProfile(installation);
                if (profile.Environment?.LauncherPath is not null) _ = mods.GetLaunchStartInfo(installation);
                return (installation, profile.Environment, profile.LaunchConfirmed);
            }, token);
            token.ThrowIfCancellationRequested();
            bool setup = environment?.LauncherPath is null;
            string importer = mods.Settings.GetAdapter(game.GameBiz).Importer;
            if (setup || !launchConfirmed)
            {
                string details = setup
                    ? $"将从 GitHub 下载并运行官方 XXMI 便携版 {mods.Settings.PortableVersion}，自动校验并安装 {importer} 和运行库。此绑定以后点击 Mod 启动将直接启动游戏。\n"
                        + (environment is null ? "" : $"将复制当前 Mods 到新环境，原目录保留，可从历史切回。\n来源：{environment.ModsPath}\n")
                    : $"启动器：{environment!.LauncherPath}\nMods：{environment.ModsPath}\n";
                var result = await new ContentDialog
                {
                    XamlRoot = XamlRoot,
                    Title = setup ? $"配置 {importer} 并启动？" : $"使用 {importer} 启动游戏？",
                    Content = $"游戏：{target.InstallPath}\n{details}\n仅运行可信环境。XXMI 可能联网更新或弹出提示，请自行确认游戏条款与账号风险。本次不使用 Starward 着色器联动。",
                    PrimaryButtonText = setup ? "配置并启动" : "Mod 启动",
                    SecondaryButtonText = setup ? "管理已有环境" : "",
                    CloseButtonText = "取消",
                    DefaultButton = ContentDialogButton.Close,
                }.ShowAsync();
                if (result == ContentDialogResult.Secondary)
                {
                    CheckTarget();
                    OpenModWorkspace();
                    return;
                }
                if (result != ContentDialogResult.Primary) return;
            }
            CheckTarget();
            if (setup)
            {
                InAppToast.MainWindow?.Information($"正在准备 {importer}，安装完成后将自动启动游戏。");
                environment = await mods.SetupLauncherAsync(target, environment, AppConfig.GetService<ModMarketService>(), CheckTarget, SetModLaunchLabel, token);
                SetModLaunchLabel("等待游戏…");
                CheckTarget();
            }
            if (game.GameBiz.IsHypergryph() && !await TrySwitchHypergryphServerAsync()) return;
            CheckTarget();
            var process = await _gameLauncherService.StartModGameAsync(game, target, environment!, token);
            if (token.IsCancellationRequested || !IsLoaded || game != CurrentGameId || path != GameInstallPath)
            {
                process.Dispose();
                return;
            }
            ShowStartedGame(process);

            void CheckTarget()
            {
                token.ThrowIfCancellationRequested();
                if (App.Current.IsExiting || !IsLoaded || !ModTargetReady || game != CurrentGameId || path != GameInstallPath)
                    throw new InvalidOperationException("游戏状态或目录已改变，请重新确认启动。");
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Mod launch for {Game}", game);
            InAppToast.MainWindow?.Error(ex, "Mod 启动失败，请重试或在 Mod 工作区绑定完整环境");
        }
        finally { SetModLaunching(false); }
    }

    private void ShowStartedGame(Process process)
    {
        _checkGameVersionTokenSource?.Cancel();
        GameState = GameState.GameIsRunning;
        GameProcess = process;
        WeakReferenceMessenger.Default.Send(new GameStartedMessage());
    }

    [RelayCommand]
    private async Task StartGameAsync()
    {
        try
        {
            var gameId = CurrentGameId;
            bool shadeConsent = false;
            if (AppConfig.GetService<ShadeService>().IsEnabled(CurrentGameBiz))
            {
                var result = await new ContentDialog
                {
                    XamlRoot = XamlRoot,
                    Title = "确认着色器联动",
                    Content = "将执行本地 HoYoShade 配置生成器与注入器。第三方运行时可能终止同名进程、改写游戏 ReShade.ini、清理旧 DLL/addon/着色器文件并修改 DLL 权限。\n\nStarward 仅自动备份 ReShade.ini，其他文件与权限请自行备份。运行时需要与游戏匹配的进程权限，兼容性和游戏服务条款需自行确认。继续？",
                    PrimaryButtonText = "确认并启动",
                    CloseButtonText = "取消",
                    DefaultButton = ContentDialogButton.Close,
                }.ShowAsync();
                if (result != ContentDialogResult.Primary)
                {
                    return;
                }
                shadeConsent = true;
            }
            if (UnloadCancellationToken.IsCancellationRequested || !GameInstallIdentity.Comparer.Equals(gameId, CurrentGameId)) return;
            if (CurrentGameBiz.IsHypergryph() && !await TrySwitchHypergryphServerAsync()) return;
            if (App.Current.IsExiting || UnloadCancellationToken.IsCancellationRequested) return;
            string? launchPath = GameInstallPath;
            var process = await _gameLauncherService.StartGameAsync(gameId, shadeConsent: shadeConsent, cancellation: UnloadCancellationToken);
            if (UnloadCancellationToken.IsCancellationRequested || !GameInstallIdentity.Comparer.Equals(gameId, CurrentGameId)
                || !string.Equals(launchPath, GameInstallPath, StringComparison.OrdinalIgnoreCase)) return;
            if (process is null && shadeConsent)
            {
                var mode = AppConfig.GetService<ShadeService>().GetProfile(CurrentGameBiz).LaunchMode;
                if (mode is ShadeLaunchMode.InjectorOnly or ShadeLaunchMode.CustomProcess)
                {
                    InAppToast.MainWindow?.Information("着色器运行时已就绪，正在等待目标进程。详情见运行日志。");
                }
                else if (mode == ShadeLaunchMode.PhotographyOnly)
                {
                    InAppToast.MainWindow?.Information("摄影插件已启动，由插件管理游戏启动。");
                }
            }
            if (process is not null)
            {
                ShowStartedGame(process);
            }
        }
        catch (OperationCanceledException) when (UnloadCancellationToken.IsCancellationRequested) { }
        catch (ShadeLaunchException ex)
        {
            _logger.LogError(ex, "Start game with HoYoShade");
            InAppToast.MainWindow?.Error(ex, "着色器联动失败");
        }
        catch (FileNotFoundException)
        {
            CheckGameVersion();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Start game");
            InAppToast.MainWindow?.Error(ex);
        }
    }


    #endregion



    #region Install Game


    private async Task InstallGameAsync()
    {
        try
        {
            if (!GameLauncherService.CanInstallGamePackage(CurrentGameBiz))
            {
                await LocateGameAsync();
                return;
            }
            if (_gameInstallTask is null)
            {
                await new InstallGameDialog { CurrentGameId = CurrentGameId, XamlRoot = this.XamlRoot, }.ShowAsync();
            }
            else
            {
                await ChangeGameInstallTaskStateAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Install game {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    private async Task ResumeDownloadAsync()
    {
        try
        {
            if (!Directory.Exists(GameInstallPath))
            {
                CheckGameVersion();
                return;
            }
            var task = await _gameInstallService.ResumeDownloadAsync(CurrentGameId, GameInstallPath, UnloadCancellationToken);
            if (task is not null)
            {
                _gameInstallTask = task;
                StartProgressTimer();
            }
            else
            {
                InAppToast.MainWindow?.Error(Lang.GachaLogPage_OperationCanceled);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Resume download {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    [RelayCommand]
    private async Task PredownloadAsync()
    {
        try
        {
            if (_gameInstallTask is null)
            {
                await new PreDownloadDialog { CurrentGameId = this.CurrentGameId, XamlRoot = this.XamlRoot }.ShowAsync();
            }
            else if (_gameInstallTask.Operation is GameInstallOperation.Predownload)
            {
                if (_gameInstallTask.State is RunnerState.Stop or RunnerState.Paused or RunnerState.Error or RunnerState.Queue)
                {
                    _gameInstallTask = await _gameInstallService.ContinueTaskAsync(_gameInstallTask);
                    StartProgressTimer();
                }
                else if (_gameInstallTask.State is RunnerState.Running)
                {
                    _gameInstallTask = await _gameInstallService.PauseTaskAsync(_gameInstallTask);
                    StartProgressTimer();
                }
                else
                {
                    // GameInstallState.Stop
                    CheckGameVersion();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, nameof(PredownloadAsync));
            if (_gameInstallTask?.Operation is GameInstallOperation.Predownload)
            {
                _gameInstallTask.State = RunnerState.Error;
                _gameInstallTask.ErrorMessage = ex.Message;
            }
            else
            {
                InAppToast.MainWindow?.Error(ex);
            }
        }
    }


    private async Task UpdateGameAsync()
    {
        try
        {
            if (Directory.Exists(GameInstallPath)
                && latestGameVersion is not null
                && (latestGameVersion > localGameVersion || (localGameVersion is null && CurrentGameBiz.IsHypergryph() && GameLauncherService.CanInstallGamePackage(CurrentGameBiz))))
            {
                GameInstallProgress? task = await _gameInstallService.StartUpdateAsync(CurrentGameId, GameInstallPath, UnloadCancellationToken);
                if (task is not null)
                {
                    _gameInstallTask = task;
                    StartProgressTimer();
                }
                else
                {
                    InAppToast.MainWindow?.Error(Lang.GachaLogPage_OperationCanceled);
                }
            }
            else
            {
                CheckGameVersion();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update game {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    private async Task UpdatePluginAsync()
    {
        try
        {
            if (GameState is not GameState.GameIsRunning && Directory.Exists(GameInstallPath))
            {
                GameInstallProgress? task = await _gameInstallService.StarUpdatePluginAsync(CurrentGameId, GameInstallPath!, UnloadCancellationToken);
                if (task is not null)
                {
                    _gameInstallTask = task;
                    StartProgressTimer();
                }
            }
            else
            {
                CheckGameVersion();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update plugin {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    private async Task HotUpdateAsync()
    {
        try
        {
            if (GameState is not GameState.GameIsRunning && Directory.Exists(GameInstallPath))
            {
                GameInstallProgress? task = await _gameInstallService.StarHotUpdateAsync(CurrentGameId, GameInstallPath!, UnloadCancellationToken);
                if (task is not null)
                {
                    _gameInstallTask = task;
                    StartProgressTimer();
                }
            }
            else
            {
                CheckGameVersion();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update plugin {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    #endregion



    #region Game Install Task


    private GameInstallProgress? _gameInstallTask;


    private async Task ChangeGameInstallTaskStateAsync()
    {
        try
        {
            if (_gameInstallTask is null)
            {
                CheckGameVersion();
            }
            else if (_gameInstallTask.Operation is not GameInstallOperation.Predownload)
            {
                if (_gameInstallTask.State is RunnerState.Stop or RunnerState.Paused or RunnerState.Error or RunnerState.Queue)
                {
                    _gameInstallTask = await _gameInstallService.ContinueTaskAsync(_gameInstallTask);
                    StartProgressTimer();
                }
                else if (_gameInstallTask.State is RunnerState.Running)
                {
                    _gameInstallTask = await _gameInstallService.PauseTaskAsync(_gameInstallTask);
                    StartProgressTimer();
                }
                else
                {
                    // GameInstallState.Stop
                    CheckGameVersion();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Change game install task state {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    private void StartProgressTimer()
    {
        if (!UnloadCancellationToken.IsCancellationRequested)
        {
            _dispatchTimer.Start();
        }
    }


    private void UpdateGameInstallTask()
    {
        try
        {
            _gameInstallTask = _gameInstallService.GetGameInstallTask(CurrentGameId);
            if (_gameInstallTask is not null)
            {
                if (_gameInstallTask.Operation is GameInstallOperation.Predownload)
                {
                    IsPredownloadButtonEnabled = true;
                }
                StartProgressTimer();
            }
        }
        catch { }
    }


    private void OnGameInstallTaskStarted(object _, GameInstallTaskStartedMessage message)
    {
        if (GameInstallIdentity.Comparer.Equals(message.InstallTask.GameId, CurrentGameId))
        {
            _gameInstallTask = message.InstallTask;
            StartProgressTimer();
        }
    }


    private void UpdateGameInstallTaskProgress(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        if (_gameInstallTask is null)
        {
            _dispatchTimer.Stop();
            return;
        }
        try
        {
            if (_gameInstallTask.Operation is GameInstallOperation.Predownload)
            {
                Button_Predownload.UpdateGameInstallTaskState(_gameInstallTask);
            }
            else
            {
                GameState = GameState.Installing;
                Button_StartGame.UpdateGameInstallTaskState(_gameInstallTask);
            }
            if (_gameInstallTask.State is RunnerState.Error)
            {
                _dispatchTimer.Stop();
            }
            else if (_gameInstallTask.State is RunnerState.Stop or RunnerState.Finish)
            {
                _dispatchTimer.Stop();
                _gameInstallTask = null;
                CheckGameVersion();
            }
        }
        catch { }
    }


    #endregion



    #region Drop Background File


    private void RootGrid_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            Border_BackgroundDragIn.Opacity = 1;
        }
    }


    private async void RootGrid_Drop(object sender, DragEventArgs e)
    {
        Border_BackgroundDragIn.Opacity = 0;
        var defer = e.GetDeferral();
        try
        {
            if ((await e.DataView.GetStorageItemsAsync()).FirstOrDefault() is StorageFile file)
            {
                string? name = await BackgroundService.ChangeCustomBackgroundFileAsync(file);
                if (string.IsNullOrWhiteSpace(name))
                {
                    return;
                }
                AppConfig.SetCustomBg(CurrentGameId, name);
                await AppBackground.Current.UpdateBackgroundAsync();
            }
        }
        catch (COMException ex)
        {
            InAppToast.MainWindow?.Error(Lang.GameLauncherSettingDialog_CannotDecodeFile);
            _logger.LogError(ex, "Change custom background failed");
        }
        catch (Exception ex)
        {
            InAppToast.MainWindow?.Error(Lang.GameLauncherSettingDialog_AnUnknownErrorOccurredPleaseCheckTheLogs);
            _logger.LogError(ex, "Change custom background failed");
        }
        defer.Complete();
    }


    private void RootGrid_DragLeave(object sender, DragEventArgs e)
    {
        Border_BackgroundDragIn.Opacity = 0;
    }


    #endregion



    #region Game Setting


    [RelayCommand]
    private async Task OpenGameLauncherSettingDialogAsync()
    {
        await new GameLauncherSettingDialog { CurrentGameId = this.CurrentGameId, XamlRoot = this.XamlRoot }.ShowAsync();
    }


    #endregion



    #region Cloud Game


    private void CheckCloudGame()
    {
        try
        {
            Process? process = CloudGameService.GetCloudGameProcess(CurrentGameId);
            if (process is not null)
            {
                RunningGameService.AddRuninngGame(CurrentGameBiz, process);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Check cloud game {GameBiz}", CurrentGameBiz);
        }
    }


    #endregion


}
