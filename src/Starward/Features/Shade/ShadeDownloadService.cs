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
                var record = ReadTransfer(name);
                string partial = Path.Join(DownloadsFolder, name + ".part");
                bool completed = IsTransferComplete(name, record);
                bool active = _activeTransfers.TryGetValue(name, out var transfer);
                long received = File.Exists(partial) ? new FileInfo(partial).Length : completed ? record.CompletedLength!.Value : 0;
                string status = transfer?.Stopping == true ? "正在停止并清理" : active ? "正在下载" : completed ? "已完成（可复用）" : "已暂停／待继续";
                return new ShadeDownloadTask(name, received, status, active, completed);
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
        lock (_transferLock)
        {
            if (_activeTransfers.TryGetValue(name, out active!))
            {
                if (active.Stopping) throw new InvalidOperationException("该任务已经在停止，请等待清理完成。");
                active.Stopping = true;
                active.Cancellation.Cancel();
            }
            else
            {
                active = new(CancellationToken.None) { Stopping = true };
                active.Released.SetResult();
                _activeTransfers.Add(name, active);
            }
        }
        DownloadTasksChanged?.Invoke(this, EventArgs.Empty);
        await active.Released.Task;
        try
        {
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

    private bool IsTransferComplete(string name, ShadeTransfer record) => record.CompletedLength is long size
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
