using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Graphics.Display;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.Background;
using Starward.Features.GameInstall;
using Starward.Features.GameSelector;
using Starward.Features.GameSetting;
using Starward.GameInstall;
using Starward.GameInstall.HotUpdate;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.System;

namespace Starward.Features.GameLauncher;


public sealed partial class GameLauncherSettingDialog : ContentDialogBase
{

    private readonly ILogger<GameLauncherSettingDialog> _logger = AppConfig.GetLogger<GameLauncherSettingDialog>();

    private readonly HoYoPlayService _hoyoPlayService = AppConfig.GetService<HoYoPlayService>();

    private readonly GameLauncherService _gameLauncherService = AppConfig.GetService<GameLauncherService>();

    private readonly GameInstallService _gameInstallService = AppConfig.GetService<GameInstallService>();

    private readonly BackgroundService _backgroundService = AppConfig.GetService<BackgroundService>();

    private readonly GenshinDispatchClient _genshinDispatchClient = AppConfig.GetService<GenshinDispatchClient>();


    public GameLauncherSettingDialog()
    {
        this.InitializeComponent();
    }


    public GameId CurrentGameId { get; set; }

    public GameBiz CurrentGameBiz { get; set; }

    public int InitialTabIndex { get; set; }



    private void FlipView_Settings_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var grid = VisualTreeHelper.GetChild(FlipView_Settings, 0);
            if (grid != null)
            {
                var count = VisualTreeHelper.GetChildrenCount(grid);
                if (count > 0)
                {
                    for (int i = 0; i < count; i++)
                    {
                        var child = VisualTreeHelper.GetChild(grid, i);
                        if (child is Button button)
                        {
                            button.IsHitTestVisible = false;
                            button.Opacity = 0;
                        }
                        else if (child is ScrollViewer scrollViewer)
                        {
                            scrollViewer.PointerWheelChanged += (_, e) => e.Handled = true;
                        }
                    }
                }
            }
        }
        catch { }
    }


    private void NavigationView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        try
        {
            if (args.InvokedItemContainer?.Tag is string index && int.TryParse(index, out int target))
            {
                int steps = target - FlipView_Settings.SelectedIndex;
                if (steps > 0)
                {
                    for (int i = 0; i < steps; i++)
                    {
                        FlipView_Settings.SelectedIndex++;
                    }
                }
                else
                {
                    for (int i = 0; i < -steps; i++)
                    {
                        FlipView_Settings.SelectedIndex--;
                    }
                }
            }
        }
        catch { }
    }


    protected override async void OnLoaded()
    {
        CurrentGameBiz = CurrentGameId?.GameBiz ?? default;
        if (InitialTabIndex > 0 && InitialTabIndex < NavigationView_Settings.MenuItems.Count)
        {
            NavigationView_Settings.SelectedItem = NavigationView_Settings.MenuItems[InitialTabIndex];
            FlipView_Settings.SelectedIndex = InitialTabIndex;
        }
        CheckCanRepairGame();
        await InitializeBasicInfoAsync();
        InitializeStartArgument();
        InitializeCustomBg();
        await InitializeGraphicsSettingAsync();
        await InitializeResourceManageAsync();
        if (CurrentGameBiz.Game is GameBiz.hyg)
        {
            StackPanel_FreeClipCursor.Visibility = Visibility.Visible;
        }
    }


    protected override void OnUnloaded()
    {
        FlipView_Settings.Items.Clear();
        UnloadGraphicsSetting();
    }



    #region 基本信息


    public PinnedGameIcon CurrentGameBizIcon { get; set => SetProperty(ref field, value); }

    /// <summary>
    /// 安装路径
    /// </summary>
    public string? InstallPath
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(CanSelectInstallDirectory));
                SelectInstallDirectoryCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public IReadOnlyList<string> InstallDirectories
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasInstallDirectories));
            }
        }
    } = [];

    public string? SelectedInstallDirectory
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(CanSelectInstallDirectory));
                OnPropertyChanged(nameof(CanRemoveInstallDirectory));
                SelectInstallDirectoryCommand.NotifyCanExecuteChanged();
                RemoveInstallDirectoryCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool HasInstallDirectories => InstallDirectories.Count > 0;

    public bool CanSelectInstallDirectory => !string.IsNullOrWhiteSpace(SelectedInstallDirectory)
        && !string.Equals(SelectedInstallDirectory, InstallPath, StringComparison.OrdinalIgnoreCase);

    public bool CanRemoveInstallDirectory => !string.IsNullOrWhiteSpace(SelectedInstallDirectory);

    /// <summary>
    /// 文件夹大小
    /// </summary>
    public string? GameSize { get; set => SetProperty(ref field, value); }

    /// <summary>
    /// 是否可以卸载
    /// </summary>
    public bool UninstallEnabled { get; set => SetProperty(ref field, value); }

    public bool RepairEnabled { get; set => SetProperty(ref field, value); }

    /// <summary>
    /// 是否启用公告
    /// </summary>
    public bool EnableBannerAndPost
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.EnableBannerAndPost = value;
                WeakReferenceMessenger.Default.Send(new GameAnnouncementSettingChangedMessage());
            }
        }
    } = AppConfig.EnableBannerAndPost;

    /// <summary>
    /// 是否启用游戏公告红点
    /// </summary>
    public bool DisableGameNoticeRedHot
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.DisableGameNoticeRedHot = value;
                WeakReferenceMessenger.Default.Send(new GameAnnouncementSettingChangedMessage());
            }
        }
    } = AppConfig.DisableGameNoticeRedHot;


    private void ResetUninstallPrompt()
    {
        Grid_UninstallWarning.Visibility = Visibility.Collapsed;
        UninstallError = null;
    }


    private int _infoRevision;

    private async Task InitializeBasicInfoAsync(bool resetUninstallError = true)
    {
        int revision = ++_infoRevision;
        GameSize = null;
        UninstallEnabled = RepairEnabled = false;
        try
        {
            Grid_UninstallWarning.Visibility = Visibility.Collapsed;
            if (resetUninstallError)
            {
                UninstallError = null;
            }
            InstallPath = GameLauncherService.GetGameInstallPath(CurrentGameId, out bool storageRemoved);
            InstallDirectories = GameLauncherService.GetAllGameInstallPaths(CurrentGameId);
            SelectedInstallDirectory = InstallDirectories.FirstOrDefault(x => string.Equals(x, InstallPath, StringComparison.OrdinalIgnoreCase))
                ?? InstallDirectories.FirstOrDefault();
            SelectInstallDirectoryCommand.NotifyCanExecuteChanged();
            RemoveInstallDirectoryCommand.NotifyCanExecuteChanged();
            if (InstallPath is { } folder && !storageRemoved)
            {
                _ = RefreshGameSizeAsync(folder, revision, UnloadCancellationToken);
            }
            bool canUninstall = GameId.IsSupportedHoYoPlayGameId(CurrentGameId)
                || GameLauncherService.CanInstallGamePackage(CurrentGameBiz);
            bool hasPath = InstallPath is not null && !storageRemoved && canUninstall;
            bool blockingProcess = hasPath && await _gameLauncherService.HasBlockingGameProcessAsync(CurrentGameId, InstallPath, UnloadCancellationToken);
            if (revision != _infoRevision || UnloadCancellationToken.IsCancellationRequested) return;
            UninstallEnabled = hasPath && !blockingProcess;
            RepairEnabled = hasPath && !blockingProcess && GameId.IsSupportedHoYoPlayGameId(CurrentGameId);
            CheckCanRepairGame();
            if (CurrentGameBiz.IsHypergryph())
            {
                var hypergryphInfo = HypergryphGameCatalog.GetGameInfo(CurrentGameId);
                if (hypergryphInfo is not null)
                {
                    CurrentGameBizIcon = new PinnedGameIcon(LauncherConfigModel.Hypergryph, hypergryphInfo);
                }
                return;
            }
            var gameInfo = await _hoyoPlayService.GetGameInfoAsync(CurrentGameId, UnloadCancellationToken);
            if (revision != _infoRevision || UnloadCancellationToken.IsCancellationRequested) return;
            var launcher = LauncherConfigModel.FromId(_hoyoPlayService.GetLauncherConfig(CurrentGameId)?.Id);
            if (gameInfo is not null && launcher is not null)
            {
                var icon = new PinnedGameIcon(launcher, gameInfo);
                if (gameInfo.GameServerConfigs?.FirstOrDefault(x => x.GameId == CurrentGameId.Id) is GameServerConfig serverConfig)
                {
                    icon.GameName = serverConfig.I18nName;
                }
                CurrentGameBizIcon = icon;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "InitializeBasicInfoAsync ({biz})", CurrentGameBiz);
        }
    }


    private async Task RefreshGameSizeAsync(string folder, int revision, CancellationToken cancellation)
    {
        try
        {
            string size = await Task.Run(() => GameLauncherService.GetGameSize(folder, cancellation), cancellation);
            if (revision == _infoRevision && !cancellation.IsCancellationRequested) GameSize = size;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Read game size for {Folder}.", folder);
        }
    }


    /// <summary>
    /// 打开游戏安装文件夹
    /// </summary>
    /// <returns></returns>
    [RelayCommand]
    private async Task OpenInstalGameFolderAsync()
    {
        try
        {
            if (Directory.Exists(InstallPath))
            {
                await Launcher.LaunchUriAsync(new Uri(InstallPath));
            }
        }
        catch { }
    }


    /// <summary>
    /// 删除游戏安装路径
    /// </summary>
    /// <returns></returns>
    [RelayCommand]
    private async Task DeleteGameInstllPathAsync()
    {
        try
        {
            ResetUninstallPrompt();
            await _gameInstallService.ChangePathAsync(CurrentGameId, null,
                () => _gameLauncherService.ChangeGameInstallPath(CurrentGameId, null));
            WeakReferenceMessenger.Default.Send(new GameInstallPathChangedMessage());
            await InitializeBasicInfoAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Clear install directory for {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    [RelayCommand(CanExecute = nameof(CanSelectInstallDirectory))]
    private async Task SelectInstallDirectoryAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(SelectedInstallDirectory))
            {
                return;
            }
            ResetUninstallPrompt();
            string selected = SelectedInstallDirectory;
            GameLauncherService.ValidateRegisteredPath(CurrentGameId, selected);
            await _gameInstallService.ChangePathAsync(CurrentGameId, selected,
                () => _gameLauncherService.SelectGameInstallPath(CurrentGameId, selected));
            WeakReferenceMessenger.Default.Send(new GameInstallPathChangedMessage());
            await InitializeBasicInfoAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Select install directory failed {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    [RelayCommand(CanExecute = nameof(CanRemoveInstallDirectory))]
    private async Task RemoveInstallDirectoryAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(SelectedInstallDirectory))
            {
                return;
            }
            ResetUninstallPrompt();
            string selected = SelectedInstallDirectory;
            string? remainingPath = string.Equals(InstallPath, selected, StringComparison.OrdinalIgnoreCase) ? null : InstallPath;
            await _gameInstallService.ChangePathAsync(CurrentGameId, remainingPath,
                () => _gameLauncherService.RemoveGameInstallPath(CurrentGameId, selected));
            WeakReferenceMessenger.Default.Send(new GameInstallPathChangedMessage());
            await InitializeBasicInfoAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Remove install directory failed {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    /// <summary>
    /// 定位游戏路径
    /// </summary>
    /// <returns></returns>
    [RelayCommand]
    private async Task LocateGameAsync()
    {
        try
        {
            string? folder = await FileDialogHelper.PickFolderAsync(this.XamlRoot);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                if (DriveHelper.GetDriveType(folder) is DriveType.Network && !new Uri(folder).IsUnc)
                {
                    TextBlock_NetworkDriveWarning.Visibility = Visibility.Visible;
                }
                else
                {
                    TextBlock_NetworkDriveWarning.Visibility = Visibility.Collapsed;
                    ResetUninstallPrompt();
                    await _gameLauncherService.ValidateLocatedGameAsync(CurrentGameId, folder, UnloadCancellationToken);
                    await _gameInstallService.ChangePathAsync(CurrentGameId, folder,
                        () => _gameLauncherService.ChangeGameInstallPath(CurrentGameId, folder));
                    WeakReferenceMessenger.Default.Send(new GameInstallPathChangedMessage());
                    await InitializeBasicInfoAsync();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Locate game failed {GameBiz}", CurrentGameBiz);
            InAppToast.MainWindow?.Error(ex);
        }
    }


    /// <summary>
    /// 检查是否可以修复游戏
    /// </summary>
    private void CheckCanRepairGame()
    {
        Button_RepairGame.IsEnabled = _gameInstallService.GetGameInstallTask(CurrentGameId)
            is null or { State: RunnerState.Stop or RunnerState.Finish };
    }


    /// <summary>
    /// 修复游戏
    /// </summary>
    /// <returns></returns>
    [RelayCommand]
    private async Task RepairGameAsync()
    {
        try
        {
            if (!Directory.Exists(InstallPath))
            {
                return;
            }
            GameInstallProgress? task = await _gameInstallService.StartRepairAsync(CurrentGameId, InstallPath, UnloadCancellationToken);
            if (task is not null && task.State is not RunnerState.Stop and not RunnerState.Error)
            {
                WeakReferenceMessenger.Default.Send(new GameInstallTaskStartedMessage(task));
                Close();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Repair game internal {GameBiz}", CurrentGameBiz);
        }
    }


    public string? UninstallError { get; set => SetProperty(ref field, value); }


    private static bool TryValidateUninstallPath(string installPath, out string? errorMessage)
    {
        errorMessage = null;
        string fullInstallPath = Path.GetFullPath(installPath);
        string? root = Path.GetPathRoot(fullInstallPath);
        if (!string.IsNullOrWhiteSpace(root)
            && string.Equals(
                Path.TrimEndingDirectorySeparator(fullInstallPath),
                Path.TrimEndingDirectorySeparator(root),
                StringComparison.OrdinalIgnoreCase))
        {
            // 不能删除驱动器根目录
            errorMessage = Lang.GameLauncherSettingDialog_CannotDeleteTheDriveRootDirectory;
            return false;
        }
        if (!string.IsNullOrWhiteSpace(AppConfig.UserDataFolder)
            && Directory.Exists(AppConfig.UserDataFolder)
            && IsSameOrSubPath(fullInstallPath, AppConfig.UserDataFolder))
        {
            // Starward 数据文件夹位于游戏文件夹内，删除游戏时会一并删除。请在设置页面修改数据文件夹位置后重试。
            errorMessage = Lang.GameLauncherSettingDialog_UninstallGameUserDataFolderWarning;
            return false;
        }
        if (IsSameOrSubPath(fullInstallPath, AppContext.BaseDirectory))
        {
            // Starward 程序位于游戏文件夹内，删除游戏时会一并被删除。请将程序移出游戏文件夹后重试。
            errorMessage = Lang.GameLauncherSettingDialog_UninstallGameStarwardProgramFolderWarning;
            return false;
        }
        return true;
    }


    private static bool IsSameOrSubPath(string parentPath, string candidatePath)
    {
        string parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parentPath));
        string candidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidatePath));
        if (string.Equals(candidate, parent, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        string parentPrefix = Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar;
        return candidate.StartsWith(parentPrefix, StringComparison.OrdinalIgnoreCase);
    }


    [RelayCommand]
    private void ShowUninstallGameWarning()
    {
        try
        {
            UninstallError = null;
            string? installPath = InstallPath;
            if (!string.IsNullOrWhiteSpace(installPath) && Directory.Exists(installPath))
            {
                if (!TryValidateUninstallPath(installPath, out string? errorMessage))
                {
                    Grid_UninstallWarning.Visibility = Visibility.Collapsed;
                    UninstallError = errorMessage;
                    return;
                }
                Grid_UninstallWarning.Visibility = Visibility.Visible;
            }
            else
            {
                _ = InitializeBasicInfoAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Show uninstall game warning {GameBiz}", CurrentGameBiz);
        }
    }


    [RelayCommand]
    private async Task UninstallGameAsync()
    {
        try
        {
            UninstallError = null;
            string? installPath = InstallPath;
            if (string.IsNullOrWhiteSpace(installPath) || !Directory.Exists(installPath))
            {
                await InitializeBasicInfoAsync();
                return;
            }
            if (!TryValidateUninstallPath(installPath, out string? validationError))
            {
                Grid_UninstallWarning.Visibility = Visibility.Collapsed;
                UninstallError = validationError;
                return;
            }

            bool uninstalled = await _gameInstallService.StartUninstallAsync(CurrentGameId, installPath, CancellationToken.None);
            if (UnloadCancellationToken.IsCancellationRequested)
            {
                return;
            }
            if (uninstalled)
            {
                _logger.LogInformation("""
                    Uninstall game finished:
                    GameId: {gameId} {gameBiz}
                    InstallPath: {installPath}
                    """, CurrentGameId.Id, CurrentGameId.GameBiz, installPath);
                Grid_UninstallWarning.Visibility = Visibility.Collapsed;
                CheckCanRepairGame();
                await InitializeBasicInfoAsync();
            }
            else
            {
                UninstallError = Lang.GachaLogPage_OperationCanceled;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Uninstall game failed {GameBiz}", CurrentGameBiz);
            if (!UnloadCancellationToken.IsCancellationRequested)
            {
                UninstallError = ex.Message;
                await InitializeBasicInfoAsync(resetUninstallError: false);
            }
        }
    }


    #endregion



    #region 启动参数


    /// <summary>
    /// 命令行启动参数
    /// </summary>
    public string? StartGameArgument
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.SetStartArgument(CurrentGameId, value);
            }
        }
    }

    /// <summary>
    /// 启动游戏后的操作
    /// </summary>
    public int StartGameAction
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.StartGameAction = (StartGameAction)value;
            }
        }
    } = Math.Clamp((int)AppConfig.StartGameAction, 0, 2);

    /// <summary>
    /// 是否启用第三方工具
    /// </summary>
    public bool EnableThirdPartyTool
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.SetEnableThirdPartyTool(CurrentGameId, value);
            }
        }
    }

    private string? _thirdPartyToolPath;

    /// <summary>
    /// 第三方工具路径
    /// </summary>
    public string? ThirdPartyToolPath
    {
        get => _thirdPartyToolPath;
        set
        {
            if (SetProperty(ref _thirdPartyToolPath, value))
            {
                GameLauncherService.SetThirdPartyToolPath(CurrentGameId, value);
            }
        }
    }

    /// <summary>
    /// 使用 CMD 启动游戏
    /// </summary>
    public bool StartGameWithCMD
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.StartGameWithCMD = value;
            }
        }
    } = AppConfig.StartGameWithCMD;



    public Visibility ServerSwitchPayloadVisibility => HypergryphServerSwitchService.IsSupported(CurrentGameBiz) ? Visibility.Visible : Visibility.Collapsed;

    public string? ServerSwitchPayloadPath
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.SetHypergryphServerSwitchPayloadPath(CurrentGameBiz, value);
            }
        }
    }



    private void InitializeStartArgument()
    {
        StartGameArgument = AppConfig.GetStartArgument(CurrentGameId);
        EnableThirdPartyTool = AppConfig.GetEnableThirdPartyTool(CurrentGameId);
        // 初始化时不回写路径，暂时离线的可移动设备仍保留原相对路径。
        SetProperty(ref _thirdPartyToolPath, GameLauncherService.GetThirdPartyToolPath(CurrentGameId), nameof(ThirdPartyToolPath));
        ServerSwitchPayloadPath = AppConfig.GetHypergryphServerSwitchPayloadPath(CurrentGameBiz);
        OnPropertyChanged(nameof(ServerSwitchPayloadVisibility));
    }


    [RelayCommand]
    private async Task ChangeServerSwitchPayloadPathAsync()
    {
        try
        {
            string? folder = await FileDialogHelper.PickFolderAsync(this.XamlRoot);
            if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
            {
                ServerSwitchPayloadPath = folder;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Change Hypergryph server switch payload path ({GameBiz})", CurrentGameBiz);
        }
    }


    [RelayCommand]
    private async Task OpenServerSwitchPayloadFolderAsync()
    {
        try
        {
            if (Directory.Exists(ServerSwitchPayloadPath))
            {
                await Launcher.LaunchFolderPathAsync(ServerSwitchPayloadPath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Open Hypergryph server switch payload folder {folder}", ServerSwitchPayloadPath);
        }
    }


    [RelayCommand]
    private void DeleteServerSwitchPayloadPath()
    {
        ServerSwitchPayloadPath = null;
    }


    /// <summary>
    /// 修改第三方启动工具路径
    /// </summary>
    /// <returns></returns>
    [RelayCommand]
    private async Task ChangeThirdPartyPathAsync()
    {
        try
        {
            var file = await FileDialogHelper.PickSingleFileAsync(this.XamlRoot);
            if (File.Exists(file))
            {
                ThirdPartyToolPath = file;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Change third party tool path ({biz})", CurrentGameBiz);
        }
    }


    /// <summary>
    /// 打开第三方工具文件夹
    /// </summary>
    /// <returns></returns>
    [RelayCommand]
    private async Task OpenThirdPartyToolFolderAsync()
    {
        try
        {
            if (File.Exists(ThirdPartyToolPath))
            {
                var folder = Path.GetDirectoryName(ThirdPartyToolPath);
                var file = await StorageFile.GetFileFromPathAsync(ThirdPartyToolPath);
                var option = new FolderLauncherOptions();
                option.ItemsToSelect.Add(file);
                await Launcher.LaunchFolderPathAsync(folder, option);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Open third party tool folder {folder}", ThirdPartyToolPath);
        }
    }


    /// <summary>
    /// 删除第三方工具路径
    /// </summary>
    [RelayCommand]
    private void DeleteThirdPartyToolPath()
    {
        ThirdPartyToolPath = null;
        EnableThirdPartyTool = false;
    }


    #endregion



    #region 自定义背景


    /// <summary>
    /// 自定义背景，文件名，存储在 UserDataFolder/bg
    /// </summary>
    public string? CustomBg { get; set => SetProperty(ref field, value); }

    /// <summary>
    /// 修改背景错误信息
    /// </summary>
    public string? ChangeBgError { get; set => SetProperty(ref field, value); }


    private void InitializeCustomBg()
    {
        try
        {
            CustomBg = AppConfig.GetCustomBg(CurrentGameId);
        }
        catch { }
    }


    /// <summary>
    /// 修改自定义背景
    /// </summary>
    /// <returns></returns>
    [RelayCommand]
    private async Task ChangeCustomBgAsync()
    {
        try
        {
            ChangeBgError = null;
            string? name = await _backgroundService.ChangeCustomBackgroundFileAsync(this.XamlRoot);
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            CustomBg = name;
            AppConfig.SetCustomBg(CurrentGameId, name);
            await AppBackground.Current.UpdateBackgroundAsync();
        }
        catch (COMException ex)
        {
            ChangeBgError = Lang.GameLauncherSettingDialog_CannotDecodeFile;
            _logger.LogError(ex, "Change custom background failed");
        }
        catch (Exception ex)
        {
            ChangeBgError = Lang.GameLauncherSettingDialog_AnUnknownErrorOccurredPleaseCheckTheLogs;
            _logger.LogError(ex, "Change custom background failed");
        }
    }


    /// <summary>
    /// 打开自定义背景文件
    /// </summary>
    /// <returns></returns>
    [RelayCommand]
    private async Task OpenCustomBgAsync()
    {
        try
        {
            string path = Path.Join(AppConfig.UserDataFolder, "bg", CustomBg);
            if (File.Exists(path))
            {
                await Launcher.LaunchUriAsync(new Uri(path));
            }
        }
        catch { }
    }


    /// <summary>
    /// 删除自定义背景
    /// </summary>
    [RelayCommand]
    private void DeleteCustomBg()
    {
        CustomBg = null;
        AppConfig.SetCustomBg(CurrentGameId, null);
        _ = AppBackground.Current.UpdateBackgroundAsync();
    }


    /// <summary>
    /// 视频背景音量
    /// </summary>
    public int VideoBgVolume
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(VideoBgVolumeButtonIcon));
                AppBackground.Current.VideoBgVolume = value;
            }
        }
    } = AppConfig.VideoBgVolume;


    /// <summary>
    /// 音量图标
    /// </summary>
    public string VideoBgVolumeButtonIcon => VideoBgVolume switch
    {
        > 66 => "\uE995",
        > 33 => "\uE994",
        > 1 => "\uE993",
        _ => "\uE992",
    };


    private int notMuteVolume = 100;

    /// <summary>
    /// 静音
    /// </summary>
    [RelayCommand]
    private void Mute()
    {
        if (VideoBgVolume > 0)
        {
            notMuteVolume = VideoBgVolume;
            VideoBgVolume = 0;
        }
        else
        {
            VideoBgVolume = notMuteVolume;
        }
    }


    #endregion



    #region 图形设置


    private async Task InitializeGraphicsSettingAsync()
    {
        try
        {
            if (CurrentGameId.GameBiz.Game is GameBiz.hk4e)
            {
                StackPanel_GenshinHDR.Visibility = Visibility.Visible;
                NavigationViewItem_GraphicsSetting.Visibility = Visibility.Visible;
                _displayInformation = DisplayInformation.CreateForWindowId(this.XamlRoot.GetAppWindow().Id);
                _displayInformation.AdvancedColorInfoChanged += DisplayInformation_AdvancedColorInfoChanged;
                UpdateHdrState(_displayInformation);
            }
            if (CurrentGameId.GameBiz.Game is GameBiz.hkrpg)
            {
                StackPanel_StarRailFPS.Visibility = Visibility.Visible;
                NavigationViewItem_GraphicsSetting.Visibility = Visibility.Visible;
                ComboBox_StarRailFPS.SelectedIndex = GameSettingService.GetStarRailFPSIndex(CurrentGameId.GameBiz);
                ComboBox_StarRailFPS.SelectionChanged += ComboBox_StarRailFPS_SelectionChanged;
            }
            if (GameSettingService.IsHypergryphFpsSettingSupported(CurrentGameId.GameBiz))
            {
                StackPanel_HypergryphFPS.Visibility = Visibility.Visible;
                NavigationViewItem_GraphicsSetting.Visibility = Visibility.Visible;
                ComboBox_HypergryphFPS.SelectedIndex = GameSettingService.GetHypergryphFPSIndex(CurrentGameId.GameBiz);
                ComboBox_HypergryphFPS.SelectionChanged += ComboBox_HypergryphFPS_SelectionChanged;
            }
            if (GameId.IsSupportedHoYoPlayGameId(CurrentGameId))
            {
                var gameConfig = await _hoyoPlayService.GetGameConfigAsync(CurrentGameId, UnloadCancellationToken);
                if (gameConfig?.EnableDxSwitch is true)
                {
                    var dxConfig = await _hoyoPlayService.GetDXConfigAsync(CurrentGameId, GPUInfoHelper.GetGPUInfos(), UnloadCancellationToken);
                    if (dxConfig?.EnableDXSwitch is true && dxConfig.AutoMode)
                    {
                        StackPanel_DXRenderMode.Visibility = Visibility.Visible;
                        NavigationViewItem_GraphicsSetting.Visibility = Visibility.Visible;
                        ComboBox_DXRenderMode.SelectedIndex = AppConfig.GetEnableDX12(CurrentGameId) switch
                        {
                            null => 0,
                            false => 1,
                            true => 2,
                        };
                        ComboBox_DXRenderMode.SelectionChanged += ComboBox_DXRenderMode_SelectionChanged;
                    }
                }
            }
        }
        catch { }
    }


    private void UnloadGraphicsSetting()
    {
        try
        {
            if (_displayInformation is not null)
            {
                _displayInformation.AdvancedColorInfoChanged -= DisplayInformation_AdvancedColorInfoChanged;
                _displayInformation.Dispose();
                _displayInformation = null;
            }
            ComboBox_DXRenderMode.SelectionChanged -= ComboBox_DXRenderMode_SelectionChanged;
            ComboBox_StarRailFPS.SelectionChanged -= ComboBox_StarRailFPS_SelectionChanged;
            ComboBox_HypergryphFPS.SelectionChanged -= ComboBox_HypergryphFPS_SelectionChanged;
        }
        catch { }
    }



    private DisplayInformation? _displayInformation;

    public bool EnableGenshinHDR
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.EnableGenshinHDR = value;
            }
        }
    } = AppConfig.EnableGenshinHDR;

    public bool HDRNotSupported { get; set => SetProperty(ref field, value); }

    public bool HDRNotEnabled { get; set => SetProperty(ref field, value); }

    private void DisplayInformation_AdvancedColorInfoChanged(DisplayInformation sender, object args)
    {
        UpdateHdrState(sender);
    }

    private void UpdateHdrState(DisplayInformation displayInformation)
    {
        try
        {
            HDRNotEnabled = false;
            HDRNotSupported = false;
            var info = displayInformation.GetAdvancedColorInfo();
            if (!info.IsAdvancedColorKindAvailable(DisplayAdvancedColorKind.HighDynamicRange))
            {
                HDRNotSupported = true;
            }
            else if (info.CurrentAdvancedColorKind is not DisplayAdvancedColorKind.HighDynamicRange)
            {
                HDRNotEnabled = true;
            }
        }
        catch { }
    }



    private void ComboBox_StarRailFPS_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        try
        {
            GameSettingService.SetStarRailFPSIndex(CurrentGameId.GameBiz, ComboBox_StarRailFPS.SelectedIndex);
        }
        catch { }
    }


    private void ComboBox_HypergryphFPS_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        try
        {
            GameSettingService.SetHypergryphFPSIndex(CurrentGameId.GameBiz, ComboBox_HypergryphFPS.SelectedIndex);
        }
        catch { }
    }



    private void ComboBox_DXRenderMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        AppConfig.SetEnableDX12(CurrentGameId, ComboBox_DXRenderMode.SelectedIndex switch
        {
            1 => false,
            2 => true,
            _ => null,
        });
    }


    #endregion



    #region 资源管理



    public bool EnableCutsceneManage
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.SetEnableCutsceneManage(CurrentGameId, value);
            }
        }
    }

    public string? ResourceManageError { get; set => SetProperty(ref field, value); }

    public string CutsceneSizeText { get; set => SetProperty(ref field, value); }



    private async Task InitializeResourceManageAsync()
    {
        const double GB = 1 << 30;
        try
        {
            if (!GenshinHotUpdateService.IsSupported(CurrentGameId.GameBiz))
            {
                return;
            }
            if (InstallPath is null)
            {
                return;
            }
            var launcher = _hoyoPlayService.GetLauncherConfig(CurrentGameId);
            if (launcher is null || launcher.IsBeta)
            {
                return;
            }
            EnableCutsceneManage = AppConfig.GetEnableCutsceneManage(CurrentGameId);
            NavigationViewItem_ResourceManagement.Visibility = Visibility.Visible;

            var branch = await _hoyoPlayService.GetGameBranchAsync(CurrentGameId, UnloadCancellationToken);
            if (branch is not null)
            {
                var collection = await _genshinDispatchClient.GetCutsceneCollectionAsync(CultureInfo.CurrentUICulture.Name, UnloadCancellationToken);
                var dispatchInfo = collection.Dispatch.GetValueOrDefault($"{(CurrentGameId.GameBiz.IsChinaServer() ? "CN" : "OS")}RELWin{branch.Main.Tag}");
                if (dispatchInfo is not null)
                {
                    long size = dispatchInfo.Cutscene.Sum(x => x.Size);
                    long existSize = 0;
                    long count = 0;
                    foreach (CutsceneInfo item in dispatchInfo.Cutscene)
                    {
                        string path = Path.Join(InstallPath, item.Path);
                        if (File.Exists(path))
                        {
                            existSize += item.Size;
                            count++;
                        }
                    }
                    CutsceneSizeText = $"{(existSize) / GB:F2}/{size / GB:F2} GB";
                    StackPanel_CutsceneSize.Visibility = Visibility.Visible;
                    if (_gameInstallService.GetGameInstallTask(CurrentGameId) is null && await _gameLauncherService.GetGameProcessAsync(CurrentGameId, UnloadCancellationToken) is null)
                    {
                        Button_ManageResource.IsEnabled = true;
                        TextBlock_GameOrInstallRunning.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        Button_ManageResource.IsEnabled = false;
                        TextBlock_GameOrInstallRunning.Visibility = Visibility.Visible;
                    }
                    Button_ManageResource.Visibility = Visibility.Visible;
                }
                else
                {
                    ResourceManageError = Lang.GameLauncherSettingDialog_CutsceneResourceManifestIsUnavailable;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "InitializeResourceManageAsync");
            ResourceManageError = ex.Message;
        }
    }



    [RelayCommand]
    private void OpenCutsceneWindow()
    {
        new CutsceneResourceWindow() { CurrentGameId = CurrentGameId }.Show();
    }




    #endregion



    #region 星布谷地鼠标边界限制








    public bool PlanetClipCorsor
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.FreePlanetClipCursor = value;
                GameLauncherService.AutoFreePlanetClipCursor = value;
                if (value)
                {
                    GameLauncherService.FreePlanetClipCursor();
                }
            }
        }
    } = AppConfig.FreePlanetClipCursor;



    #endregion


}
