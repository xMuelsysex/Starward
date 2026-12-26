using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameLauncher;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.System;

namespace Starward.Features.Mods;

public sealed partial class ModWorkspaceWindow : WindowBase
{
    private readonly ILogger<ModWorkspaceWindow> _logger = AppConfig.GetLogger<ModWorkspaceWindow>();
    private readonly ModManagementService _mods = AppConfig.GetService<ModManagementService>();
    private readonly ModMarketService _market = AppConfig.GetService<ModMarketService>();
    private readonly GameId _game;
    private readonly string? _activePath;
    private CancellationTokenSource? _operation;
    private ModMarketAsset? _asset;
    private ModPage? _localPage;
    private string? _localPath;
    private int _page = 1;
    private string _query = "";
    private bool _hasNext;
    private bool _ready;

    public ModWorkspaceWindow(GameId game, string? activePath)
    {
        _game = game;
        _activePath = activePath;
        InitializeComponent();
        Title = $"{game.GameBiz.ToGameName()} · Mod 工作区";
        RootGrid.RequestedTheme = ShouldAppsUseDarkMode() ? ElementTheme.Dark : ElementTheme.Light;
        SystemBackdrop = new DesktopAcrylicBackdrop();
        SetIcon();
        Closed += (_, _) =>
        {
            _operation?.Cancel();
            _localPage?.Cancel();
        };
    }

    private GameBiz Game => _game.GameBiz;
    private string? InstallPath => InstallDirectories.SelectedItem as string;

    private async void RootGrid_Loaded(object sender, RoutedEventArgs args)
    {
        RootGrid.Loaded -= RootGrid_Loaded;
        var sources = _market.GetSources(Game);
        Sources.ItemsSource = sources;
        if (sources.Length > 0)
        {
            Sources.SelectedIndex = 0;
            foreach (var site in _mods.Settings.Market.ExternalSites)
            {
                if (!site.Games.TryGetValue(Game.Game, out var url)) continue;
                var entry = new MenuFlyoutItem { Text = $"{site.Name}（浏览器）" };
                entry.Click += async (_, _) => await OpenSiteAsync(url);
                SiteMenu.Items.Add(entry);
            }
            if (SiteMenu.Items.Count > 0) MoreSources.Visibility = Visibility.Visible;
        }
        else
        {
            WorkspaceTabs.Items.Remove(MarketTab);
            WorkspaceTabs.SelectedItem = LocalTab;
        }
        try
        {
            RefreshTargetsAndDownloads(_activePath);
        }
        catch (Exception ex) { ShowError(ex); }
        _ready = true;
        SetAvailability();
        if (sources.Length > 0) await LoadPageAsync(1, "");
        else await ShowLocalAsync();
    }

    private void RefreshTargetsAndDownloads(string? preferredPath)
    {
        var paths = GetInstallPaths();
        InstallDirectories.ItemsSource = paths;
        InstallDirectories.PlaceholderText = paths.Length == 0 ? "请先在游戏页安装或定位游戏" : "请选择安装目录";
        InstallDirectories.SelectedItem = paths.Length == 1 ? paths[0]
            : paths.FirstOrDefault(path => string.Equals(path, preferredPath, StringComparison.OrdinalIgnoreCase));
        if (Sources.Items.Count > 0) RefreshDownloads((Downloads.SelectedItem as ModMarketDownload)?.Path);
    }

    private async void RefreshTargets_Click(object sender, RoutedEventArgs args)
    {
        if (_localPage?.IsBusy == true)
        {
            ShowStatus("请等待本地 Mod 操作完成后再刷新。", InfoBarSeverity.Warning);
            return;
        }
        await RunAsync(_ =>
        {
            RefreshTargetsAndDownloads(InstallPath);
            ShowStatus($"安装目录：{InstallDirectories.Items.Count} 个，已下载附件：{Downloads.Items.Count} 个。");
            return Task.CompletedTask;
        });
        await ShowLocalAsync();
    }

    private string[] GetInstallPaths() => GameLauncherService.GetAllGameInstallPaths(_game)
        .Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private async void Sources_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_ready) await LoadPageAsync(1, SearchBox.Text.Trim());
    }

    private async void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        await LoadPageAsync(1, args.QueryText.Trim());

    private async void RefreshPage_Click(object sender, RoutedEventArgs args) => await LoadPageAsync(_page, _query);
    private async void PreviousPage_Click(object sender, RoutedEventArgs args) => await LoadPageAsync(_page - 1, _query);
    private async void NextPage_Click(object sender, RoutedEventArgs args) => await LoadPageAsync(_page + 1, _query);

    private Task LoadPageAsync(int page, string query)
    {
        if (Sources.SelectedItem is not ModMarketSource source || _operation is not null) return Task.CompletedTask;
        return RunAsync(async token =>
        {
            _page = page;
            _query = query;
            _hasNext = false;
            Results.ItemsSource = null;
            ResetDetail();
            var listing = await _market.BrowseAsync(Game, source, query, page, token);
            _hasNext = listing.HasNextPage;
            Results.ItemsSource = listing.Items;
            ShowStatus(listing.Items.Length == 0 ? "没有匹配的 Mod。" : $"{source} · 第 {page} 页");
        });
    }

    private async void Results_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_ready && _operation is null) await LoadDetailAsync();
    }

    private async void RefreshDetail_Click(object sender, RoutedEventArgs args) => await LoadDetailAsync();

    private async Task LoadDetailAsync()
    {
        ResetDetail();
        if (Results.SelectedItem is not ModMarketItem item)
        {
            SetAvailability();
            return;
        }
        DetailTitle.Text = item.Name;
        if (item.Repository is { } repo) Description.Text = $"{repo.Repository}\n许可：{repo.License}";
        await RunAsync(async token =>
        {
            var detail = await _market.GetDetailAsync(item, token);
            Description.Text = detail.Description;
            DownloadNote.Text = detail.DownloadNote;
            _asset = detail.Asset;
        });
    }

    private void ResetDetail()
    {
        _asset = null;
        DetailTitle.Text = "";
        Description.Text = "";
        DownloadNote.Text = "";
    }

    private async void OpenSite_Click(object sender, RoutedEventArgs args)
    {
        if (Results.SelectedItem is ModMarketItem item) await OpenSiteAsync(item.Site);
    }

    private Task OpenSiteAsync(Uri url) => RunAsync(async _ =>
    {
        if (!url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttps || url.UserInfo.Length != 0)
            throw new InvalidDataException("Mod 来源需要不含登录信息的 HTTPS 地址。");
        if (!await Launcher.LaunchUriAsync(url)) throw new InvalidOperationException("浏览器未能打开此原站链接。");
    });

    private async void Download_Click(object sender, RoutedEventArgs args)
    {
        if (_asset is not { } asset) return;
        await RunAsync(async token =>
        {
            var download = await _market.DownloadAsync(asset, token);
            RefreshDownloads(download.Path);
            ShowStatus("附件已保存。选定安装目录后可单独确认导入。", InfoBarSeverity.Success);
        });
    }

    private void RefreshDownloads(string? selectedPath = null)
    {
        var files = _market.GetDownloads(Game);
        Downloads.ItemsSource = files;
        Downloads.SelectedItem = files.FirstOrDefault(file => file.Path == selectedPath);
    }

    private async void Import_Click(object sender, RoutedEventArgs args)
    {
        if (InstallPath is not { } path || Downloads.SelectedItem is not ModMarketDownload download) return;
        await RunAsync(async token =>
        {
            if (!GetInstallPaths().Contains(path, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("目标安装目录已变化。请刷新目录和附件后重新选择；附件仍保留。");
            var installation = await Task.Run(() => _mods.GetInstallation(Game, path), token);
            var dialog = new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Title = "导入市场附件",
                Content = $"附件：{download.FileName}\n目标：{installation.InstallPath}\n\n成功后初始停用，可在本地管理中单独启用。",
                PrimaryButtonText = "导入",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            var progress = new Progress<string>(message => { if (!token.IsCancellationRequested) ShowStatus(message); });
            await _mods.ImportMarketModAsync(installation, download.Path, progress, token);
            _localPath = null;
            ShowStatus("Mod 已导入并停用；附件仍保留。", InfoBarSeverity.Success);
        });
    }

    private void Downloads_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_ready) SetAvailability();
    }

    private async void InstallDirectories_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_ready || _operation is not null) return;
        SetAvailability();
        await ShowLocalAsync();
    }

    private async void WorkspaceTabs_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_ready) await ShowLocalAsync();
    }

    private async Task ShowLocalAsync()
    {
        if (WorkspaceTabs.SelectedItem != LocalTab || _operation is not null) return;
        if (InstallPath is not { } path)
        {
            _localPage?.Cancel();
            _localPage = null;
            _localPath = null;
            LocalContent.Content = new TextBlock { Text = "请选择目标安装目录。安装或定位游戏后，点击“刷新目录和附件”。", TextWrapping = TextWrapping.Wrap };
            return;
        }
        if (_localPath == path) return;
        await RunAsync(async token =>
        {
            _localPage?.Cancel();
            _localPath = null;
            var page = new ModPage();
            _localPage = page;
            LocalContent.Content = page;
            using var registration = token.Register(page.Cancel);
            if (await page.InitializeAsync(_mods, Game, path)) _localPath = path;
        });
    }

    private async Task RunAsync(Func<CancellationToken, Task> action)
    {
        if (_operation is not null) return;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        SetAvailability();
        Status.IsOpen = false;
        try { await action(operation.Token); }
        catch (OperationCanceledException) when (operation.IsCancellationRequested) { ShowStatus("操作已取消。已下载的附件仍保留。"); }
        catch (Exception ex) { ShowError(ex); }
        finally
        {
            _operation = null;
            SetAvailability();
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs args) => _operation?.Cancel();

    private void SetAvailability()
    {
        bool idle = _operation is null;
        RefreshTargets.IsEnabled = WorkspaceTabs.IsEnabled = idle;
        InstallDirectories.IsEnabled = idle && InstallDirectories.Items.Count > 0;
        PreviousPage.IsEnabled = idle && _page > 1;
        NextPage.IsEnabled = idle && _hasNext;
        RefreshDetail.IsEnabled = OpenSite.IsEnabled = idle && Results.SelectedItem is ModMarketItem;
        Download.IsEnabled = idle && _asset is not null;
        Import.IsEnabled = idle && InstallPath is not null && Downloads.SelectedItem is ModMarketDownload;
        ImportHint.Text = InstallPath is null
            ? "可先浏览和下载。安装或定位游戏并选定目录后即可导入。"
            : "导入需绑定 Importer 目录或完整 XXMI 环境，并退出游戏。";
        Waiting.Visibility = CancelMarketOperation.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ShowError(Exception ex)
    {
        _logger.LogError(ex, "Open or operate Mod workspace for {Game}", Game.Value);
        ShowStatus(ex.Message, InfoBarSeverity.Error);
    }

    private void ShowStatus(string message, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        Status.Severity = severity;
        Status.Message = message;
        Status.IsOpen = true;
    }
}
