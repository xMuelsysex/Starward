using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using NuGet.Versioning;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.Gacha;
using Starward.Features.GameLauncher;
using Starward.Features.GamepadControl;
using Starward.Features.GameRecord;
using Starward.Features.GameSelector;
using Starward.Features.Passport;
using Starward.Features.Screenshot;
using Starward.Features.SelfQuery;
using Starward.Features.Setting;
using Starward.Features.Skland;
using Starward.Features.Shade;
using Starward.Features.Update;
using Starward.GameInstall;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;


namespace Starward.Features.ViewHost;

[INotifyPropertyChanged]
public sealed partial class MainView : UserControl
{

    public static MainView Current { get; private set; }


    private readonly ILogger<MainView> _logger = AppConfig.GetLogger<MainView>();

    private readonly PassportService _passportService = AppConfig.GetService<PassportService>();

    private readonly HoYoPlayService _hoYoPlayService = AppConfig.GetService<HoYoPlayService>();

    private readonly WindowsDeviceFpService _windowsDeviceFpService = AppConfig.GetService<WindowsDeviceFpService>();


    internal static bool ShadeSetupRequested { get; set; }

    private void TryOpenWelcomeShadeSetup()
    {
        if (!IsLoaded || !ShadeSetupRequested || !ShadeSettings.Current.Supports(CurrentGameBiz)) return;
        ShadeSetupRequested = false;
        MainView_NavigationView.SelectedItem = NavigationViewItem_Shade;
        NavigateTo(typeof(ShadePage), CurrentGameId);
    }


    public GameId? CurrentGameId
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                CurrentGameBiz = value?.GameBiz ?? default;
            }
        }
    }

    public LauncherConfigModel? CurrentLauncherConfig { get; private set => SetProperty(ref field, value); }

    public GameBiz CurrentGameBiz { get; private set => SetProperty(ref field, value); }


    private GameFeatureConfig CurrentGameFeatureConfig { get; set; }



    public MainView()
    {
        Current = this;
        this.InitializeComponent();
        InitializeMainView();
    }



    private void InitializeMainView()
    {
        this.Loaded += MainView_Loaded;
        WeakReferenceMessenger.Default.Register<LanguageChangedMessage>(this, (_, _) =>
        {
            Bindings.Update();
            UpdateSettingsText();
            UpdateNavigationText();
        });
        WeakReferenceMessenger.Default.Register<MainViewNavigateMessage>(this, OnMainViewNavigateMessageReceived);
        WeakReferenceMessenger.Default.Register<BH3GlobalGameServerChangedMessage>(this, OnBH3GlobalGameServerChanged);
        WeakReferenceMessenger.Default.Register<MainWindowStateChangedMessage>(this, (_, _) => _ = CheckUpdateOrShowRecentUpdateContentAsync());
        WeakReferenceMessenger.Default.Register<EnabledLauncherConfigChangedMessage>(this, OnEnabledLauncherConfigChanged);
        GameId? gameId = GameSwitcher.CurrentGameIcon?.GameId;
        if (gameId?.GameBiz == GameBiz.bh3_global)
        {
            string? id = AppConfig.LastGameIdOfBH3Global;
            if (!string.IsNullOrWhiteSpace(id))
            {
                gameId = new GameId(id, GameBiz.bh3_global);
            }
        }
        CurrentGameId = gameId;
        CurrentLauncherConfig = LauncherConfigModel.FromId(GameSwitcher.CurrentGameIcon?.LauncherId);
        UpdateNavigationView();
        InitializePassportUser();
        if (CurrentGameId is null)
        {
            ShowLauncherConfigView();
        }
    }




    private async void MainView_Loaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        UpdateSettingsText();
        if (AppConfig.IsDesktopTest) return;
        TryOpenWelcomeShadeSetup();
        CheckSystemProxy();
        HotkeyManager.InitializeHotkey(this.XamlRoot.GetWindowHandle());
        _ = CheckUpdateOrShowRecentUpdateContentAsync();
        _ = CheckShadeUpdatesAsync();
        LogUploadService.Start();
        if (AppConfig.EnableGamepadController)
        {
            await Task.Delay(1000);
            var queue = Content.DispatcherQueue;
            _ = Task.Run(() => GamepadController.Initialize(queue));
        }
    }


    private bool _shadeUpdateChecked;

    private async Task CheckShadeUpdatesAsync()
    {
        if (_shadeUpdateChecked) return;
        _shadeUpdateChecked = true;
        try
        {
            if (!AppConfig.GetService<ShadeNetworkService>().GetOptions().CheckUpdatesOnOpen) return;
            string? updates = await AppConfig.GetService<ShadeInstallService>().GetAvailableUpdatesAsync(CancellationToken.None);
            if (updates is null) return;
            var action = new Button { Content = "打开着色器" };
            action.Click += (_, _) =>
            {
                if (ShadeSettings.Current.Supports(CurrentGameBiz)) NavigateTo(typeof(ShadePage), CurrentGameId);
                else InAppToast.MainWindow?.Information("请选择支持的米家游戏，再打开着色器页安装更新。");
            };
            InAppToast.MainWindow?.Show(new InfoBar
            {
                Severity = InfoBarSeverity.Informational,
                Title = "检测到 HoYoShade 更新",
                Message = updates,
                ActionButton = action,
                IsOpen = true,
            }, 0);
        }
        catch (Exception ex) { _logger.LogWarning(ex, "Check HoYoShade updates"); }
    }


    private async void CheckSystemProxy()
    {
        try
        {
            await Task.Delay(1500);
            Uri? proxy = HttpClient.DefaultProxy.GetProxy(new Uri("https://starward.scighost.com"));
            if (proxy is not null)
            {
                InAppToast.MainWindow?.Information(Lang.MainView_CheckSystemProxy_SystemProxyIsEnabled, proxy.ToString(), 5000);
            }
        }
        catch { }
    }


    private void GameSwitcher_CurrentGameChanged(object? sender, PinnedGameIcon icon)
    {
        GameId gameId = icon.GameId;
        if (icon.GameId.GameBiz == GameBiz.bh3_global)
        {
            string? id = AppConfig.LastGameIdOfBH3Global;
            if (!string.IsNullOrWhiteSpace(id))
            {
                gameId = new GameId(id, GameBiz.bh3_global);
            }
        }
        CurrentGameId = gameId;
        var newConfig = LauncherConfigModel.FromId(icon.LauncherId);
        if (CurrentLauncherConfig != newConfig)
        {
            CurrentLauncherConfig = newConfig;
            InitializePassportUser();
        }
        UpdateNavigationView();
        TryOpenWelcomeShadeSetup();
        HideLauncherConfigView();
        UpdateDragableArea();
    }


    private void OnBH3GlobalGameServerChanged(object _, BH3GlobalGameServerChangedMessage message)
    {
        if (CurrentGameId?.GameBiz == GameBiz.bh3_global && CurrentGameId.Id != message.GameId)
        {
            CurrentGameId = new(message.GameId, GameBiz.bh3_global);
            NavigateTo(typeof(GameLauncherPage), CurrentGameId, new SuppressNavigationTransitionInfo());
        }
    }


    private static GameId? NormalizeNavigationGameId(GameId? gameId)
    {
        if (gameId is null)
        {
            return null;
        }
        if (gameId.GameBiz == GameBiz.bh3_global)
        {
            string? id = AppConfig.LastGameIdOfBH3Global;
            if (!string.IsNullOrWhiteSpace(id))
            {
                gameId = new GameId { GameBiz = GameBiz.bh3_global, Id = id };
            }
        }
        if (gameId.GameBiz.IsHypergryph())
        {
            return gameId;
        }
        return GameId.NormalizeHoYoPlayGameId(gameId);
    }



    #region UI


    [RelayCommand]
    private void ShowLauncherConfigView()
    {
        LauncherConfigView.Visibility = Visibility.Visible;
        LauncherConfigView.Opacity = 1;
        LauncherConfigView.IsHitTestVisible = true;
        LauncherConfigView.ShowGameInfosIfNoGames();
    }



    private void HideLauncherConfigView()
    {
        LauncherConfigView.GoBack();
        LauncherConfigView.GoBack();
    }


    /// <summary>
    /// 更新窗口拖拽区域
    /// </summary>
    private void GameSwitcher_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateDragableArea();
    }



    private void UpdateDragableArea()
    {
        try
        {
            double x = GameSwitcher.ActualWidth + 62;
            this.XamlRoot.SetWindowDragRectangles([new Rect(x, 0, 10000, 48)]);
        }
        catch { }
    }


    #endregion



    #region Navigation





    private void UpdateNavigationView()
    {
        CurrentGameFeatureConfig = GameFeatureConfig.FromGameId(CurrentGameId);

        NavigationViewItem_Launcher.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GameLauncherPage)).ToVisibility();
        NavigationViewItem_Screenshot.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(ScreenshotPage)).ToVisibility();
        NavigationViewItem_GachaLog.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GachaLogPage)).ToVisibility();
        NavigationViewItem_Skland.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(SklandPage)).ToVisibility();
        NavigationViewItem_Shade.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(ShadePage)).ToVisibility();
        NavigationViewItem_HoyolabToolbox.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GameRecordPage)).ToVisibility();
        NavigationViewItem_SelfQuery.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(SelfQueryPage)).ToVisibility();
        NavigationViewItem_GenshinBeyondGacha.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GenshinBeyondGachaPage)).ToVisibility();

        UpdateNavigationText();

        // 渠道刷新可能晚于用户打开设置，空游戏列表也要保留设置页。
        if (MainView_Frame.SourcePageType != typeof(SettingPage))
        {
            NavigateTo(CurrentGameId is null ? typeof(BlankPage) : MainView_Frame.SourcePageType);
        }
    }


    private void UpdateNavigationText()
    {
        // 抽卡记录名称
        string gachalogText = GachaLogService.GetGachaLogText(CurrentGameBiz);
        ToolTipService.SetToolTip(NavigationViewItem_GachaLog, gachalogText);
        TextBlock_GachaLog.Text = gachalogText;

        if (CurrentGameId?.GameBiz.IsChinaServer() ?? false)
        {
            ToolTipService.SetToolTip(NavigationViewItem_HoyolabToolbox, Lang.HyperionToolbox);
            TextBlock_HoyolabToolbox.Text = Lang.HyperionToolbox;
        }
        if (CurrentGameBiz.IsGlobalServer())
        {
            ToolTipService.SetToolTip(NavigationViewItem_HoyolabToolbox, Lang.HoYoLABToolbox);
            TextBlock_HoyolabToolbox.Text = Lang.HoYoLABToolbox;
        }
    }


    private void UpdateSettingsText()
    {
        if (MainView_NavigationView.SettingsItem is NavigationViewItem settings)
        {
            settings.Content = Lang.Common_Setting;
            ToolTipService.SetToolTip(settings, Lang.Common_Setting);
            AutomationProperties.SetName(settings, Lang.Common_Setting);
        }
    }


    private void NavigationView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        try
        {
            if (args.InvokedItemContainer?.IsSelected ?? false)
            {
                return;
            }
            if (args.IsSettingsInvoked)
            {
                NavigateTo(typeof(SettingPage));
            }
            else
            {
                if (args.InvokedItemContainer is NavigationViewItem item)
                {
                    var type = item.Tag switch
                    {
                        nameof(GameLauncherPage) => typeof(GameLauncherPage),
                        nameof(ScreenshotPage) => typeof(ScreenshotPage),
                        nameof(GachaLogPage) => typeof(GachaLogPage),
                        nameof(SklandPage) => typeof(SklandPage),
                        nameof(ShadePage) => typeof(ShadePage),
                        nameof(GameRecordPage) => typeof(GameRecordPage),
                        nameof(SelfQueryPage) => typeof(SelfQueryPage),
                        nameof(GenshinBeyondGachaPage) => typeof(GenshinBeyondGachaPage),
                        _ => null,
                    };
                    NavigateTo(type);
                }
            }
        }
        catch { }
    }



    private void NavigateTo(Type? page, object? param = null, NavigationTransitionInfo? infoOverride = null)
    {
        Type fallbackPage = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GameLauncherPage))
            ? typeof(GameLauncherPage)
            : typeof(BlankPage);
        page ??= fallbackPage;
        if (page.Name is nameof(BlankPage) && CurrentGameId is null)
        {

        }
        else if (page.Name is not nameof(SettingPage) && !CurrentGameFeatureConfig.SupportedPages.Contains(page.Name))
        {
            page = fallbackPage;
        }
        if (page.Name is nameof(GameLauncherPage))
        {
            MainView_NavigationView.SelectedItem = NavigationViewItem_Launcher;
        }
        else if (page.Name is nameof(BlankPage))
        {
            MainView_NavigationView.SelectedItem = null;
        }
        object? navigationParameter = param ?? (object?)CurrentGameId ?? CurrentGameBiz;
        MainView_Frame.Navigate(page, navigationParameter, infoOverride);
        if (page.Name is nameof(BlankPage) or nameof(GameLauncherPage))
        {
            Border_OverlayMask.Opacity = 0;
        }
        else
        {
            Border_OverlayMask.Opacity = 1;
        }
    }



    private void OnMainViewNavigateMessageReceived(object _, MainViewNavigateMessage message)
    {
        if (message.GameId is not null)
        {
            CurrentGameId = NormalizeNavigationGameId(message.GameId);
            UpdateNavigationView();
            string? launcherId = CurrentGameId?.GameBiz.IsHypergryph() is true
                ? LauncherConfigModel.HypergryphLauncherId
                : _hoYoPlayService.GetLauncherConfig(CurrentGameId)?.Id;
            if (launcherId is not null)
            {
                var newConfig = LauncherConfigModel.FromId(launcherId);
                if (CurrentLauncherConfig != newConfig)
                {
                    CurrentLauncherConfig = newConfig;
                    InitializePassportUser();
                }
            }
            else
            {
                CurrentLauncherConfig = null;
            }
        }
        NavigateTo(message.Page, message.GameId);
        HideLauncherConfigView();
    }



    private async void OnEnabledLauncherConfigChanged(object _, EnabledLauncherConfigChangedMessage message)
    {
        await Task.Delay(300);
        CurrentGameId = NormalizeNavigationGameId(GameSwitcher.CurrentGameIcon?.GameId);
        if (GameSwitcher.CurrentGameIcon is not null)
        {
            var newConfig = LauncherConfigModel.FromId(GameSwitcher.CurrentGameIcon.LauncherId);
            if (CurrentLauncherConfig != newConfig)
            {
                CurrentLauncherConfig = newConfig;
                InitializePassportUser();
            }
        }
        else
        {
            CurrentLauncherConfig = null;
        }
        UpdateNavigationView();
    }




    #endregion



    #region Update


    private DateTimeOffset _lastCheckUpdateTime;

    private DateTimeOffset _lastShowUpdateTime;

    private SemaphoreSlim _updateLock = new(1, 1);


    private async Task CheckUpdateOrShowRecentUpdateContentAsync()
    {
        if (AppConfig.IsDesktopTest) return;
#if DEBUG || DONOT_CHECK_UPDATE
        return;
#endif
#pragma warning disable CS0162 // 检测到无法访问的代码
        if (!await _updateLock.WaitAsync(0))
        {
            return;
        }
        await Task.Delay(1000);
#pragma warning restore CS0162 // 检测到无法访问的代码
        try
        {
            if (_lastCheckUpdateTime == default && NuGetVersion.TryParse(AppConfig.AppVersion, out var appVersion))
            {
                _ = NuGetVersion.TryParse(AppConfig.LastAppVersion, out var lastVersion);
                if (appVersion != lastVersion && AppConfig.ShowUpdateContentAfterUpdateRestart
                    && AppConfig.LastDismissedUpdateContentVersion != AppConfig.AppVersion)
                {
                    string reminderVersion = AppConfig.AppVersion;
                    InAppToast.MainWindow?.ShowWithButton(InfoBarSeverity.Informational,
                        Lang.UpdateContentWindow_RecentlyUpdatedContent, Lang.MainView_UpdateContentAvailable,
                        Lang.Common_View, () => new UpdateWindow().Activate(),
                        () => AppConfig.LastDismissedUpdateContentVersion = reminderVersion);
                    _lastCheckUpdateTime = DateTimeOffset.Now - TimeSpan.FromMinutes(55);
                    return;
                }
            }
            DateTimeOffset now = DateTimeOffset.Now;
            if (AppConfig.AutoCheckLauncherUpdateOnStartup && now - _lastCheckUpdateTime > TimeSpan.FromHours(1))
            {
                var release = await AppConfig.GetService<UpdateService>().CheckUpdateAsync(false);
                _lastCheckUpdateTime = now;
                if (release != null && now - _lastShowUpdateTime > TimeSpan.FromHours(6) && now.Date != _lastShowUpdateTime.Date)
                {
                    InAppToast.MainWindow?.ShowWithButton(InfoBarSeverity.Informational,
                        string.Format(Lang.MainView_NewVersionAvailable, release.Version), null,
                        Lang.Common_View, () => new UpdateWindow { NewVersion = release }.Activate());
                    _lastShowUpdateTime = now;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Check update");
        }
        finally
        {
            _updateLock.Release();
        }
    }


    #endregion



    #region Passport


    [ObservableProperty]
    public partial PassportUserInfoModel? CurrentPassportUser { get; set; }

    public ObservableCollection<PassportUserInfoModel>? PassportUsers { get; set => SetProperty(ref field, value); }

    public bool AuthLoginGameByPassportAccount
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.AuthLoginGameByPassportAccount = value;
            }
        }
    } = AppConfig.AuthLoginGameByPassportAccount;


    private void InitializePassportUser()
    {
        try
        {
            CurrentPassportUser = null;
            PassportUsers = null;
            UpdateHypFlyoutLayout();
            if (!AppConfig.IsDesktopTest && CurrentLauncherConfig?.CanLogin == true)
            {
                _ = _windowsDeviceFpService.InitializeDeviceFpAsync(CurrentLauncherConfig.Region);
                PassportUsers = new(PassportService.GetPassportUserInfos(CurrentLauncherConfig.Region));
                if (PassportUsers.Count > 0)
                {
                    CurrentPassportUser = PassportUsers.FirstOrDefault(x => x.Aid == AppConfig.GetLastPassportUserAid(CurrentLauncherConfig.Region));
                    CurrentPassportUser ??= PassportUsers.FirstOrDefault();
                    UpdateHypFlyoutLayout();
                    _ = VerifyPassportSessionAsync(PassportUsers);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Initialize passport user");
        }
    }


    private async Task VerifyPassportSessionAsync(IEnumerable<PassportUserInfoModel> list)
    {
        try
        {
            await Task.WhenAll(list.Select(x => _passportService.VerifySessionAsync(x)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Verfiy passport session");
        }
    }


    partial void OnCurrentPassportUserChanged(PassportUserInfoModel? value)
    {
        _hoYoPlayService.PassportUserInfo = value;
        if (value is not null)
        {
            AppConfig.SetLastPassportUserAid(value.Region, value.Aid);
        }
    }


    [RelayCommand]
    public async Task<PassportUserInfoModel?> HypLoginAsync()
    {
        try
        {
            if (CurrentLauncherConfig?.CanLogin ?? false)
            {
                var model = await new HypLoginWindow
                {
                    ParentWindowHandle = MainWindow.Current.WindowHandle,
                    ServerRegion = CurrentLauncherConfig.Region
                }.LoginAsync();
                if (model is not null)
                {
                    PassportUsers ??= new();
                    if (PassportUsers.FirstOrDefault(x => x.Aid == model.Aid) is PassportUserInfoModel oldModel)
                    {
                        int index = PassportUsers.IndexOf(oldModel);
                        PassportUsers.Remove(oldModel);
                        PassportUsers.Insert(index, model);
                    }
                    else
                    {
                        PassportUsers.Add(model);
                    }
                    CurrentPassportUser = model;
                    UpdateHypFlyoutLayout();
                    PassportService.SavePassportUserInfo(model);
                    MainWindow.Current.Show();
                    await AppConfig.GetService<GameRecordRoleService>().UpdateGameRolesByPassportAsync(model);
                    return model;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hyp login");
            InAppToast.MainWindow?.Error(ex, Lang.MainView_LoginFailed);
        }
        return null;
    }


    private void Button_HypLogout_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement { DataContext: PassportUserInfoModel model })
            {
                PassportService.DeletePassportUserInfo(model);
                _ = _passportService.LogoutAsync(model);
                if (AppConfig.GetLastPassportUserAid(model.Region) == model.Aid)
                {
                    AppConfig.SetLastPassportUserAid(model.Region, 0);
                }
                if (CurrentPassportUser == model)
                {
                    PassportUsers?.Remove(model);
                    CurrentPassportUser = PassportUsers?.FirstOrDefault();
                }
                else
                {
                    PassportUsers?.Remove(model);
                }
                UpdateHypFlyoutLayout();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hyp logout");
        }
    }


    [RelayCommand]
    private void HypLogout()
    {
        try
        {
            var model = CurrentPassportUser;
            if (model is null)
            {
                return;
            }
            PassportService.DeletePassportUserInfo(model);
            _ = _passportService.LogoutAsync(model);
            if (AppConfig.GetLastPassportUserAid(model.Region) == model.Aid)
            {
                AppConfig.SetLastPassportUserAid(model.Region, 0);
            }
            PassportUsers?.Remove(model);
            CurrentPassportUser = PassportUsers?.FirstOrDefault();
            UpdateHypFlyoutLayout();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hyp logout");
        }
    }


    private void UpdateHypFlyoutLayout()
    {
        if (PassportUsers?.Count > 1)
        {
            ColumnDefinition_HypLoginColumn0.MaxWidth = 200;
            ListView_HypAccunt.Visibility = Visibility.Visible;
            Button_HypLogout.Visibility = Visibility.Collapsed;
        }
        else if (PassportUsers?.Count > 0)
        {
            ColumnDefinition_HypLoginColumn0.MaxWidth = double.PositiveInfinity;
            ListView_HypAccunt.Visibility = Visibility.Collapsed;
            Button_HypLogout.Visibility = Visibility.Visible;
        }
        else
        {
            ColumnDefinition_HypLoginColumn0.MaxWidth = double.PositiveInfinity;
            ListView_HypAccunt.Visibility = Visibility.Collapsed;
            Button_HypLogout.Visibility = Visibility.Collapsed;
        }
    }


    #endregion


}



file static class BoolToVisibilityExtension
{

    public static Visibility ToVisibility(this bool value)
    {
        return value ? Visibility.Visible : Visibility.Collapsed;
    }

}
