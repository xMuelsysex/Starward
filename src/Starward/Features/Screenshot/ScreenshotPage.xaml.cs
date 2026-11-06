// 文件说明：ScreenshotPage 页面的代码后置，负责数据加载、事件处理和界面状态同步。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Starward.Features.Shade;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameLauncher;
using Starward.Features.HoYoPlay;
using Starward.Frameworks;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.System;


namespace Starward.Features.Screenshot;

public sealed partial class ScreenshotPage : PageBase
{


    private readonly ILogger<ScreenshotPage> _logger = AppConfig.GetLogger<ScreenshotPage>();


    private readonly HoYoPlayService _hoyoplayService = AppConfig.GetService<HoYoPlayService>();


    private GameId? CurrentHoYoPlayGameId => CurrentGameId is not null
        && CurrentGameId.GameBiz == CurrentGameBiz
        && GameId.IsSupportedHoYoPlayGameId(CurrentGameId)
            ? CurrentGameId
            : GameId.FromGameBiz(CurrentGameBiz);




    public ScreenshotPage()
    {
        this.InitializeComponent();
    }


    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Image_Emoji.Source = CurrentGameBiz.ToGame().Value switch
        {
            GameBiz.hk4e => new BitmapImage(AppConfig.EmojiPaimon),
            GameBiz.hkrpg => new BitmapImage(AppConfig.EmojiPom),
            GameBiz.bh3 => new BitmapImage(AppConfig.EmojiAI),
            GameBiz.nap => new BitmapImage(AppConfig.EmojiBangboo),
            GameBiz.arknights => new BitmapImage(new Uri("ms-appx:///Assets/Image/icon_arknights.jpg")),
            GameBiz.endfield => new BitmapImage(new Uri("ms-appx:///Assets/Image/icon_endfield.jpg")),
            _ => null,
        };
    }



    protected override async void OnLoaded()
    {
        _isActive = true;
        WeakReferenceMessenger.Default.Register<ShadeScreenshotDirectoryMessage>(this, (recipient, message) =>
        {
            if (message.GameBiz == CurrentGameBiz) DispatcherQueue.TryEnqueue(() => AddShadeDirectory(message.Directory));
        });
        await Task.Delay(16);
        if (_isActive) Initialize();
    }



    protected override void OnUnloaded()
    {
        _isActive = false;
        _loadCancellation?.Cancel();
        _loadCancellation?.Dispose();
        _loadCancellation = null;
        WeakReferenceMessenger.Default.Unregister<ShadeScreenshotDirectoryMessage>(this);
        _pendingScans.Clear();
        _pendingShadeFolders.Clear();
        try
        {
            foreach (var item in _watchers)
            {
                item.Dispose();
            }
            _watchers.Clear();
            _folders.Clear();
            _screenshotDict.Clear();
            _screenshotItems = null;
            ScreenshotGroups = null!;
            ScreenshotViewSource.Source = null;
        }
        catch { }
    }



    public bool MutliSelect
    {
        get; set
        {
            field = value;
            GridView_Images.SelectionMode = value ? ListViewSelectionMode.Multiple : ListViewSelectionMode.None;
        }
    }


    public string SelectCountText { get; set => SetProperty(ref field, value); }


    private bool _isActive;

    private CancellationTokenSource? _loadCancellation;

    private readonly List<Dictionary<string, ScreenshotItem?>> _pendingScans = new();

    private readonly HashSet<string> _pendingShadeFolders = new(StringComparer.OrdinalIgnoreCase);

    private List<FileSystemWatcher> _watchers = new();

    private List<ScreenshotFolder> _folders = new();

    private Dictionary<string, ScreenshotItem> _screenshotDict = new(StringComparer.OrdinalIgnoreCase);

    private ObservableCollection<ScreenshotItem>? _screenshotItems;

    public CollectionViewSource ScreenshotViewSource { get; set => SetProperty(ref field, value); } = new() { IsSourceGrouped = true };

    public ObservableCollection<ScreenshotItemGroup> ScreenshotGroups { get; set { if (SetProperty(ref field, value)) { ScreenshotViewSource.Source = value; } } }


    private async void Initialize()
    {
        _loadCancellation?.Cancel();
        _loadCancellation?.Dispose();
        _loadCancellation = new();
        CancellationToken token = _loadCancellation.Token;
        _pendingScans.Clear();
        var changes = new Dictionary<string, ScreenshotItem?>(StringComparer.OrdinalIgnoreCase);
        _pendingScans.Add(changes);
        try
        {
            foreach (var item in _watchers)
            {
                item.Dispose();
            }
            _watchers.Clear();
            _folders.Clear();
            _screenshotDict.Clear();
            _screenshotItems = null;
            ScreenshotGroups = null!;

            (string? defaultFolder, string? inGameFolder) = await GetGameScreenshotPathAsync();
            token.ThrowIfCancellationRequested();
            if (defaultFolder is not null)
            {
                string folder = Path.GetFullPath(defaultFolder);
                if (_folders.FirstOrDefault(x => x.Folder == folder) is null)
                {
                    var watcher = CreateFileSystemWatcher(folder, token);
                    _watchers.Add(watcher);
                    _folders.Add(new(folder) { Default = true });
                }
            }
            if (inGameFolder is not null)
            {
                string folder = Path.GetFullPath(inGameFolder);
                if (_folders.FirstOrDefault(x => x.Folder == folder) is null)
                {
                    var watcher = CreateFileSystemWatcher(folder, token);
                    _watchers.Add(watcher);
                    _folders.Add(new(folder) { InGame = true });
                }
            }

            string? externalFolder = AppConfig.GetExternalScreenshotFolder(CurrentGameBiz);
            if (!string.IsNullOrWhiteSpace(externalFolder))
            {
                foreach (var item in externalFolder.Split(';'))
                {
                    string folder = item.Trim();
                    if (Directory.Exists(folder))
                    {
                        folder = Path.GetFullPath(folder);
                        if (_folders.FirstOrDefault(x => x.Folder == folder) is null)
                        {
                            var watcher = CreateFileSystemWatcher(folder, token);
                            _watchers.Add(watcher);
                            _folders.Add(new(folder));
                        }
                    }
                }
            }

            GameBiz biz = CurrentGameBiz;
            var shadeFolders = await Task.Run(() => AppConfig.GetService<ShadeService>().GetScreenshotDirectories(biz), token);
            token.ThrowIfCancellationRequested();
            foreach (string folder in shadeFolders.Concat(_pendingShadeFolders))
            {
                if (_folders.Any(item => item.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase))) continue;
                _watchers.Add(CreateFileSystemWatcher(folder, token));
                _folders.Add(new(folder));
            }

            _pendingShadeFolders.Clear();
            string[] folders = _folders.Select(x => x.Folder).ToArray();
            var snapshot = await Task.Run(() => ReadScreenshots(folders, token), token);
            token.ThrowIfCancellationRequested();
            CompleteScan(snapshot, changes);
            _screenshotDict = snapshot;
            var screenshots = snapshot.Values;
            _screenshotItems = new(screenshots.OrderByDescending(x => x.CreationTime).ToList());
            var groups = _screenshotItems.GroupBy(x => x.TimeMonthDay).Select(x => new ScreenshotItemGroup(x.Key, x)).ToList();
            ScreenshotGroups = new(groups);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Initialize");
        }
        finally { _pendingScans.Remove(changes); }
    }


    public async Task<(string? BackupFolder, string? ScreenshotFolder)> GetGameScreenshotPathAsync()
    {
        try
        {
            string? backupFolder = null, screenshotFolder = null;
            string? name = ScreenshotFolderResolver.GetExecutableFolderName(GameLauncherService.GetGameExeName(CurrentGameBiz));
            string? relativePath = ScreenshotFolderResolver.GetKnownInGameScreenshotRelativePath(CurrentGameBiz);
            GameId? currentGameId = CurrentHoYoPlayGameId;
            if ((name is null || relativePath is null) && currentGameId is not null)
            {
                var config = await _hoyoplayService.GetGameConfigAsync(currentGameId);
                if (config is not null)
                {
                    name ??= ScreenshotFolderResolver.GetExecutableFolderName(config.ExeFileName);
                    relativePath ??= config.GameScreenshotDir;
                }
            }
            name ??= ScreenshotFolderResolver.GetFallbackFolderName(CurrentGameBiz);
            string? folder = AppConfig.ScreenshotFolder;
            if (!Directory.Exists(folder))
            {
                folder = Path.Join(AppConfig.UserDataFolder, "Screenshots");
            }
            folder = Path.Join(folder, name);
            Directory.CreateDirectory(folder);
            backupFolder = folder;
            string? installPath = GameLauncherService.GetGameInstallPath(CurrentGameBiz);
            if (!string.IsNullOrWhiteSpace(installPath) && !string.IsNullOrWhiteSpace(relativePath))
            {
                folder = Path.Join(installPath, relativePath);
                if (Directory.Exists(folder))
                {
                    screenshotFolder = folder;
                }
            }
            return (backupFolder, screenshotFolder);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get game screenshot path");
        }
        return (null, null);
    }


    private static Dictionary<string, ScreenshotItem> ReadScreenshots(IEnumerable<string> folders, CancellationToken token)
    {
        var result = new Dictionary<string, ScreenshotItem>(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in folders)
        {
            foreach (string file in Directory.EnumerateFiles(folder))
            {
                token.ThrowIfCancellationRequested();
                string path = Path.GetFullPath(file);
                if (ScreenshotHelper.IsSupportedExtension(file) && !result.ContainsKey(path))
                {
                    result.Add(path, new ScreenshotItem(file));
                }
            }
        }
        return result;
    }


    private async void AddShadeDirectory(string folder)
    {
        if (!_isActive) return;
        if (_loadCancellation is null)
        {
            _pendingShadeFolders.Add(folder);
            return;
        }
        if (_folders.Any(item => item.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase))) return;
        CancellationToken token = _loadCancellation.Token;
        var changes = new Dictionary<string, ScreenshotItem?>(StringComparer.OrdinalIgnoreCase);
        _pendingScans.Add(changes);
        try
        {
            _folders.Add(new(folder));
            _watchers.Add(CreateFileSystemWatcher(folder, token));
            var items = await Task.Run(() => ReadScreenshots([folder], token), token);
            token.ThrowIfCancellationRequested();
            CompleteScan(items, changes);
            foreach (var item in items.Values) AddScreenshot(item);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { _logger.LogError(ex, "Add Shade screenshot directory"); }
        finally { _pendingScans.Remove(changes); }
    }

    private void CompleteScan(Dictionary<string, ScreenshotItem> snapshot, Dictionary<string, ScreenshotItem?> changes)
    {
        _pendingScans.Remove(changes);
        foreach (var change in changes)
        {
            if (change.Value is null) snapshot.Remove(change.Key);
            else snapshot[change.Key] = change.Value;
        }
    }

    private FileSystemWatcher CreateFileSystemWatcher(string folder, CancellationToken token)
    {
        var watcher = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName };
        foreach (var filter in ScreenshotHelper.WatcherFilters) watcher.Filters.Add(filter);
        watcher.Created += (sender, e) => FileSystemWatcher_Created(e, token);
        watcher.Deleted += (sender, e) => DispatcherQueue.TryEnqueue(() =>
        {
            if (!token.IsCancellationRequested) RemoveScreenshot(Path.GetFullPath(e.FullPath));
        });
        watcher.EnableRaisingEvents = true;
        return watcher;
    }

    private async void FileSystemWatcher_Created(FileSystemEventArgs e, CancellationToken token)
    {
        try
        {
            if (!ScreenshotHelper.IsSupportedExtension(e.FullPath) || !File.Exists(e.FullPath)) return;
            await ScreenshotHelper.WaitForFileReleaseAsync(e.FullPath, token);
            token.ThrowIfCancellationRequested();
            var item = new ScreenshotItem(e.FullPath);
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!token.IsCancellationRequested && File.Exists(item.FilePath)) AddScreenshot(item);
            });
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { _logger.LogError(ex, "File system watcher created event"); }
    }

    // All dictionary, grouping and collection mutations belong to the UI dispatcher.
    private void AddScreenshot(ScreenshotItem item)
    {
        string path = Path.GetFullPath(item.FilePath);
        foreach (var changes in _pendingScans) changes[path] = item;
        if (!_screenshotDict.TryAdd(path, item)) return;
        ScreenshotGroups ??= new();
        _screenshotItems ??= new();
        _screenshotItems.Insert(0, item);
        var group = ScreenshotGroups.FirstOrDefault(x => x.Header == item.TimeMonthDay);
        if (group != null) group.Insert(0, item);
        else ScreenshotGroups.Insert(0, new ScreenshotItemGroup(item.TimeMonthDay, [item]));
        UpdateSelectCountText();
    }

    private void RemoveScreenshot(string path)
    {
        foreach (var changes in _pendingScans) changes[path] = null;
        if (!_screenshotDict.Remove(path, out var item)) return;
        _screenshotItems?.Remove(item);
        var group = ScreenshotGroups?.FirstOrDefault(x => x.Header == item.TimeMonthDay);
        if (group != null)
        {
            group.Remove(item);
            if (group.Count == 0) ScreenshotGroups!.Remove(group);
        }
        UpdateSelectCountText();
    }



    [RelayCommand]
    private void OpenImageBatchConvertWindow()
    {
        try
        {
            var list = MutliSelect ? GridView_Images.SelectedItems.Cast<ScreenshotItem>().ToList() : [];
            new ImageBatchConvertWindow().Activate(list);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Open image batch convert window");
        }
    }


    [RelayCommand]
    private async Task ManageScreenshotFolderAsync()
    {
        try
        {
            var dialog = new ScreenshotFolderManageDialog
            {
                Folders = _folders,
                CurrentGameBiz = CurrentGameBiz,
                CurrentGameId = CurrentHoYoPlayGameId,
                XamlRoot = this.XamlRoot,
            };
            await dialog.ShowAsync();
            if (dialog.FolderChanged)
            {
                string folder = string.Join(';', dialog.Folders.Where(x => x.CanRemove).Select(x => x.Folder));
                AppConfig.SetExternalScreenshotFolder(CurrentGameBiz, folder);
                Initialize();
                UpdateSelectCountText();
            }
        }
        catch { }
    }


    private void GridView_Images_ItemClick(object sender, ItemClickEventArgs e)
    {
        try
        {
            if (GridView_Images.SelectionMode is ListViewSelectionMode.None)
            {
                if (e.ClickedItem is ScreenshotItem item)
                {
                    _ = new ImageViewWindow2().ShowWindowAsync(this.XamlRoot.ContentIslandEnvironment.AppWindowId, item, _screenshotItems);
                }
            }
        }
        catch { }
    }


    private async void GridView_Images_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
    {
        try
        {
            var list = new List<StorageFile>();
            foreach (var dragItem in e.Items)
            {
                if (dragItem is ScreenshotItem item)
                {
                    if (File.Exists(item.FilePath))
                    {
                        var file = await StorageFile.GetFileFromPathAsync(item.FilePath);
                        list.Add(file);
                    }
                }
            }
            if (list.Count > 0)
            {
                e.Data.RequestedOperation = DataPackageOperation.Copy;
                e.Data.SetStorageItems(list, true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Drag image starting");
        }
    }


    private void GridView_Images_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateSelectCountText();
    }


    private void UpdateSelectCountText()
    {
        try
        {
            if (MutliSelect)
            {
                SelectCountText = $"{GridView_Images.SelectedItems.Count}/{_screenshotItems?.Count ?? 0}";
            }
            else
            {
                SelectCountText = $"{_screenshotItems?.Count ?? 0}";
            }
        }
        catch { }
    }



    private void MenuFlyoutItem_ScreenshotInfo_Loading(FrameworkElement sender, object args)
    {
        try
        {
            if (sender.DataContext is ScreenshotItem item)
            {
                item.UpdatePixelSize();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get image pixel size");
        }
    }


    private void MenuFlyoutItem_Open_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement { DataContext: ScreenshotItem item })
            {
                _ = new ImageViewWindow2().ShowWindowAsync(this.XamlRoot.ContentIslandEnvironment.AppWindowId, item, _screenshotItems);
            }
        }
        catch { }
    }


    private async void MenuFlyoutItem_CopyFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (GridView_Images.SelectionMode is ListViewSelectionMode.Multiple && GridView_Images.SelectedItems.Count > 0)
            {
                var list = new List<StorageFile>();
                foreach (ScreenshotItem item in GridView_Images.SelectedItems.Cast<ScreenshotItem>())
                {
                    if (File.Exists(item.FilePath))
                    {
                        var file = await StorageFile.GetFileFromPathAsync(item.FilePath);
                        list.Add(file);
                    }
                }
                if (list.Count > 0)
                {
                    ClipboardHelper.SetStorageItems(DataPackageOperation.Copy, list.ToArray());
                    InAppToast.MainWindow?.Success(Lang.ImageViewWindow2_CopiedToClipboard, string.Format(Lang.ScreenshotPage_Total0Files, list.Count), 1500);
                }
            }
            else if (sender is FrameworkElement fe && fe.DataContext is ScreenshotItem item)
            {
                if (File.Exists(item.FilePath))
                {
                    var file = await StorageFile.GetFileFromPathAsync(item.FilePath);
                    ClipboardHelper.SetStorageItems(DataPackageOperation.Copy, file);
                    InAppToast.MainWindow?.Success(Lang.ImageViewWindow2_CopiedToClipboard, null, 1500);
                }
                else
                {
                    InAppToast.MainWindow?.Warning(Lang.ImageViewWindow2_FileDoesNotExist, item.FilePath, 3000);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to copy file to clipboard");
        }
    }


    private async void MenuFlyoutItem_CopyAsJPG_Click(object sender, RoutedEventArgs e)
    {
        static string GetSizeString(long size)
        {
            const double KB = 1 << 10;
            const double MB = 1 << 20;
            if (size >= MB)
            {
                return $"{size / MB:F2} MB";
            }
            else
            {
                return $"{size / KB:F2} KB";
            }
        }
        try
        {
            if (sender is FrameworkElement fe && fe.DataContext is ScreenshotItem item)
            {
                if (File.Exists(item.FilePath))
                {
                    string jpgFilePath = await ScreenshotHelper.ConvertToJpgAsync(item.FilePath);
                    var file = await StorageFile.GetFileFromPathAsync(jpgFilePath);
                    ClipboardHelper.SetStorageItems(DataPackageOperation.Copy, file);
                    InAppToast.MainWindow?.Success($"{Lang.ImageViewWindow2_CopiedToClipboard} ({GetSizeString(new FileInfo(jpgFilePath).Length)})", null, 1500);
                }
                else
                {
                    InAppToast.MainWindow?.Warning(Lang.ImageViewWindow2_FileDoesNotExist, item.FilePath, 3000);
                }
            }
        }
        catch (Exception ex)
        {
            InAppToast.MainWindow?.Error(Lang.ImageViewWindow2_CopyAsJPG, ex.Message, 3000);
            _logger.LogError(ex, "Failed to copy file as JPG to clipboard");
        }
    }


    private async void MenuFlyoutItem_OpenInExplorer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement fe && fe.DataContext is ScreenshotItem item)
            {
                if (File.Exists(item.FilePath))
                {
                    var file = await StorageFile.GetFileFromPathAsync(item.FilePath);
                    var options = new FolderLauncherOptions();
                    options.ItemsToSelect.Add(file);
                    await Launcher.LaunchFolderAsync(await file.GetParentAsync(), options);
                }
                else
                {
                    InAppToast.MainWindow?.Warning(Lang.ImageViewWindow2_FileDoesNotExist, item.FilePath, 3000);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open file in explorer");
        }
    }


    private async void MenuFlyoutItem_OpenWithDefault_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement fe && fe.DataContext is ScreenshotItem item)
            {
                if (File.Exists(item.FilePath))
                {
                    var file = await StorageFile.GetFileFromPathAsync(item.FilePath);
                    await Launcher.LaunchFileAsync(file);
                }
                else
                {
                    InAppToast.MainWindow?.Warning(Lang.ImageViewWindow2_FileDoesNotExist, item.FilePath, 3000);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open file with default application");
        }
    }


    private async void MenuFlyoutItem_OpenWith_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement fe && fe.DataContext is ScreenshotItem item)
            {
                if (File.Exists(item.FilePath))
                {
                    var file = await StorageFile.GetFileFromPathAsync(item.FilePath);
                    var options = new LauncherOptions { DisplayApplicationPicker = true };
                    await Launcher.LaunchFileAsync(file, options);
                }
                else
                {
                    InAppToast.MainWindow?.Warning(Lang.ImageViewWindow2_FileDoesNotExist, item.FilePath, 3000);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open file with application picker");
        }
    }


    private async void MenuFlyoutItem_Delete_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (GridView_Images.SelectionMode is ListViewSelectionMode.Multiple && GridView_Images.SelectedItems.Count > 0)
            {
                var list = GridView_Images.SelectedItems.Cast<ScreenshotItem>().ToList();
                foreach (ScreenshotItem item in list)
                {
                    if (File.Exists(item.FilePath))
                    {
                        var file = await StorageFile.GetFileFromPathAsync(item.FilePath);
                        await file.DeleteAsync();
                    }
                    _screenshotItems?.Remove(item);
                    if (ScreenshotGroups?.FirstOrDefault(x => x.Header == item.TimeMonthDay) is ScreenshotItemGroup group)
                    {
                        if (group.Remove(item))
                        {
                            _screenshotDict.Remove(Path.GetFullPath(item.FilePath));
                            if (group.Count == 0)
                            {
                                ScreenshotGroups.Remove(group);
                            }
                        }
                    }
                }
            }
            else if (sender is FrameworkElement fe && fe.DataContext is ScreenshotItem item)
            {
                if (File.Exists(item.FilePath))
                {
                    var file = await StorageFile.GetFileFromPathAsync(item.FilePath);
                    await file.DeleteAsync();
                }
                _screenshotItems?.Remove(item);
                if (ScreenshotGroups?.FirstOrDefault(x => x.Header == item.TimeMonthDay) is ScreenshotItemGroup group)
                {
                    if (group.Remove(item))
                    {
                        _screenshotDict.Remove(Path.GetFullPath(item.FilePath));
                        if (group.Count == 0)
                        {
                            ScreenshotGroups.Remove(group);
                        }
                    }
                }
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            // TODO 使用 RPC 删除
            InAppToast.MainWindow?.Warning(Lang.ImageViewWindow2_UnableToDeleteTheFile, Lang.ImageViewWindow2_InsufficientPermissionsOrTheFileIsInUse, 5000);
            _logger.LogError(ex, "Failed to delete image file");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete image file");
        }
    }


}
