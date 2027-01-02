using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Shade;

internal sealed partial class ShadeNetworkService
{
    private string DownloadsFolder => Path.Join(storage.Root, "downloads");
    private readonly object _transferLock = new();
    private readonly Dictionary<string, ActiveTransfer> _activeTransfers = new(StringComparer.OrdinalIgnoreCase);
    public event EventHandler? DownloadTasksChanged;
    private int _downloadUsers;

    // Keep downloads alive across the gap between transfer completion and import/extraction.
    public IDisposable UseDownloads()
    {
        lock (_transferLock) _downloadUsers++;
        return new DownloadUse(this);
    }

    private sealed class DownloadUse(ShadeNetworkService owner) : IDisposable
    {
        public void Dispose() { lock (owner._transferLock) owner._downloadUsers--; }
    }

    private sealed class ActiveTransfer(CancellationToken token) : IDisposable
    {
        public CancellationTokenSource Cancellation { get; } = CancellationTokenSource.CreateLinkedTokenSource(token);
        public TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Stopping { get; set; }
        public void Dispose() => Cancellation.Dispose();
    }

    public async Task<string> DownloadAsync(string url, string name, IProgress<ShadeProgress> progress, CancellationToken token)
    {
        ValidateTransferName(name);
        ActiveTransfer active;
        lock (_transferLock)
        {
            if (_activeTransfers.ContainsKey(name)) throw new InvalidOperationException("该下载任务正在处理，请先暂停或等待完成：" + name);
            active = new(token);
            _activeTransfers.Add(name, active);
        }
        try { return await DownloadCoreAsync(url, name, progress, active.Cancellation.Token); }
        catch (OperationCanceledException ex) when (active.Cancellation.IsCancellationRequested && !token.IsCancellationRequested)
        {
            throw new ShadeDownloadInterruptedException("下载已暂停或停止；已发布版本保留。", ex);
        }
        finally
        {
            lock (_transferLock)
            {
                if (!active.Stopping)
                {
                    _activeTransfers.Remove(name);
                    active.Dispose();
                }
                active.Released.SetResult();
            }
            DownloadTasksChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public IReadOnlyList<ShadeDownloadTask> GetDownloadTasks()
    {
        lock (_transferLock)
        {
            if (!Directory.Exists(DownloadsFolder)) return [];
            return Directory.EnumerateFiles(DownloadsFolder, "*.json", SearchOption.TopDirectoryOnly).Select(path =>
            {
                string name = Path.GetFileNameWithoutExtension(path);
                bool active = _activeTransfers.TryGetValue(name, out var transfer);
                try
                {
                    var record = ReadTransfer(name);
                    string partial = Path.Join(DownloadsFolder, name + ".part");
                    bool completed = IsTransferComplete(name, record);
                    long received = File.Exists(partial) ? new FileInfo(partial).Length : completed ? record.CompletedLength!.Value : 0;
                    string status = transfer?.Stopping == true ? "正在停止并清理" : active ? "正在下载" : completed ? "已完成（可复用）" : "已暂停／待继续";
                    return new ShadeDownloadTask(name, received, status, active, completed);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
                {
                    return new ShadeDownloadTask(name, null, ex.Message, active, false);
                }
            }).OrderBy(task => task.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    public Task<string> ResumeDownloadAsync(string name, IProgress<ShadeProgress> progress, CancellationToken token)
    {
        ValidateTransferName(name);
        lock (_transferLock) return DownloadAsync(ReadTransfer(name).Url, name, progress, token);
    }

    public void PauseDownload(string name)
    {
        ValidateTransferName(name);
        lock (_transferLock)
        {
            if (!_activeTransfers.TryGetValue(name, out var active) || active.Stopping)
                throw new InvalidOperationException("该任务当前没有可暂停的传输，请刷新任务列表。");
            active.Cancellation.Cancel();
        }
    }

    public async Task StopDownloadAsync(string name)
    {
        ValidateTransferName(name);
        ActiveTransfer active;
        bool cancelNeeded = false;
        lock (_transferLock)
        {
            if (_activeTransfers.TryGetValue(name, out active!))
            {
                if (active.Stopping) throw new InvalidOperationException("该任务已经在停止，请等待清理完成。");
                active.Stopping = true;
                cancelNeeded = true;
            }
            else
            {
                active = new(CancellationToken.None) { Stopping = true };
                active.Released.SetResult();
                _activeTransfers.Add(name, active);
            }
        }
        try
        {
            if (cancelNeeded)
            {
                active.Cancellation.Cancel();
            }
            DownloadTasksChanged?.Invoke(this, EventArgs.Empty);
            await active.Released.Task;
            lock (_transferLock)
            {
                // A published file may already be in use by an installer; retain its handoff.
                var record = ReadTransfer(name);
                if (IsTransferComplete(name, record))
                    throw new InvalidOperationException("任务文件已完成并保留，可能正在交给安装流程；请通过原安装或 DLL 提取入口应用。");
                foreach (string file in TransferFiles(name)) if (File.Exists(file)) File.Delete(file);
            }
        }
        finally
        {
            lock (_transferLock)
            {
                _activeTransfers.Remove(name);
                active.Dispose();
            }
            DownloadTasksChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public IReadOnlyList<ShadeSpaceEntry> GetDownloadSpace(CancellationToken token = default)
    {
        lock (_transferLock)
        {
            string[] paths;
            try { paths = Directory.GetFileSystemEntries(DownloadsFolder); }
            catch (DirectoryNotFoundException) { return []; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [new("下载", "downloads", DownloadsFolder, null, ex.Message)];
            }
            var entries = new List<ShadeSpaceEntry>();
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string metadata in paths.Where(path => path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && !Directory.Exists(path)))
            {
                token.ThrowIfCancellationRequested();
                string name = Path.GetFileNameWithoutExtension(metadata);
                string[] files = TransferFiles(name).ToArray();
                known.UnionWith(files);
                try
                {
                    var record = ReadTransfer(name);
                    string state = _activeTransfers.ContainsKey(name) ? "传输中" : IsTransferComplete(name, record) ? "已完成，可复用" : "未完成，可续传";
                    entries.Add(new("下载", name, metadata, files.Where(File.Exists).Sum(file => new FileInfo(file).Length),
                        state, ShadeSpaceKind.DownloadTask, true));
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
                {
                    entries.Add(new("下载", name, metadata, null, ex.Message, ShadeSpaceKind.DownloadTask, true));
                }
            }
            foreach (string folder in paths.Where(Directory.Exists))
                entries.Add(ShadeService.MeasureSpace("下载", Path.GetFileName(folder), folder, "换地址保留的缓存", ShadeSpaceKind.RetainedDownload, true, token));
            foreach (string file in paths.Where(file => !Directory.Exists(file) && !known.Contains(file)))
                entries.Add(ShadeService.MeasureSpace("下载", Path.GetFileName(file), file, "未关联记录的缓存文件", ShadeSpaceKind.OrphanDownload, true, token));
            return entries;
        }
    }

    public Task CleanDownloadCacheAsync(ShadeSpaceEntry selected, CancellationToken token) => Task.Run(() =>
    {
        try
        {
            lock (_transferLock)
            {
                if (_activeTransfers.Count > 0 || _downloadUsers > 0)
                    throw new InvalidOperationException("下载或安装交接仍在使用缓存，请完成／取消操作后再清理。");
                var entry = GetDownloadSpace(token).SingleOrDefault(item => item.Path.Equals(selected.Path, StringComparison.OrdinalIgnoreCase) && item.Kind == selected.Kind)
                    ?? throw new InvalidOperationException("所选下载缓存已变化或移除，请重新统计分类空间。");
                token.ThrowIfCancellationRequested();
                if (entry.Kind == ShadeSpaceKind.DownloadTask)
                    foreach (string file in TransferFiles(entry.Name))
                    {
                        token.ThrowIfCancellationRequested();
                        if (File.Exists(file)) File.Delete(file);
                    }
                else if (entry.Kind == ShadeSpaceKind.RetainedDownload) Directory.Delete(entry.Path, recursive: true);
                else File.Delete(entry.Path);
            }
        }
        finally { DownloadTasksChanged?.Invoke(this, EventArgs.Empty); }
    }, token);

    private bool IsTransferComplete(string name, ShadeTransfer record) => record.CompletedLength is long size && size > 0
        && File.Exists(Path.Join(DownloadsFolder, name)) && new FileInfo(Path.Join(DownloadsFolder, name)).Length == size;

    private ShadeTransfer ReadTransfer(string name)
    {
        lock (_transferLock)
            return JsonSerializer.Deserialize(File.ReadAllText(Path.Join(DownloadsFolder, name + ".json")), ShadeJsonContext.Default.ShadeTransfer)
                ?? throw new InvalidDataException("下载记录为空：" + name);
    }

    private void SaveTransfer(string name, ShadeTransfer record)
    {
        lock (_transferLock)
        {
            string metadata = Path.Join(DownloadsFolder, name + ".json");
            string temporary = metadata + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(record, ShadeJsonContext.Default.ShadeTransfer));
            File.Move(temporary, metadata, overwrite: true);
        }
        DownloadTasksChanged?.Invoke(this, EventArgs.Empty);
    }

    private IEnumerable<string> TransferFiles(string name) => new[] { name, name + ".part", name + ".part.headers", name + ".part.head", name + ".json.tmp", name + ".json" }
        .Select(file => Path.Join(DownloadsFolder, file));

    private static void ValidateTransferName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || Path.GetFileName(name) != name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidDataException("下载任务名称需为单个文件名。");
    }
}
