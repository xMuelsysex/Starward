using Vanara.PInvoke;

namespace Starward.GameInstall;

public static class ScreenshotBackup
{
    /// <summary>同名同内容只保存一次，同名不同内容保留两份。</summary>
    public static bool CopyFile(string source, string folder, bool allowHardLink = false)
    {
        string target = Path.Join(folder, Path.GetFileName(source));
        for (int suffix = 1; File.Exists(target) || Directory.Exists(target); suffix++)
        {
            // 指回即将卸载目录的文件链接不能作为独立备份。
            if ((File.GetAttributes(target) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0
                && HasSameContent(source, target))
            {
                return false;
            }
            target = Path.Join(folder, $"{Path.GetFileNameWithoutExtension(source)} ({suffix}){Path.GetExtension(source)}");
        }
        if (!allowHardLink || !Kernel32.CreateHardLink(target, source))
        {
            File.Copy(source, target, overwrite: false);
        }
        return true;
    }


    private static bool HasSameContent(string source, string target)
    {
        using var left = File.OpenRead(source);
        using var right = File.OpenRead(target);
        if (left.Length != right.Length)
        {
            return false;
        }
        Span<byte> first = stackalloc byte[8192];
        Span<byte> second = stackalloc byte[8192];
        int count;
        while ((count = left.Read(first)) != 0)
        {
            right.ReadExactly(second[..count]);
            if (!first[..count].SequenceEqual(second[..count]))
            {
                return false;
            }
        }
        return true;
    }


    internal static int BeforeUninstall(string installPath, string? screenshotPath, string? backupPath, CancellationToken cancellation)
    {
        if (string.IsNullOrWhiteSpace(screenshotPath))
        {
            return 0;
        }
        try
        {
            _ = File.GetAttributes(screenshotPath);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return 0;
        }

        string root = GameDirectory.Resolve(installPath);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        CopyDirectory(new DirectoryInfo(screenshotPath), "");
        return count;

        bool IsInGame(string path) => path.Equals(root, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        void CopyDirectory(DirectoryInfo source, string relative)
        {
            cancellation.ThrowIfCancellationRequested();
            string resolved = GameDirectory.Resolve(source.FullName);
            if (!IsInGame(resolved) || !visited.Add(resolved))
            {
                // 卸载只移除外部目录链接，目标保留在原处。
                return;
            }
            if (resolved.Equals(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Screenshot folder points to the installation root.");
            }
            string? destination = null;
            foreach (FileSystemInfo entry in new DirectoryInfo(resolved).EnumerateFileSystemInfos())
            {
                cancellation.ThrowIfCancellationRequested();
                if (entry is DirectoryInfo child)
                {
                    CopyDirectory(child, Path.Join(relative, child.Name));
                    continue;
                }
                if (destination is null)
                {
                    if (string.IsNullOrWhiteSpace(backupPath))
                    {
                        throw new IOException("Screenshot backup folder is unavailable.");
                    }
                    destination = GameDirectory.Resolve(Path.Join(backupPath, relative));
                    if (IsInGame(destination))
                    {
                        throw new IOException($"Screenshot backup folder must be outside the game directory: {destination}");
                    }
                    Directory.CreateDirectory(destination);
                }
                bool regularFile = !entry.Attributes.HasFlag(FileAttributes.ReparsePoint);
                if (CopyFile(entry.FullName, destination, allowHardLink: regularFile))
                {
                    count++;
                }
            }
        }
    }
}
