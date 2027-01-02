using System.Security.Cryptography;
using System.Text;

namespace Starward.GameInstall;

public static class GameDirectory
{
    public static string Resolve(string path) =>
        ResolveDirectory(new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))), new(StringComparer.OrdinalIgnoreCase));

    private static string ResolveDirectory(DirectoryInfo directory, HashSet<string> links)
    {
        if (directory.Parent is not { } parent)
        {
            return directory.FullName;
        }
        string path = Path.Combine(ResolveDirectory(parent, links), directory.Name);
        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // 目标目录允许尚未创建，先解析已有的父目录。
            return path;
        }
        if (!attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return path;
        }
        if (!links.Add(path))
        {
            throw new IOException($"Circular directory link: {path}");
        }
        var target = Directory.ResolveLinkTarget(path, returnFinalTarget: true) as DirectoryInfo
            ?? throw new IOException($"Cannot resolve directory: {path}");
        string resolved = ResolveDirectory(target, links);
        links.Remove(path);
        return resolved;
    }


    public static Func<string, bool> CreateFileMatcher(string path)
    {
        static string Prefix(string root) => Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        string original = Prefix(Path.GetFullPath(path));
        string resolved = Prefix(Resolve(path));
        return file =>
        {
            string fullPath = Path.GetFullPath(file);
            return fullPath.StartsWith(original, StringComparison.OrdinalIgnoreCase)
                || fullPath.StartsWith(resolved, StringComparison.OrdinalIgnoreCase);
        };
    }


    // RPC 与桌面端各有自己的生命周期。只按命名对象存活期占用，不获取线程所有权。
    private static Mutex Claim(string key, string name)
    {
        var handle = new Mutex(false, $@"Local\Starward.Game.{name}.{key}", out bool created);
        if (created) return handle;
        handle.Dispose();
        throw new InvalidOperationException("The game directory is already in use by another Starward operation.");
    }

    private static string Key(string path) =>
        Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(Resolve(path).ToUpperInvariant())));

    public static LaunchScope BeginLaunch(string path) => new(Key(path));

    public sealed class LaunchScope : IDisposable
    {
        private readonly string _key;
        private Mutex _handle;

        internal LaunchScope(string key)
        {
            _key = key;
            _handle = Claim(key, "Launch");
        }

        // 外部 Starward 接管启动，父进程等待游戏期间仍需排斥目录写入。
        public void HandOff()
        {
            var pending = Claim(_key, "Handoff");
            _handle.Dispose();
            _handle = pending;
        }

        public void Dispose() => _handle.Dispose();
    }

    public static IDisposable BeginWrite(string path, bool allowLaunch = false)
    {
        string key = Key(path);
        IDisposable scope = Claim(key, "Write");
        if (allowLaunch) return scope;
        try
        {
            scope = new WriteScope(scope, Claim(key, "Launch"));
            return new WriteScope(scope, Claim(key, "Handoff"));
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    private sealed class WriteScope(IDisposable write, IDisposable launch) : IDisposable
    {
        public void Dispose()
        {
            launch.Dispose();
            write.Dispose();
        }
    }
}
