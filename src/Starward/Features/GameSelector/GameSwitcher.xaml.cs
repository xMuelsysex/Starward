using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.ViewHost;
using Starward.GameInstall;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;


namespace Starward.Features.GameSelector;

[INotifyPropertyChanged]
public sealed partial class GameSwitcher : UserControl
{

    private readonly ILogger<GameSwitcher> _logger = AppConfig.GetLogger<GameSwitcher>();

    private readonly HoYoPlayService _hoYoPlayService = AppConfig.GetService<HoYoPlayService>();

    public event EventHandler<PinnedGameIcon>? CurrentGameChanged;

    private int _pinRevision;
    private int _navigationRevision;
    private readonly Dictionary<string, PinGameIconMessage> _pendingPins = new();
    private HashSet<string> _visibleIds = [];

    public ObservableCollection<PinnedGameIcon> PinnedGameIcons { get; set => SetProperty(ref field, value); } = new();

    public PinnedGameIcon? CurrentGameIcon { get; set => SetProperty(ref field, value); }



    public GameSwitcher()
    {
        InitializeComponent();
        InitializeSwitcher();
        WeakReferenceMessenger.Default.Register<PinGameIconMessage>(this, HandlePinGameIconMessage);
        WeakReferenceMessenger.Default.Register<MainViewNavigateMessage>(this, HandleMainViewNavigateMessage);
        WeakReferenceMessenger.Default.Register<EnabledLauncherConfigChangedMessage>(this, HandleEnabledLauncherConfigChangedMessage);
    }



    public void InitializeSwitcher()
    {
        int revision = ++_pinRevision;
        _pendingPins.Clear();
        try
        {
            PinnedGameIcons.CollectionChanged -= PinnedGameIcons_CollectionChanged;
            PinnedGameIcons.Clear();

            List<GameEntry> entries = GameEntryService.GetPinnedEntries();
            List<LauncherConfigModel> launchers = LauncherConfigModel.GetEnabled();
            foreach (var item in entries)
            {
                GameId gameId = new(item.GameId, item.GameBiz);
                LauncherConfigModel? launcher = launchers.FirstOrDefault(x => x.Id == item.LauncherId);
                if (launcher is null)
                {
                    continue;
                }
                GameInfo? gameInfo = gameId.GameBiz.IsHypergryph()
                    ? HypergryphGameCatalog.GetGameInfo(gameId)
                    : _hoYoPlayService.GetCachedGameInfo(gameId);
                if (gameInfo is not null)
                {
                    PinnedGameIcons.Add(new PinnedGameIcon(launcher, gameInfo));
                }
            }
            CurrentGameIcon = PinnedGameIcons.FirstOrDefault(x => x.GameId.Id == AppConfig.CurrentGameId);
            if (CurrentGameIcon is not null)
            {
                CurrentGameIcon.IsSelected = true;
            }
            if (!AppConfig.IsDesktopTest) _ = UpdatePinnedGameIconsAsync(entries, revision);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Initialize GameSwitcher.");
        }
        finally
        {
            ObserveIcons();
        }
    }


    private void ObserveIcons()
    {
        _visibleIds = PinnedGameIcons.Select(icon => icon.GameId.Id).ToHashSet();
        PinnedGameIcons.CollectionChanged += PinnedGameIcons_CollectionChanged;
    }


    private async Task UpdatePinnedGameIconsAsync(List<GameEntry> list, int revision)
    {
        try
        {
            int navigation = _navigationRevision;
            await Task.Delay(1000);
            if (revision != _pinRevision) return;
            var launchers = LauncherConfigModel.GetEnabled();
            try
            {
                await _hoYoPlayService.UpdateLauncherClientMapAsync(launchers.Select(x => x.ToLauncherConfig()));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Refresh launcher clients. Continue with cached metadata.");
            }
            int index = 0;
            foreach (var item in list)
            {
                if (revision != _pinRevision) return;
                GameId gameId = new(item.GameId, item.GameBiz);
                LauncherConfigModel? launcher = launchers.FirstOrDefault(x => x.Id == item.LauncherId);
                if (launcher is null) continue;
                GameInfo? gameInfo;
                try
                {
                    gameInfo = gameId.GameBiz.IsHypergryph()
                        ? HypergryphGameCatalog.GetGameInfo(gameId)
                        : await _hoYoPlayService.GetGameInfoAsync(gameId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Refresh pinned game {GameId}.", gameId);
                    if (PinnedGameIcons.Any(x => x.GameId == gameId)) index++;
                    continue;
                }
                if (revision != _pinRevision) return;
                PinnedGameIcon? icon = PinnedGameIcons.FirstOrDefault(x => x.GameId == gameId);
                if (gameInfo is null)
                {
                    if (icon is not null) index++;
                    continue;
                }
                if (icon is null)
                {
                    icon = new PinnedGameIcon(launcher, gameInfo);
                    PinnedGameIcons.CollectionChanged -= PinnedGameIcons_CollectionChanged;
                    try
                    {
                        PinnedGameIcons.Insert(index, icon);
                    }
                    finally
                    {
                        ObserveIcons();
                    }
                    if (navigation == _navigationRevision && CurrentGameIcon is null && icon.GameId.Id == AppConfig.CurrentGameId)
                    {
                        CurrentGameIcon = icon;
                        icon.IsSelected = true;
                        CurrentGameChanged?.Invoke(this, icon);
                    }
                }
                else
                {
                    icon.UpdateInfo(gameInfo);
                }
                index++;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Refresh pinned game icons.");
        }
    }


    private async void HandlePinGameIconMessage(object sender, PinGameIconMessage e)
    {
        GameId gameId = e.GameId.GameBiz == GameBiz.bh3_global
            ? new GameId(GameId.bh3_glb, GameBiz.bh3_global) : e.GameId;
        _pendingPins[gameId.Id] = e;
        try
        {
            if (!e.IsPinned)
            {
                var pinned = PinnedGameIcons.FirstOrDefault(x => x.GameId == gameId);
                if (pinned is not null)
                {
                    PinnedGameIcons.Remove(pinned);
                }
                else
                {
                    ++_pinRevision;
                    GameEntryService.SavePinnedIcons(PinnedGameIcons, [gameId.Id]);
                }
                return;
            }
            GameInfo? gameInfo = gameId as GameInfo
                ?? (gameId.GameBiz.IsHypergryph() ? HypergryphGameCatalog.GetGameInfo(gameId) : await _hoYoPlayService.GetGameInfoAsync(gameId));
            if (gameInfo is null || !ReferenceEquals(_pendingPins.GetValueOrDefault(gameId.Id), e))
            {
                return;
            }
            if (PinnedGameIcons.FirstOrDefault(x => x.GameId == gameId) is { } icon)
            {
                icon.UpdateInfo(gameInfo);
            }
            else if ((e.LauncherModel ?? LauncherConfigModel.FromId(e.LauncherConfig?.Id)) is { } model)
            {
                PinnedGameIcons.Add(new PinnedGameIcon(model, gameInfo));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Change pinned game {GameId}.", gameId);
        }
        finally
        {
            if (ReferenceEquals(_pendingPins.GetValueOrDefault(gameId.Id), e))
            {
                _pendingPins.Remove(gameId.Id);
            }
        }
    }


    private void HandleMainViewNavigateMessage(object sender, MainViewNavigateMessage e)
    {
        try
        {
            if (e.GameId is not null)
            {
                ++_navigationRevision;
                CurrentGameIcon?.IsSelected = false;
                CurrentGameIcon = null;
                if (PinnedGameIcons.FirstOrDefault(x => x.GameId == e.GameId
                    || (e.GameId.GameBiz == GameBiz.bh3_global && x.GameId.GameBiz == GameBiz.bh3_global)) is PinnedGameIcon icon)
                {
                    icon.IsSelected = true;
                    CurrentGameIcon = icon;
                }
            }
        }
        catch { }
    }


    private void HandleEnabledLauncherConfigChangedMessage(object sender, EnabledLauncherConfigChangedMessage e)
    {
        InitializeSwitcher();
    }



    /// <summary>
    /// 待选游戏变更时，保存配置
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void PinnedGameIcons_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        try
        {
            ++_pinRevision;
            var visible = PinnedGameIcons.Select(icon => icon.GameId.Id).ToHashSet();
            GameEntryService.SavePinnedIcons(PinnedGameIcons, _visibleIds.Except(visible));
            _visibleIds = visible;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Save pinned game icons.");
        }
    }



    /// <summary>
    /// 点击没有被选择的游戏图标
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameIcon_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is PinnedGameIcon icon)
        {
            ++_navigationRevision;
            CurrentGameIcon?.IsSelected = false;
            CurrentGameIcon = icon;
            icon.IsSelected = true;

            CurrentGameChanged?.Invoke(this, icon);
            AppConfig.CurrentGameId = icon.GameId.Id;
        }
    }



    /// <summary>
    /// 鼠标移入到游戏图标
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Grid_GameIcon_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is PinnedGameIcon icon)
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
        if (sender is FrameworkElement fe && fe.DataContext is PinnedGameIcon icon)
        {
            if (!icon.IsSelected)
            {
                icon.MaskOpacity = 1;
            }
        }
    }



}
