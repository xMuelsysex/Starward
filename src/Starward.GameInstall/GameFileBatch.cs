using Microsoft.Extensions.Logging;

namespace Starward.GameInstall;

internal sealed class GameFileRollbackException(string directory, List<Exception> failures)
    : IOException($"Game files could not be fully restored. Recovery files retained at {directory}.", new AggregateException(failures))
{
}

/// <summary>在游戏目录所在卷暂存文件。提交前保留原件，失败时按替换顺序回退。</summary>
public sealed class GameFileBatch : IDisposable, IAsyncDisposable
{
    private readonly ILogger _logger;
    private readonly string _root;
    private readonly string _work;
    private readonly List<(string Target, string? Original, string? Staged, bool Directory)> _changes = [];
    private bool _published;
    private bool _committed;
    private bool _disposed;

    public string StagingPath { get; }

    public GameFileBatch(string root, ILogger logger)
    {
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        _logger = logger;
        _work = Path.Join(_root, ".starward-" + Guid.NewGuid().ToString("N"));
        StagingPath = Path.Join(_work, "new");
        Directory.CreateDirectory(StagingPath);
    }

    public static IEnumerable<string> SourceFiles(string root, CancellationToken cancellation = default)
    {
        Helper.EnsureUnlinkedTree(root, cancellation);
        return Directory.EnumerateFiles(root, "*", Helper.InstallFiles);
    }

    public static string FilePath(string root, string relative)
    {
        string fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        string path = Child(fullRoot, relative);
        CheckEntry(path, directory: false);
        for (string? parent = Path.GetDirectoryName(path); parent is not null
            && !parent.Equals(fullRoot, StringComparison.OrdinalIgnoreCase); parent = Path.GetDirectoryName(parent))
        {
            CheckEntry(parent, directory: true);
        }
        return path;
    }

    internal static string Child(string root, string relative)
    {
        string path = Path.GetFullPath(Path.Combine(root, relative));
        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (Path.IsPathRooted(relative) || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            || path.Equals(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Invalid game file path: {relative}");
        return path;
    }

    private static void CheckEntry(string path, bool directory)
    {
        FileAttributes attributes = new FileInfo(path).Attributes;
        if (attributes == (FileAttributes)(-1)) return;
        if (attributes.HasFlag(FileAttributes.ReparsePoint) || attributes.HasFlag(FileAttributes.Directory) != directory)
            throw new IOException($"Unexpected file type or directory link: {path}");
    }

    public void Publish(CancellationToken cancellation, IEnumerable<string>? removed = null)
    {
        if (_published) throw new InvalidOperationException("This batch has already been published.");
        cancellation.ThrowIfCancellationRequested();
        Helper.EnsureUnlinkedTree(StagingPath, cancellation);
        Directory.CreateDirectory(Path.Join(_work, "old"));
        if (removed is not null)
        {
            foreach (string relative in removed)
            {
                cancellation.ThrowIfCancellationRequested();
                Replace(FilePath(_root, relative), null);
            }
        }
        PublishDirectory(StagingPath, _root, cancellation);
        cancellation.ThrowIfCancellationRequested();
        _published = true;
    }

    private void PublishDirectory(string source, string destination, CancellationToken cancellation)
    {
        foreach (var item in new DirectoryInfo(source).GetFileSystemInfos())
        {
            cancellation.ThrowIfCancellationRequested();
            string target = Path.Join(destination, item.Name);
            if (target.Equals(_work, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Cannot publish into the staging directory.");
            CheckEntry(target, item is DirectoryInfo);
            if (item is DirectoryInfo)
            {
                if (!Directory.Exists(target))
                {
                    Directory.CreateDirectory(target);
                    _changes.Add((target, null, null, true));
                }
                PublishDirectory(item.FullName, target, cancellation);
            }
            else
            {
                Replace(target, item.FullName);
            }
        }
    }

    private void Replace(string target, string? staged)
    {
        string? original = null;
        if (File.Exists(target))
        {
            // 即使进程异常退出，保留下来的原件也能按相对路径辨认。
            original = Path.Join(_work, "old", Path.GetRelativePath(_root, target));
            Directory.CreateDirectory(Path.GetDirectoryName(original)!);
            File.Move(target, original);
        }
        _changes.Add((target, original, null, false));
        if (staged is not null)
        {
            File.Move(staged, target);
            _changes[^1] = (target, original, staged, false);
        }
    }

    public void Commit()
    {
        if (!_published) throw new InvalidOperationException("No files have been published.");
        _committed = true;
    }

    public ValueTask DisposeAsync() => new(Task.Run(Dispose));

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        List<Exception>? failures = null;
        if (!_committed)
        {
            for (int index = _changes.Count - 1; index >= 0; index--)
            {
                var (target, original, staged, directory) = _changes[index];
                try
                {
                    if (directory)
                    {
                        if (Directory.Exists(target)) Directory.Delete(target, recursive: false);
                        continue;
                    }
                    if (staged is not null && File.Exists(target)) File.Move(target, staged);
                    if (original is not null) File.Move(original, target);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    (failures ??= []).Add(ex);
                    _logger.LogError(ex, "Cannot restore {Target} from {Original}. Retaining {Work}", target, original, _work);
                }
            }
        }
        if (failures is not null) throw new GameFileRollbackException(_work, failures);
        try { Directory.Delete(_work, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Cannot clean up staging directory {Work}", _work);
        }
    }
}
