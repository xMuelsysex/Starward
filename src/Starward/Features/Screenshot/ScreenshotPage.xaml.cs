using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameLauncher;
using Starward.Features.Shade;
using Starward.GameInstall;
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
        _isUnloaded = false;
        WeakReferenceMessenger.Default.Register<ShadeScreenshotDirectoryMessage>(this, OnShadeScreenshotDirectoryAdded);
        await Task.Delay(16);
        if (_isUnloaded)
        {
            return;
        }
        Initialize();
    }



    protected override void OnUnloaded()
    {
        _isUnloaded = true;
        WeakReferenceMessenger.Default.Unregister<ShadeScreenshotDirectoryMessage>(this);
        try
        {
            ResetSession();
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


    private readonly List<FileSystemWatcher> _watchers = new();

    private readonly List<ScreenshotFolder> _folders = new();

    private readonly Dictionary<string, TrackedScreenshot> _screenshotDict = new(StringComparer.OrdinalIgnoreCase);

    private ObservableCollection<ScreenshotItem>? _screenshotItems;

    private bool _isUnloaded;

    private int _sessionVersion;

    private CancellationTokenSource? _sessionCts;

    private SessionEventState? _sessionEventState;

    private Dictionary<string, PendingScanChange>? _pendingScanChanges;

    public CollectionViewSource ScreenshotViewSource { get; set => SetProperty(ref field, value); } = new() { IsSourceGrouped = true };

    public ObservableCollection<ScreenshotItemGroup> ScreenshotGroups { get; set { if (SetProperty(ref field, value)) { ScreenshotViewSource.Source = value; } } }


    private readonly record struct PathEventState(long LatestSequence, bool IsDeleted);

    private readonly record struct TrackedScreenshot(ScreenshotItem Item, long EventSequence);

    private readonly record struct PendingScanChange(ScreenshotItem? Item, long EventSequence);

    private sealed class SessionEventState
    {
        private readonly object _gate = new();

        private readonly Dictionary<string, PathEventState> _events = new(StringComparer.OrdinalIgnoreCase);

        private long _nextSequence;

        public long RecordCreated(string fullPath)
        {
            lock (_gate)
            {
                long sequence = ++_nextSequence;
                _events[fullPath] = new PathEventState(sequence, false);
                return sequence;
            }
        }

        public long RecordDeleted(string fullPath)
        {
            lock (_gate)
            {
                long sequence = ++_nextSequence;
                _events[fullPath] = new PathEventState(sequence, true);
                return sequence;
            }
        }

        public (long Deleted, long Created) RecordRename(string? oldPath, string? newPath)
        {
            lock (_gate)
            {
                long deleted = oldPath is null ? 0 : RecordDeleted(oldPath);
                long created = newPath is null ? 0 : RecordCreated(newPath);
                return (deleted, created);
            }
        }

        public bool IsCurrentPathEvent(string fullPath, long expectedSequence)
        {
            lock (_gate)
            {
                return IsCurrentPathEventNoLock(fullPath, expectedSequence);
            }
        }

        public TResult? InvokeIfCurrentPathEvent<TResult>(string fullPath, long expectedSequence, Func<TResult> action) where TResult : class
        {
            lock (_gate)
            {
                if (!IsCurrentPathEventNoLock(fullPath, expectedSequence))
                {
                    return null;
                }
                return action();
            }
        }

        public void ExecuteLocked(Action<Func<string, long, bool>> action)
        {
            lock (_gate)
            {
                action(IsCurrentPathEventNoLock);
            }
        }

        private bool IsCurrentPathEventNoLock(string fullPath, long expectedSequence)
        {
            if (!_events.TryGetValue(fullPath, out PathEventState state))
            {
                return expectedSequence == 0;
            }
            return !state.IsDeleted && state.LatestSequence == expectedSequence;
        }
    }


    private static string NormalizePath(string path) => Path.GetFullPath(path);


    private bool IsActiveSession(int version, SessionEventState sessionState) => !_isUnloaded && version == _sessionVersion && ReferenceEquals(_sessionEventState, sessionState);


    private bool TryGetTrackedScreenshot(string fullPath, ScreenshotItem item, int version, SessionEventState sessionState, out TrackedScreenshot tracked)
    {
        if (IsActiveSession(version, sessionState)
            && _screenshotDict.TryGetValue(fullPath, out tracked)
            && ReferenceEquals(tracked.Item, item))
        {
            return true;
        }
        tracked = default;
        return false;
    }


    private int BeginNewSession(out CancellationToken cancellationToken, out SessionEventState sessionState)
    {
        ResetSession();
        var cts = new CancellationTokenSource();
        var state = new SessionEventState();
        _sessionCts = cts;
        _sessionEventState = state;
        cancellationToken = cts.Token;
        sessionState = state;
        return _sessionVersion;
    }


    private void ResetSession()
    {
        unchecked
        {
            _sessionVersion++;
        }
        _sessionEventState = null;
        _pendingScanChanges = null;
        var cts = _sessionCts;
        _sessionCts = null;
        if (cts is not null)
        {
            try
            {
                cts.Cancel();
            }
            catch { }
            cts.Dispose();
        }
        foreach (var item in _watchers)
        {
            try
            {
                item.EnableRaisingEvents = false;
                item.Dispose();
            }
            catch { }
        }
        _watchers.Clear();
    }


    private async void Initialize()
    {
        if (_isUnloaded)
        {
            return;
        }
        int version = BeginNewSession(out CancellationToken cancellationToken, out SessionEventState sessionState);
        try
        {
            _folders.Clear();
            _screenshotDict.Clear();
            _screenshotItems = null;
            ScreenshotGroups = null!;

            (string? defaultFolder, string? inGameFolder) = await GetGameScreenshotPathAsync();
            if (!IsActiveSession(version, sessionState) || cancellationToken.IsCancellationRequested)
            {
                return;
            }
            if (defaultFolder is not null)
            {
                string folder = NormalizePath(defaultFolder);
                if (_folders.FirstOrDefault(x => x.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase)) is null)
                {
                    _folders.Add(new(folder) { Default = true });
                }
            }
            if (inGameFolder is not null)
            {
                string folder = NormalizePath(inGameFolder);
                if (_folders.FirstOrDefault(x => x.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase)) is null)
                {
                    _folders.Add(new(folder) { InGame = true });
                }
            }

            string? externalFolder = AppConfig.GetExternalScreenshotFolder(CurrentGameId);
            if (!string.IsNullOrWhiteSpace(externalFolder))
            {
                foreach (var item in externalFolder.Split(';'))
                {
                    string folder = item.Trim();
                    if (Directory.Exists(folder))
                    {
                        folder = NormalizePath(folder);
                        if (_folders.FirstOrDefault(x => x.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase)) is null)
                        {
                            _folders.Add(new(folder));
                        }
                    }
                }
            }

            foreach (string shadeDir in AppConfig.GetService<ShadeService>().GetScreenshotDirectories(CurrentGameBiz))
            {
                if (Directory.Exists(shadeDir))
                {
                    string folder = NormalizePath(shadeDir);
                    if (_folders.FirstOrDefault(x => x.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase)) is null)
                    {
                        _folders.Add(new(folder) { Shade = true });
                    }
                }
            }

            Dictionary<string, PendingScanChange> pendingChanges = new(StringComparer.OrdinalIgnoreCase);
            _pendingScanChanges = pendingChanges;
            foreach (var folderItem in _folders)
            {
                if (TryCreateFileSystemWatcher(folderItem.Folder, version, sessionState, cancellationToken) is FileSystemWatcher watcher)
                {
                    _watchers.Add(watcher);
                }
            }

            List<string> scanFolders = _folders.Select(x => x.Folder).ToList();
            Dictionary<string, ScreenshotItem> scannedItems = await Task.Run(() => ScanFolders(scanFolders, cancellationToken), cancellationToken);
            if (!IsActiveSession(version, sessionState) || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            List<KeyValuePair<string, TrackedScreenshot>> sortedCandidates = BuildSortedInitialCandidates(scannedItems, pendingChanges);
            sessionState.ExecuteLocked(isCurrentPathEvent =>
            {
                _pendingScanChanges = null;
                _screenshotDict.Clear();
                List<ScreenshotItem> items = new(sortedCandidates.Count);
                foreach ((string fullPath, TrackedScreenshot tracked) in sortedCandidates)
                {
                    if (isCurrentPathEvent(fullPath, tracked.EventSequence))
                    {
                        _screenshotDict[fullPath] = tracked;
                        items.Add(tracked.Item);
                    }
                }
                _screenshotItems = new(items);
                var groups = _screenshotItems.GroupBy(x => x.TimeMonthDay).Select(x => new ScreenshotItemGroup(x.Key, x)).ToList();
                ScreenshotGroups = new(groups);
            });
            UpdateSelectCountText();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (IsActiveSession(version, sessionState))
            {
                ResetSession();
            }
            _logger.LogError(ex, "Initialize");
        }
    }


    private static List<KeyValuePair<string, TrackedScreenshot>> BuildSortedInitialCandidates(
        Dictionary<string, ScreenshotItem> scannedItems,
        Dictionary<string, PendingScanChange> pendingChanges)
    {
        List<KeyValuePair<string, TrackedScreenshot>> candidates = new(scannedItems.Count + pendingChanges.Count);
        foreach ((string fullPath, ScreenshotItem item) in scannedItems)
        {
            if (!pendingChanges.ContainsKey(fullPath))
            {
                candidates.Add(new(fullPath, new TrackedScreenshot(item, 0)));
            }
        }
        foreach ((string fullPath, PendingScanChange change) in pendingChanges)
        {
            if (change.Item is not null)
            {
                candidates.Add(new(fullPath, new TrackedScreenshot(change.Item, change.EventSequence)));
            }
        }
        return candidates.OrderByDescending(x => x.Value.Item.CreationTime).ToList();
    }


    private static Dictionary<string, ScreenshotItem> ScanFolders(List<string> folders, CancellationToken cancellationToken)
    {
        Dictionary<string, ScreenshotItem> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in folders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(folder))
            {
                continue;
            }
            string[] files;
            try
            {
                files = Directory.GetFiles(folder);
            }
            catch (DirectoryNotFoundException)
            {
                continue;
            }
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!ScreenshotHelper.IsSupportedExtension(file))
                {
                    continue;
                }
                string fullPath = NormalizePath(file);
                if (seen.ContainsKey(fullPath))
                {
                    continue;
                }
                try
                {
                    seen[fullPath] = new ScreenshotItem(fullPath);
                }
                catch (FileNotFoundException)
                {
                    continue;
                }
                catch (DirectoryNotFoundException)
                {
                    if (!Directory.Exists(folder))
                    {
                        break;
                    }
                    continue;
                }
            }
        }
        return seen;
    }


    private void OnShadeScreenshotDirectoryAdded(object _, ShadeScreenshotDirectoryMessage message)
    {
        if (message.GameBiz == CurrentGameBiz)
        {
            DispatcherQueue.TryEnqueue(Initialize);
        }
    }


    public async Task<(string? BackupFolder, string? ScreenshotFolder)> GetGameScreenshotPathAsync()
    {
        try
        {
            string? backupFolder = null, screenshotFolder = null;
            string? name = ScreenshotFolderResolver.GetExecutableFolderName(GameLauncherService.GetGameExeName(CurrentGameBiz));
            string? relativePath = ScreenshotFolderResolver.GetKnownInGameScreenshotRelativePath(CurrentGameBiz);
            if ((name is null || relativePath is null) && GameId.IsSupportedHoYoPlayGameId(CurrentGameId))
            {
                var config = await _hoyoplayService.GetGameConfigAsync(CurrentGameId);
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
            string? installPath = GameLauncherService.GetGameInstallPath(CurrentGameId);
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


    private FileSystemWatcher? TryCreateFileSystemWatcher(string folder, int version, SessionEventState sessionState, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }
        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(folder);
            watcher.NotifyFilter = NotifyFilters.FileName;
            foreach (var item in ScreenshotHelper.WatcherFilters)
            {
                watcher.Filters.Add(item);
            }
            watcher.Created += (_, e) => OnFileCreated(e, version, sessionState, cancellationToken);
            watcher.Deleted += (_, e) => OnFileDeleted(e, version, sessionState, cancellationToken);
            watcher.Renamed += (_, e) => OnFileRenamed(e, version, sessionState, cancellationToken);
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception ex) when ((ex is ArgumentException or DirectoryNotFoundException or FileNotFoundException) && !Directory.Exists(folder))
        {
            watcher?.Dispose();
            return null;
        }
        catch
        {
            watcher?.Dispose();
            throw;
        }
    }


    private void OnFileCreated(FileSystemEventArgs e, int version, SessionEventState sessionState, CancellationToken cancellationToken)
    {
        try
        {
            if (e.ChangeType != WatcherChangeTypes.Created || cancellationToken.IsCancellationRequested)
            {
                return;
            }
            string fullPath = NormalizePath(e.FullPath);
            if (!ScreenshotHelper.IsSupportedExtension(fullPath))
            {
                return;
            }
            long eventSeq = sessionState.RecordCreated(fullPath);
            _ = HandleFileCreatedAsync(fullPath, version, eventSeq, sessionState, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "File system watcher created event");
        }
    }


    private async Task HandleFileCreatedAsync(string fullPath, int version, long eventSeq, SessionEventState sessionState, CancellationToken cancellationToken)
    {
        try
        {
            if (cancellationToken.IsCancellationRequested || !sessionState.IsCurrentPathEvent(fullPath, eventSeq) || !File.Exists(fullPath))
            {
                return;
            }
            await ScreenshotHelper.WaitForFileReleaseAsync(fullPath, cancellationToken);
            if (cancellationToken.IsCancellationRequested || !sessionState.IsCurrentPathEvent(fullPath, eventSeq) || !File.Exists(fullPath))
            {
                return;
            }
            ScreenshotItem item;
            try
            {
                item = new ScreenshotItem(fullPath);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return;
            }
            if (cancellationToken.IsCancellationRequested || !sessionState.IsCurrentPathEvent(fullPath, eventSeq))
            {
                return;
            }
            DispatcherQueue.TryEnqueue(() => ApplyFileCreatedOnUI(fullPath, item, version, eventSeq, sessionState));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "File system watcher created event");
        }
    }


    private void ApplyFileCreatedOnUI(string fullPath, ScreenshotItem item, int version, long eventSeq, SessionEventState sessionState)
    {
        if (!IsActiveSession(version, sessionState) || !sessionState.IsCurrentPathEvent(fullPath, eventSeq))
        {
            return;
        }
        if (_pendingScanChanges is not null)
        {
            _pendingScanChanges[fullPath] = new PendingScanChange(item, eventSeq);
            return;
        }
        if (_screenshotDict.TryGetValue(fullPath, out TrackedScreenshot existing))
        {
            RemoveScreenshotItemOnUI(fullPath, existing.Item);
        }
        _screenshotDict[fullPath] = new TrackedScreenshot(item, eventSeq);
        ScreenshotGroups ??= new();
        _screenshotItems ??= new();
        _screenshotItems.Insert(0, item);
        if (ScreenshotGroups.FirstOrDefault(x => x.Header == item.TimeMonthDay) is ScreenshotItemGroup group)
        {
            group.Insert(0, item);
        }
        else
        {
            var newGroup = new ScreenshotItemGroup(item.TimeMonthDay, [item]);
            ScreenshotGroups.Insert(0, newGroup);
        }
        UpdateSelectCountText();
    }


    private void OnFileRenamed(RenamedEventArgs e, int version, SessionEventState sessionState, CancellationToken cancellationToken)
    {
        try
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            string? oldPath = ScreenshotHelper.IsSupportedExtension(e.OldFullPath) ? NormalizePath(e.OldFullPath) : null;
            string? newPath = ScreenshotHelper.IsSupportedExtension(e.FullPath) ? NormalizePath(e.FullPath) : null;
            var (deleted, created) = sessionState.RecordRename(oldPath, newPath);
            if (oldPath is not null)
            {
                DispatcherQueue.TryEnqueue(() => ApplyFileDeletedOnUI(oldPath, version, deleted, sessionState));
            }
            if (newPath is not null)
            {
                _ = HandleFileCreatedAsync(newPath, version, created, sessionState, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "File system watcher renamed event");
        }
    }


    private void OnFileDeleted(FileSystemEventArgs e, int version, SessionEventState sessionState, CancellationToken cancellationToken)
    {
        try
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            string fullPath = NormalizePath(e.FullPath);
            long eventSeq = sessionState.RecordDeleted(fullPath);
            DispatcherQueue.TryEnqueue(() => ApplyFileDeletedOnUI(fullPath, version, eventSeq, sessionState));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "File system watcher deleted event");
        }
    }


    private void ApplyFileDeletedOnUI(string fullPath, int version, long eventSeq, SessionEventState sessionState)
    {
        if (!IsActiveSession(version, sessionState))
        {
            return;
        }
        if (_pendingScanChanges is not null)
        {
            if (!_pendingScanChanges.TryGetValue(fullPath, out PendingScanChange pending) || pending.EventSequence < eventSeq)
            {
                _pendingScanChanges[fullPath] = new PendingScanChange(null, eventSeq);
            }
            return;
        }
        if (_screenshotDict.TryGetValue(fullPath, out TrackedScreenshot existing) && existing.EventSequence < eventSeq)
        {
            RemoveScreenshotItemOnUI(fullPath, existing.Item);
            UpdateSelectCountText();
        }
    }


    private void RemoveScreenshotItemOnUI(string fullPath, ScreenshotItem item)
    {
        if (_screenshotDict.TryGetValue(fullPath, out TrackedScreenshot existing) && ReferenceEquals(existing.Item, item))
        {
            _screenshotDict.Remove(fullPath);
        }
        _screenshotItems?.Remove(item);
        if (ScreenshotGroups?.FirstOrDefault(x => x.Header == item.TimeMonthDay) is ScreenshotItemGroup group)
        {
            if (group.Remove(item) && group.Count == 0)
            {
                ScreenshotGroups.Remove(group);
            }
        }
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
                CurrentGameId = this.CurrentGameId,
                XamlRoot = this.XamlRoot,
            };
            await dialog.ShowAsync();
            if (dialog.FolderChanged)
            {
                string folder = string.Join(';', dialog.Folders.Where(x => x.CanRemove).Select(x => x.Folder));
                AppConfig.SetExternalScreenshotFolder(CurrentGameId, folder);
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
            int version = _sessionVersion;
            if (_sessionEventState is not SessionEventState sessionState)
            {
                return;
            }
            if (GridView_Images.SelectionMode is ListViewSelectionMode.Multiple && GridView_Images.SelectedItems.Count > 0)
            {
                var list = GridView_Images.SelectedItems.Cast<ScreenshotItem>().ToList();
                foreach (ScreenshotItem item in list)
                {
                    if (!IsActiveSession(version, sessionState))
                    {
                        return;
                    }
                    await DeleteScreenshotItemAsync(item, version, sessionState);
                }
            }
            else if (sender is FrameworkElement fe && fe.DataContext is ScreenshotItem item)
            {
                await DeleteScreenshotItemAsync(item, version, sessionState);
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


    private async Task DeleteScreenshotItemAsync(ScreenshotItem item, int version, SessionEventState sessionState)
    {
        string fullPath = NormalizePath(item.FilePath);
        if (!TryGetTrackedScreenshot(fullPath, item, version, sessionState, out TrackedScreenshot tracked)
            || !sessionState.IsCurrentPathEvent(fullPath, tracked.EventSequence))
        {
            return;
        }
        if (File.Exists(fullPath))
        {
            var file = await StorageFile.GetFileFromPathAsync(fullPath);
            // Guard against watcher-recorded path changes before DeleteAsync; undelivered OS events remain outside this boundary.
            if (!TryGetTrackedScreenshot(fullPath, item, version, sessionState, out tracked))
            {
                return;
            }
            var deleteAction = sessionState.InvokeIfCurrentPathEvent(fullPath, tracked.EventSequence, () => file.DeleteAsync());
            if (deleteAction is null)
            {
                return;
            }
            await deleteAction;
        }
        if (!IsActiveSession(version, sessionState))
        {
            return;
        }
        RemoveScreenshotItemOnUI(fullPath, item);
        UpdateSelectCountText();
    }


}
