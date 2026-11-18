// 文件说明：GameSelector XAML 控件的代码后置，负责交互事件和绑定状态。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.Win32;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameInstall;
using Starward.Features.GameLauncher;
using Starward.Features.HoYoPlay;
using Starward.Features.Setting;
using Starward.Features.ViewHost;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vanara.PInvoke;
using Windows.Foundation;


namespace Starward.Features.GameSelector;

[INotifyPropertyChanged]
public sealed partial class GameSelector : UserControl
{


    public event EventHandler<(GameBiz GameBiz, GameId? GameId, bool DoubleTapped)>? CurrentGameChanged;


    private readonly ILogger<GameSelector> _logger = AppConfig.GetLogger<GameSelector>();

    private readonly HoYoPlayService _hoyoplayService = AppConfig.GetService<HoYoPlayService>();


    private readonly GameLauncherService _gameLauncherService = AppConfig.GetService<GameLauncherService>();



    public GameSelector()
    {
        this.InitializeComponent();
        InitializeGameSelector();
        this.Loaded += GameSelector_Loaded;
        WeakReferenceMessenger.Default.Register<LanguageChangedMessage>(this, OnLanguageChanged);
        WeakReferenceMessenger.Default.Register<GameInstallPathChangedMessage>(this, (_, _) => InitializeInstalledGamesCommand.Execute(null));
        WeakReferenceMessenger.Default.Register<GameInstallCompletedMessage>(this, (_, _) => DispatcherQueue.TryEnqueue(() => InitializeInstalledGamesCommand.Execute(null)));
        WeakReferenceMessenger.Default.Register<RemovableStorageDeviceChangedMessage>(this, (_, _) => InitializeInstalledGamesCommand.Execute(null));
        WeakReferenceMessenger.Default.Register<MainWindowStateChangedMessage>(this, OnMainWindowStateChanged);
        WeakReferenceMessenger.Default.Register<MainWindowDragRectAdaptToGameIconMessage>(this, OnMainWindowStateChanged);
    }



    public GameBiz CurrentGameBiz { get; set; }


    public GameId? CurrentGameId { get; set; }


    public ObservableCollection<GameBizIcon> GameBizIcons { get; set => SetProperty(ref field, value); } = new();


    public GameBizIcon? CurrentGameBizIcon { get; set => SetProperty(ref field, value); }


    public bool IsPinned { get; set => SetProperty(ref field, value); }


    public double GameIconsAreaMaxWidth { get; set => SetProperty(ref field, value); } = 10000;


    private bool ignoreDpiChanged = false;

    private double lastScale = 1;



    public void InitializeGameSelector()
    {
        List<GameInfo> gameInfos = GetCachedGameInfos();
        InitializeGameIconsArea(gameInfos);
        InitializeGameServerArea(gameInfos);
        InitializeInstalledGamesCommand.Execute(null);
    }



    private async void GameSelector_Loaded(object sender, RoutedEventArgs e)
    {
        this.XamlRoot.Changed -= XamlRoot_Changed;
        this.XamlRoot.Changed += XamlRoot_Changed;
        await Task.Delay(1000);
        await UpdateGameInfoAsync();
    }



    private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (ignoreDpiChanged)
        {
            return;
        }
        if (lastScale != sender.RasterizationScale)
        {
            lastScale = sender.RasterizationScale;
            UpdateDragRectangles();
        }
    }





    private async void OnLanguageChanged(object? _, LanguageChangedMessage __)
    {
        this.Bindings.Update();
        await UpdateGameInfoAsync();
    }




    private async void OnMainWindowStateChanged(object? _, MainWindowStateChangedMessage message)
    {
        try
        {
            if (message.Activate && (message.ElapsedOver(TimeSpan.FromMinutes(10)) || message.IsCrossingHour))
            {
                await UpdateGameInfoAsync();
            }
        }
        catch { }
    }



    private void OnMainWindowStateChanged(object? _, MainWindowDragRectAdaptToGameIconMessage message)
    {
        if (!message.IgnoreDpiChanged)
        {
            UpdateDragRectangles();
        }
        ignoreDpiChanged = message.IgnoreDpiChanged;
    }




    private List<GameInfo> GetCachedGameInfos()
    {
        try
        {
            string? json = AppConfig.CachedGameInfo;
            if (!string.IsNullOrWhiteSpace(json))
            {
                return JsonSerializer.Deserialize<List<GameInfo>>(json) ?? [];
            }
        }
        catch { }
        return [];
    }


    private static bool IsSelectableGameBiz(GameBiz gameBiz)
    {
        return gameBiz.Value is not GameBiz.arknights_global and not GameBiz.endfield_global;
    }




    #region Game Icon


    /// <summary>
    /// 初始化游戏图标区域
    /// </summary>
    private void InitializeGameIconsArea(List<GameInfo> gameInfos)
    {
        try
        {
            GameBizIcons.CollectionChanged -= GameBizIcons_CollectionChanged;
            GameBizIcons.Clear();

            // 从配置文件读取已选的 GameBiz
            string? bizs = AppConfig.SelectedGameBizs;
            foreach (string str in bizs?.Split(',')?.Distinct() ?? [])
            {
                if (GameBiz.TryParse(str, out GameBiz biz) && IsSelectableGameBiz(biz))
                {
                    // 已知的 GameBiz
                    GameBizIcons.Add(new GameBizIcon(biz, FindPresentation(gameInfos, biz)));
                }
                else if (IsSelectableGameBiz(biz) && gameInfos.FirstOrDefault(x => x.GameBiz == biz) is GameInfo info)
                {
                    // 由 HoYoPlay API 获取，但未适配的 GameBiz
                    GameBizIcons.Add(new GameBizIcon(info));
                }
            }

            // 选取当前游戏
            GameBiz lastSelectedGameBiz = AppConfig.CurrentGameBiz;
            if (GameBizIcons.FirstOrDefault(x => x.GameBiz == lastSelectedGameBiz) is GameBizIcon icon)
            {
                CurrentGameBizIcon = icon;
                CurrentGameBizIcon.IsSelected = true;
                CurrentGameBiz = lastSelectedGameBiz;
            }
            else if (lastSelectedGameBiz.IsKnown() && IsSelectableGameBiz(lastSelectedGameBiz))
            {
                CurrentGameBizIcon = new GameBizIcon(lastSelectedGameBiz, FindPresentation(gameInfos, lastSelectedGameBiz));
                CurrentGameBizIcon.IsSelected = true;
                CurrentGameBiz = lastSelectedGameBiz;
            }
            else if (IsSelectableGameBiz(lastSelectedGameBiz) && gameInfos.FirstOrDefault(x => x.GameBiz == lastSelectedGameBiz) is GameInfo info)
            {
                CurrentGameBizIcon = new GameBizIcon(info);
                CurrentGameBizIcon.IsSelected = true;
                CurrentGameBiz = lastSelectedGameBiz;
            }

            CurrentGameId = CurrentGameBizIcon?.GameId;
            if (CurrentGameBizIcon is not null)
            {
                CurrentGameChanged?.Invoke(this, (CurrentGameBizIcon.GameBiz, CurrentGameId, false));
            }

            if (AppConfig.IsGameBizSelectorPinned)
            {
                Pin();
            }

            GameBizIcons.CollectionChanged += GameBizIcons_CollectionChanged;
        }
        catch { }

    }



    /// <summary>
    /// 游戏图标区域是否可见
    /// </summary>
    public bool GameIconsAreaVisible
    {
        get => Grid_GameIconsArea.Translation == Vector3.Zero;
        set
        {
            if (value)
            {
                Grid_GameIconsArea.Translation = Vector3.Zero;
            }
            else
            {
                Grid_GameIconsArea.Translation = new Vector3(0, -100, 0);
            }
            UpdateDragRectangles();
        }
    }


    /// <summary>
    /// 更新窗口拖拽区域
    /// </summary>
    public void UpdateDragRectangles()
    {
        try
        {
            double x = Border_CurrentGameIcon.ActualWidth;
            if (GameIconsAreaVisible)
            {
                x = Border_CurrentGameIcon.ActualWidth + Grid_GameIconsArea.ActualWidth;
            }
            this.XamlRoot.SetWindowDragRectangles([new Rect(x, 0, 10000, 48)]);
        }
        catch { }
    }



    /// <summary>
    /// 鼠标移入到当前游戏图标
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Border_CurrentGameIcon_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        // 显示所有游戏图标
        GameIconsAreaVisible = true;
    }



    /// <summary>
    /// 鼠标移出当前游戏图标
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Border_CurrentGameIcon_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (FullBackgroundVisible || IsPinned)
        {
            // 当前游戏图标被固定或者全屏显示时，不隐藏所有游戏图标
            return;
        }
        if (sender is UIElement ele)
        {
            var postion = e.GetCurrentPoint(sender as UIElement).Position;
            if (postion.X > ele.ActualSize.X - 1 && postion.Y > 0 && postion.Y < ele.ActualSize.Y)
            {
                // 从右侧移出，此时进入到所有游戏图标区域，不隐藏
                return;
            }
        }
        // 其他方向移出，隐藏所有游戏图标
        GameIconsAreaVisible = false;
    }



    /// <summary>
    /// 鼠标移出所有游戏图标区域
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameIconsArea_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (FullBackgroundVisible || IsPinned)
        {
            return;
        }
        GameIconsAreaVisible = false;
    }



    /// <summary>
    /// 点击没有被选择的游戏图标
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameIcon_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is GameBizIcon icon)
        {
            if (CurrentGameBizIcon is not null)
            {
                CurrentGameBizIcon.IsSelected = false;
            }

            CurrentGameBizIcon = icon;
            CurrentGameBiz = icon.GameBiz;
            CurrentGameId = icon.GameId;
            icon.IsSelected = true;

            CurrentGameChanged?.Invoke(this, (icon.GameBiz, icon.GameId, false));
            AppConfig.CurrentGameBiz = icon.GameBiz;
        }
    }



    /// <summary>
    /// 双击没有被选择的游戏图标
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameIcon_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is GameBizIcon icon)
        {
            if (CurrentGameBizIcon is not null)
            {
                CurrentGameBizIcon.IsSelected = false;
            }

            CurrentGameBizIcon = icon;
            CurrentGameBiz = icon.GameBiz;
            CurrentGameId = icon.GameId;
            icon.IsSelected = true;
            HideFullBackground();

            CurrentGameChanged?.Invoke(this, (icon.GameBiz, icon.GameId, true));
            AppConfig.CurrentGameBiz = icon.GameBiz;
        }
    }


    /// <summary>
    /// 鼠标移入到游戏图标
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameIcon_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is GameBizIcon icon)
        {
            if (!icon.IsSelected)
            {
                icon.MaskOpacity = 0;
            }
        }
    }



    /// <summary>
    /// 鼠标移出游戏图标
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameIcon_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is GameBizIcon icon)
        {
            if (!icon.IsSelected)
            {
                icon.MaskOpacity = 1;
            }
        }
    }



    /// <summary>
    /// 游戏图标区域大小变化
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameIconsArea_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateGameIconsAreaMaxWidth();
        UpdateDragRectangles();
    }


    private void UpdateGameIconsAreaMaxWidth()
    {
        try
        {
            double width = Math.Max(120, ActualWidth - Border_CurrentGameIcon.ActualWidth - Border_Pin.Width - 24);
            GameIconsAreaMaxWidth = width;
        }
        catch { }
    }



    /// <summary>
    /// 固定游戏待选区
    /// </summary>
    [RelayCommand]
    private void Pin()
    {
        IsPinned = !IsPinned;
        if (IsPinned)
        {
            GameIconsAreaVisible = true;
        }
        else
        {
            // 避免在固定时更换当前游戏，取消固定后，左上角的图标不改变的问题
            var temp = CurrentGameBizIcon;
            CurrentGameBizIcon = null;
            CurrentGameBizIcon = temp;
            if (!FullBackgroundVisible)
            {
                GameIconsAreaVisible = false;
            }
        }
        AppConfig.IsGameBizSelectorPinned = IsPinned;
    }



    /// <summary>
    /// 待选游戏变更时，保存配置
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void GameBizIcons_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        try
        {
            var sb = new StringBuilder();
            foreach (var icon in GameBizIcons)
            {
                sb.Append(icon.GameBiz);
                sb.Append(',');
            }
            AppConfig.SelectedGameBizs = sb.ToString().TrimEnd(',');
        }
        catch { }
    }



    #endregion





    #region Full Background 黑色半透明背景


    public bool FullBackgroundVisible => Border_FullBackground.Opacity > 0;


    [RelayCommand]
    private void ShowFullBackground()
    {
        Border_FullBackground.Opacity = 1;
        Border_FullBackground.IsHitTestVisible = true;
        Border_FullBackground.Visibility = Visibility.Visible;
        Border_Pin.Opacity = 1;
        Border_Pin.IsHitTestVisible = true;
        Border_Pin.Visibility = Visibility.Visible;
        GameIconsAreaVisible = true;
    }


    private void HideFullBackground()
    {
        Border_FullBackground.Opacity = 0;
        Border_FullBackground.IsHitTestVisible = false;
        Border_FullBackground.Visibility = Visibility.Collapsed;
        Border_Pin.Opacity = 0;
        Border_Pin.IsHitTestVisible = false;
        Border_Pin.Visibility = Visibility.Collapsed;
        if (!IsPinned)
        {
            GameIconsAreaVisible = false;
        }
    }


    private void Border_FullBackground_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        _isGameBizDisplayPressed = false;
        var position = e.GetPosition(sender as UIElement);
        if (position.X <= Border_CurrentGameIcon.ActualWidth && position.Y <= Border_CurrentGameIcon.ActualHeight)
        {
            Border_FullBackground.Opacity = 0;
            Border_FullBackground.IsHitTestVisible = false;
            Border_FullBackground.Visibility = Visibility.Collapsed;
            Border_Pin.Opacity = 0;
            Border_Pin.IsHitTestVisible = false;
            Border_Pin.Visibility = Visibility.Collapsed;
        }
        else
        {
            HideFullBackground();
        }
    }


    #endregion





    #region Game Server



    public List<GameBizDisplay> GameBizDisplays { get; set => SetProperty(ref field, value); }


    public bool ShowBetaServers
    {
        get => AppConfig.ShowBetaServers;
        set
        {
            if (value == AppConfig.ShowBetaServers)
            {
                return;
            }
            AppConfig.ShowBetaServers = value;
            OnPropertyChanged();
            InitializeGameServerArea(GetCachedGameInfos());
            InitializeInstalledGamesCommand.Execute(null);
        }
    }


    private static string GetGameFamily(GameBiz gameBiz) => GameSelectorCatalog.Current.FindGame(gameBiz)?.Game ?? gameBiz.Game;


    private static GameInfo? FindPresentation(List<GameInfo> gameInfos, GameBiz gameBiz)
    {
        string family = GetGameFamily(gameBiz);
        string server = LanguageUtil.FilterLanguage(CultureInfo.CurrentUICulture.Name) is "zh-cn" ? "cn" : "global";
        return gameInfos.FirstOrDefault(x => x.GameBiz == gameBiz)
            ?? gameInfos.FirstOrDefault(x => GetGameFamily(x.GameBiz) == family && x.GameBiz.Server == server)
            ?? gameInfos.FirstOrDefault(x => GetGameFamily(x.GameBiz) == family);
    }


    /// <summary>
    /// 初始化游戏服务器选择区域
    /// </summary>
    private void InitializeGameServerArea(List<GameInfo> gameInfos)
    {
        var catalog = GameSelectorCatalog.Current;
        var games = catalog.Games.Select(x => x.Game)
            .Concat(gameInfos.Where(x => IsSelectableGameBiz(x.GameBiz)).Select(x => GetGameFamily(x.GameBiz)))
            .Distinct();
        var list = new List<GameBizDisplay>();
        var previousServers = GameBizDisplays?.SelectMany(x => x.Servers).ToLookup(x => x.GameBiz);
        string preferredServer = LanguageUtil.FilterLanguage(CultureInfo.CurrentUICulture.Name) is "zh-cn" ? "cn" : "global";

        foreach (string game in games)
        {
            var entry = catalog.FindGame(game);
            GameBiz preferredBiz = game + "_" + preferredServer;
            GameInfo? presentation = FindPresentation(gameInfos, preferredBiz);
            var serverBizs = new[] { "cn", "global", "bilibili" }.Select(x => (GameBiz)(game + "_" + x))
                .Concat(gameInfos.Where(x => GetGameFamily(x.GameBiz) == game)
                    .Select(x => (GameBiz)(game + "_" + x.GameBiz.Server)))
                .Concat(entry?.LocalServers.Select(x => (GameBiz)(game + "_" + x.Server)) ?? [])
                .Distinct()
                .Where(x => IsSelectableGameBiz(x)
                    && (x.IsKnown() || gameInfos.Any(info => info.GameBiz == x))
                    && (ShowBetaServers || !x.IsBetaServer()))
                .ToList();
            if (serverBizs.Count == 0)
            {
                continue;
            }
            var item = new GameBizDisplay
            {
                GameBiz = serverBizs.Contains(preferredBiz) ? preferredBiz : serverBizs[0],
                GameInfo = presentation,
            };
            foreach (GameBiz biz in serverBizs)
            {
                GameInfo? serverPresentation = FindPresentation(gameInfos, biz);
                var server = previousServers?[biz].FirstOrDefault();
                if (server is null)
                {
                    server = new GameBizIcon(biz, serverPresentation);
                }
                else
                {
                    server.UpdateInfo(serverPresentation);
                }
                server.IsPinned = GameBizIcons.Any(x => x.GameBiz == biz);
                item.Servers.Add(server);
            }
            list.Add(item);
        }
        GameBizDisplays = list;
    }



    /// <summary>
    /// 更新所有游戏服务器信息，更新游戏图标
    /// </summary>
    /// <returns></returns>
    private async Task UpdateGameInfoAsync()
    {
        try
        {
            List<GameInfo> gameInfos = await _hoyoplayService.UpdateGameInfoListAsync();
            InitializeGameServerArea(gameInfos);
            foreach (GameBizIcon icon in GameBizIcons.Append(CurrentGameBizIcon).OfType<GameBizIcon>().Distinct())
            {
                icon.UpdateInfo(FindPresentation(gameInfos, icon.GameBiz));
            }
            await RefreshInstalledGamesAsync(refreshSizes: false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Refresh game presentation metadata");
        }
    }




    /// <summary>
    /// 游戏服务器选择区域是否可见
    /// </summary>
    private bool _isGameBizDisplayPressed = false;


    /// <summary>
    /// 鼠标点击游戏服务器选择区域，显示游戏服务器选择菜单
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameBizDisplay_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        if (sender is FrameworkElement ele)
        {
            e.Handled = true;
            _isGameBizDisplayPressed = !_isGameBizDisplayPressed;
            FlyoutBase.GetAttachedFlyout(ele)?.ShowAt(ele, new FlyoutShowOptions
            {
                Placement = FlyoutPlacementMode.Bottom,
                ShowMode = FlyoutShowMode.Transient,
            });
        }
    }


    /// <summary>
    /// 鼠标移入到游戏服务器选择区域
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameBizDisplay_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement ele && _isGameBizDisplayPressed)
        {
            FlyoutBase.GetAttachedFlyout(ele)?.ShowAt(ele, new FlyoutShowOptions
            {
                Placement = FlyoutPlacementMode.Bottom,
                ShowMode = FlyoutShowMode.Transient,
            });
        }
    }


    /// <summary>
    /// 点击服务器图标
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Button_GameServer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement fe && fe.DataContext is GameBizIcon server)
            {
                if (CurrentGameBizIcon is not null)
                {
                    CurrentGameBizIcon.IsSelected = false;
                }

                if (GameBizIcons.FirstOrDefault(x => x.GameBiz == server.GameBiz) is GameBizIcon icon)
                {
                    CurrentGameBizIcon = icon;
                    CurrentGameBiz = icon.GameBiz;
                    CurrentGameId = icon.GameId;
                    icon.IsSelected = true;
                }
                else
                {
                    CurrentGameBizIcon = server;
                    CurrentGameBiz = server.GameBiz;
                    CurrentGameId = server.GameId;
                    server.IsSelected = true;
                }

                CurrentGameChanged?.Invoke(this, (CurrentGameBiz, CurrentGameId, false));
                // 关闭弹出的服务器选择菜单
                if (VisualTreeHelper.GetOpenPopupsForXamlRoot(this.XamlRoot).FirstOrDefault() is Popup popup)
                {
                    popup.IsOpen = false;
                }
                HideFullBackground();
                _isGameBizDisplayPressed = false;
                AppConfig.CurrentGameBiz = server.GameBiz;
            }
        }
        catch { }
    }


    /// <summary>
    /// 固定游戏服务器图标到待选区
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Button_PinGameBiz_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is GameBizIcon server)
        {
            var biz = server.GameBiz;
            if (GameBizIcons.FirstOrDefault(x => x.GameBiz == biz) is GameBizIcon icon)
            {
                GameBizIcons.Remove(icon);
                server.IsPinned = false;
            }
            else
            {
                GameBizIcons.Add(server);
                server.IsPinned = true;
            }
        }
    }




    #endregion





    #region Installed Games


    /// <summary>
    /// 已安装游戏的实际占用空间
    /// </summary>
    public string? InstalledGamesActualSize { get; set => SetProperty(ref field, value); }


    /// <summary>
    /// 已安装游戏的总空间
    /// </summary>
    public string? InstalledGamesSavedSize { get; set => SetProperty(ref field, value); }




    public ObservableCollection<GameBizIcon> InstalledGames { get; set; } = new();


    private static readonly GameBiz[] HypergryphAutoSearchCandidates =
    [
        GameBiz.arknights_cn,
        GameBiz.arknights_bilibili,
        GameBiz.endfield_cn,
        GameBiz.endfield_bilibili,
    ];



    private CancellationTokenSource? _initializeInstalledGamesCancellationTokenSource;


    /// <summary>
    /// 初始化已安装游戏列表，计算已安装游戏的实际占用空间
    /// </summary>
    /// <returns></returns>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task InitializeInstalledGamesAsync() => RefreshInstalledGamesAsync(refreshSizes: true);


    private async Task RefreshInstalledGamesAsync(bool refreshSizes)
    {
        const double GB = 1 << 30;
        try
        {
            var inputs = GameBizDisplays.Select(display => display.Servers.Select(server =>
            {
                string? installPath = GameLauncherService.GetSelectableGameInstallPath(server.GameBiz);
                bool installed = Directory.Exists(installPath);
                string? customPath = !installed && TryGetCustomLaunchPath(server.GameBiz, out string? path) ? path : null;
                return (Server: server, InstallPath: installed ? installPath : null, CustomPath: customPath);
            }).Where(x => x.InstallPath != null || x.CustomPath != null).ToArray()).ToArray();
            var available = inputs.SelectMany(x => x).ToArray();
            if (!refreshSizes && available.Length == InstalledGames.Count
                && available.Zip(InstalledGames).All(pair => ReferenceEquals(pair.First.Server, pair.Second)
                    && string.Equals(pair.Second.InstallPath, pair.First.InstallPath ?? pair.First.CustomPath, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            _initializeInstalledGamesCancellationTokenSource?.Cancel();
            _initializeInstalledGamesCancellationTokenSource?.Dispose();
            _initializeInstalledGamesCancellationTokenSource = new();
            CancellationToken token = _initializeInstalledGamesCancellationTokenSource.Token;

            foreach (GameBizIcon server in InstalledGames)
            {
                server.InstallPath = null;
                server.TotalSize = 0;
            }
            InstalledGames.Clear();
            InstalledGamesActualSize = null;
            InstalledGamesSavedSize = null;
            foreach (var item in available)
            {
                item.Server.InstallPath = item.InstallPath ?? item.CustomPath;
                item.Server.TotalSize = 0;
                InstalledGames.Add(item.Server);
            }
            var snapshot = await Task.Run(() =>
            {
                var installed = new List<(GameBizIcon Server, long Size)>();
                var files = new List<FileInfo>();
                foreach (var display in inputs)
                {
                    var duplicateFiles = new List<FileInfo>();
                    int serverCount = 0;
                    foreach (var input in display)
                    {
                        token.ThrowIfCancellationRequested();
                        if (input.InstallPath != null)
                        {
                            var serverFiles = new List<FileInfo>();
                            long size = 0;
                            foreach (var file in new DirectoryInfo(input.InstallPath).EnumerateFiles("*", SearchOption.AllDirectories))
                            {
                                token.ThrowIfCancellationRequested();
                                size += file.Length;
                                serverFiles.Add(file);
                            }
                            installed.Add((input.Server, size));
                            if (serverFiles.Count > 0)
                            {
                                serverCount++;
                                duplicateFiles.AddRange(serverFiles);
                            }
                        }
                    }
                    if (serverCount > 1) files.AddRange(duplicateFiles);
                }
                return (Installed: installed, Files: files);
            }, token);
            token.ThrowIfCancellationRequested();
            foreach (var item in snapshot.Installed)
            {
                item.Server.TotalSize = item.Size;
            }
            long totalSize = snapshot.Installed.Sum(x => x.Size);
            InstalledGamesActualSize = $"{totalSize / GB:F2}GB";
            if (snapshot.Files.Count > 0)
            {
                var usage = await Task.Run(() =>
                {
                    long fileSize = 0;
                    var identities = new Dictionary<string, long>();
                    foreach (var file in snapshot.Files)
                    {
                        token.ThrowIfCancellationRequested();
                        fileSize += file.Length;
                        using var handle = File.OpenHandle(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        var idInfo = Kernel32.GetFileInformationByHandleEx<Kernel32.FILE_ID_INFO>(handle, Kernel32.FILE_INFO_BY_HANDLE_CLASS.FileIdInfo);
                        var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref idInfo, 1));
                        identities[Convert.ToHexString(bytes)] = file.Length;
                    }
                    return (FileSize: fileSize, ActualSize: identities.Values.Sum());
                }, token);
                token.ThrowIfCancellationRequested();
                InstalledGamesActualSize = $"{(totalSize - usage.FileSize + usage.ActualSize) / GB:F2}GB";
                InstalledGamesSavedSize = $"{(usage.FileSize - usage.ActualSize) / GB:F2}GB";
            }

        }
        catch (OperationCanceledException)
        {
            // A newer scan owns publication.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Calculate installed game storage");
            InAppToast.MainWindow?.Warning(Lang.GameSelector_StorageCalculationFailed, ex.Message);
        }
    }




    /// <summary>
    /// 从注册表自动搜索已安装的游戏
    /// </summary>
    [RelayCommand]
    public async Task AutoSearchInstalledGamesAsync()
    {
        try
        {
            List<GameInfo> gameInfos = GetCachedGameInfos();
            var selectedGameBizs = new List<GameBiz>();
            var selectedGameBizSet = new HashSet<GameBiz>();

            void AddSelectedGameBiz(GameBiz gameBiz)
            {
                if (selectedGameBizSet.Add(gameBiz))
                {
                    selectedGameBizs.Add(gameBiz);
                }
            }

            var hoYoPlayGames = gameInfos.Select(x => x.IsBilibiliServer() ? (GameBiz)$"{x.GameBiz.Game}_bilibili" : x.GameBiz)
                .Concat(GameBiz.AllGameBizs.Where(x => LauncherId.FromGameBiz(x) is not null))
                .Where(IsSelectableGameBiz)
                .Distinct();
            foreach (GameBiz gameBiz in hoYoPlayGames)
            {
                string? path = GameLauncherService.GetGameInstallPath(gameBiz);
                if (!string.IsNullOrWhiteSpace(path))
                {
                    if (Directory.Exists(path) || AppConfig.GetGameInstallPathRemovable(gameBiz))
                    {
                        AddSelectedGameBiz(gameBiz);
                        continue;
                    }
                }
                string key = "";
                if (gameBiz.Server is "cn")
                {
                    key = $@"HKEY_CURRENT_USER\Software\miHoYo\HYP\1_1\{gameBiz}";
                }
                else if (gameBiz.Server is "global")
                {
                    key = $@"HKEY_CURRENT_USER\Software\Cognosphere\HYP\1_0\{gameBiz}";
                }
                if (!string.IsNullOrWhiteSpace(key))
                {
                    path = Registry.GetValue(key, "GameInstallPath", null) as string;
                    if (Directory.Exists(path))
                    {
                        await AppConfig.GetService<GameInstallService>().StopActiveTaskAsync(gameBiz);
                        GameLauncherService.ChangeGameInstallPath(gameBiz, path);
                        AddSelectedGameBiz(gameBiz);
                        continue;
                    }
                }
            }
            foreach (GameBiz gameBiz in HypergryphAutoSearchCandidates)
            {
                string? path = GameLauncherService.GetSelectableGameInstallPath(gameBiz);
                if (!string.IsNullOrWhiteSpace(path) && (Directory.Exists(path) || AppConfig.GetGameInstallPathRemovable(gameBiz)))
                {
                    AddSelectedGameBiz(gameBiz);
                    continue;
                }
                if (TryGetCustomLaunchPath(gameBiz, out _))
                {
                    AddSelectedGameBiz(gameBiz);
                }
            }
            if (selectedGameBizs.Count == 0)
            {
                ShowFullBackground();
                InAppToast.MainWindow?.Information(Lang.GameSelector_NoGamesFound, Lang.GameSelector_SelectGameToLocate, 0);
                return;
            }
            foreach (GameBiz gameBiz in selectedGameBizs)
            {
                if (GameBizIcons.All(x => x.GameBiz != gameBiz))
                {
                    GameBizIcons.Add(new GameBizIcon(gameBiz, FindPresentation(gameInfos, gameBiz)));
                }
            }
            InitializeGameServerArea(gameInfos);
            InitializeInstalledGamesCommand.Execute(null);
            if (!IsPinned)
            {
                Pin();
            }
            if (CurrentGameBizIcon is null)
            {
                ShowFullBackground();
            }
            InAppToast.MainWindow?.Success(string.Format(Lang.GameSelector_GamesFound, selectedGameBizs.Count));
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            InAppToast.MainWindow?.Error(Lang.GameLauncherSettingDialog_AnUnknownErrorOccurredPleaseCheckTheLogs, ex.Message);
        }
    }


    private static bool TryGetCustomLaunchPath(GameBiz gameBiz, out string? customLaunchPath)
    {
        customLaunchPath = null;
        if (!(GameLauncherService.IsHypergryphGame(gameBiz) || gameBiz.IsLocalOnly())
            || !AppConfig.GetEnableCustomLaunch(gameBiz))
        {
            return false;
        }
        customLaunchPath = GameLauncherService.GetThirdPartyToolPath(gameBiz);
        return !string.IsNullOrWhiteSpace(customLaunchPath);
    }




    /// <summary>
    /// 防止点击已安装游戏列表时，触发 <see cref="Border_FullBackground_Tapped(object, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs)"/>
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Expander_InstalledGamesActualSize_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        e.Handled = true;
    }



    #endregion







}

