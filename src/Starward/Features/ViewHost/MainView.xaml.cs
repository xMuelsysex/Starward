// 文件说明：MainView XAML 控件的代码后置，负责交互事件和绑定状态。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using NuGet.Versioning;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.Gacha;
using Starward.Features.GameLauncher;
using Starward.Features.GamepadControl;
using Starward.Features.GameRecord;
using Starward.Features.GameSetting;
using Starward.Features.RPC;
using Starward.Features.Screenshot;
using Starward.Features.SelfQuery;
using Starward.Features.Setting;
using Starward.Features.Skland;
using Starward.Features.Shade;
using Starward.Features.Update;
using Starward.Helpers;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;


namespace Starward.Features.ViewHost;

[INotifyPropertyChanged]
public sealed partial class MainView : UserControl
{


    private readonly ILogger<MainView> _logger = AppConfig.GetLogger<MainView>();

    internal static bool ShadeSetupRequested { get; set; }

    private void TryOpenWelcomeShadeSetup()
    {
        if (!IsLoaded || !ShadeSetupRequested || !ShadeSettings.Current.Supports(CurrentGameBiz)) return;
        ShadeSetupRequested = false;
        NavigateTo(typeof(ShadePage), CurrentGameBiz);
    }


    public GameId? CurrentGameId { get; private set => SetProperty(ref field, value); }


    public GameBiz CurrentGameBiz { get; private set => SetProperty(ref field, value); }


    private GameFeatureConfig CurrentGameFeatureConfig { get; set; }



    public MainView()
    {
        this.InitializeComponent();
        InitializeMainView();
    }



    private void InitializeMainView()
    {
        this.Loaded += MainView_Loaded;
        CurrentGameBiz = GameSelector.CurrentGameBiz;
        CurrentGameId = NormalizeNavigationGameId(GameSelector.CurrentGameId);
        CurrentGameFeatureConfig = GameFeatureConfig.FromGameBiz(CurrentGameBiz);
        UpdateNavigationView();
        WeakReferenceMessenger.Default.Register<MainViewNavigateMessage>(this, OnMainViewNavigateMessageReceived);
        WeakReferenceMessenger.Default.Register<BH3GlobalGameServerChangedMessage>(this, OnBH3GlobalGameServerChanged);
        WeakReferenceMessenger.Default.Register<MainWindowStateChangedMessage>(this, (_, _) => _ = CheckUpdateOrShowRecentUpdateContentAsync());
    }




    private async void MainView_Loaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        TryOpenWelcomeShadeSetup();
        CheckSystemProxy();
        HotkeyManager.InitializeHotkey(this.XamlRoot.GetWindowHandle());
        _ = CheckUpdateOrShowRecentUpdateContentAsync();
        _ = CheckShadeUpdatesAsync();
        AppConfig.GetService<RpcService>().TrySetEnviromentAsync();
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
                if (ShadeSettings.Current.Supports(CurrentGameBiz)) NavigateTo(typeof(ShadePage), CurrentGameBiz);
                else InAppToast.MainWindow?.Information("请选择支持的米家游戏，再打开着色器页安装更新。");
            };
            InAppToast.MainWindow?.Show(new InfoBar
            {
                Title = "着色器框架更新状态", Message = updates,
                Severity = InfoBarSeverity.Informational, ActionButton = action,
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Check shader framework updates");
            InAppToast.MainWindow?.Error(ex, "着色器更新检查失败");
        }
    }

    private void GameSelector_CurrentGameChanged(object? sender, (GameBiz GameBiz, GameId? GameId, bool DoubleTapped) e)
    {
        CurrentGameBiz = e.GameBiz;
        CurrentGameId = NormalizeNavigationGameId(e.GameId);
        CurrentGameFeatureConfig = GameFeatureConfig.FromGameBiz(CurrentGameBiz);
        UpdateNavigationView();
        TryOpenWelcomeShadeSetup();
    }



    private void OnBH3GlobalGameServerChanged(object _, BH3GlobalGameServerChangedMessage message)
    {
        if (CurrentGameId?.GameBiz == GameBiz.bh3_global)
        {
            var gameId = new GameId { GameBiz = GameBiz.bh3_global, Id = message.GameId };
            if (!GameId.IsSupportedHoYoPlayGameId(gameId))
            {
                return;
            }
            CurrentGameId = gameId;
            OnPropertyChanged(nameof(CurrentGameId));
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
        return GameId.NormalizeHoYoPlayGameId(gameId);
    }




    #region Navigation





    private void UpdateNavigationView()
    {
        NavigationViewItem_Launcher.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GameLauncherPage)).ToVisibility();
        NavigationViewItem_GameSetting.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GameSettingPage)).ToVisibility();
        NavigationViewItem_Screenshot.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(ScreenshotPage)).ToVisibility();
        NavigationViewItem_GachaLog.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GachaLogPage)).ToVisibility();
        NavigationViewItem_Skland.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(SklandPage)).ToVisibility();
        NavigationViewItem_Shade.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(ShadePage)).ToVisibility();
        NavigationViewItem_HoyolabToolbox.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GameRecordPage)).ToVisibility();
        NavigationViewItem_SelfQuery.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(SelfQueryPage)).ToVisibility();
        NavigationViewItem_GenshinBeyondGacha.Visibility = CurrentGameFeatureConfig.SupportedPages.Contains(nameof(GenshinBeyondGachaPage)).ToVisibility();

        // 抽卡记录名称
        string gachalogText = GachaLogService.GetGachaLogText(CurrentGameBiz);
        ToolTipService.SetToolTip(NavigationViewItem_GachaLog, gachalogText);
        TextBlock_GachaLog.Text = gachalogText;

        if (CurrentGameBiz.IsChinaServer())
        {
            ToolTipService.SetToolTip(NavigationViewItem_HoyolabToolbox, Lang.HyperionToolbox);
            TextBlock_HoyolabToolbox.Text = Lang.HyperionToolbox;
        }
        if (CurrentGameBiz.IsGlobalServer())
        {
            ToolTipService.SetToolTip(NavigationViewItem_HoyolabToolbox, Lang.HoYoLABToolbox);
            TextBlock_HoyolabToolbox.Text = Lang.HoYoLABToolbox;
        }

        if (!CurrentGameBiz.IsKnown())
        {
            NavigateTo(typeof(BlankPage));
        }
        else if (MainView_Frame.SourcePageType?.Name is not nameof(SettingPage))
        {
            NavigateTo(MainView_Frame.SourcePageType);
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
                        nameof(GameSettingPage) => typeof(GameSettingPage),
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
        if (page.Name is nameof(BlankPage) && !CurrentGameBiz.IsKnown())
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
        object? navigationParameter = page == typeof(BlankPage) ? GameSelector : param ?? (object?)CurrentGameId ?? CurrentGameBiz;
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
        NavigateTo(message.Page);
    }




    #endregion




    #region Update


    private DateTimeOffset _lastCheckUpdateTime;

    private DateTimeOffset _lastShowUpdateTime;

    private SemaphoreSlim _updateLock = new(1, 1);


    private async Task CheckUpdateOrShowRecentUpdateContentAsync()
    {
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


}



file static class BoolToVisibilityExtension
{

    public static Visibility ToVisibility(this bool value)
    {
        return value ? Visibility.Visible : Visibility.Collapsed;
    }

}
