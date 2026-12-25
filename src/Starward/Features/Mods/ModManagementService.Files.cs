using SharpSevenZip;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace Starward.Features.Mods;

public sealed partial class ModManagementService
{
    private void CopyOrExtract(string source, string destination, CancellationToken token)
    {
        if (Directory.Exists(source))
        {
            CopyDirectory(source, destination, token);
            return;
        }
        if (!_settings.ArchiveExtensions.Contains(Path.GetExtension(source), StringComparer.OrdinalIgnoreCase))
            throw new NotSupportedException("请选择文件夹或支持的本地归档：" + string.Join("、", _settings.ArchiveExtensions));
        using var archive = new SharpSevenZipExtractor(source);
        foreach (string name in archive.ArchiveFileNames) _ = ChildPath(destination, name);
        archive.FileExtractionStarted += (_, e) => e.Cancel = token.IsCancellationRequested;
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(destination);
        archive.ExtractArchive(destination);
        token.ThrowIfCancellationRequested();
    }

    private static void CopyDirectory(string source, string destination, CancellationToken token)
    {
        source = ResolveDirectoryPath(source);
        destination = NormalizePath(destination);
        if (IsWithin(destination, source)) throw new IOException("目标目录位于导入源内，请选择独立的源文件夹。");
        Copy(source, destination);

        void Copy(string input, string output)
        {
            token.ThrowIfCancellationRequested();
            EnsureRegularPath(input);
            Directory.CreateDirectory(output);
            foreach (string file in Directory.EnumerateFiles(input))
            {
                token.ThrowIfCancellationRequested();
                EnsureRegularPath(file);
                File.Copy(file, Path.Join(output, Path.GetFileName(file)));
            }
            foreach (string directory in Directory.EnumerateDirectories(input))
                Copy(directory, Path.Join(output, Path.GetFileName(directory)));
        }
    }

    private IEnumerable<string> EnumerateIniFiles(string directory)
    {
        EnsureRegularPath(directory);
        foreach (string file in Directory.EnumerateFiles(directory, "*.ini"))
        {
            EnsureRegularPath(file);
            string name = Path.GetFileName(file);
            if (!IsExcluded(name) && !_settings.ExcludedIniFiles.Contains(name, StringComparer.OrdinalIgnoreCase)) yield return file;
        }
        foreach (string child in Directory.EnumerateDirectories(directory))
        {
            if (IsExcluded(Path.GetFileName(child))) continue;
            foreach (string file in EnumerateIniFiles(child)) yield return file;
        }
    }

    private static void EnsureRegularPath(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("导入内容包含链接，请先准备独立的文件副本：" + path);
    }

    private static string ChildPath(string root, string relative)
    {
        string path = NormalizePath(Path.Combine(root, relative.Replace('\\', '/')));
        if (!IsWithin(path, root)) throw new InvalidDataException("归档条目超出目标目录：" + relative);
        return path;
    }

    // 安装目录与环境身份使用实际目录，避免 junction 的不同路径指向同一份配置。
    internal static string ResolveDirectoryPath(string path)
    {
        var directory = new DirectoryInfo(NormalizePath(path));
        if (!directory.Exists) throw new DirectoryNotFoundException("目录不存在：" + directory.FullName);
        // Windows 盘根不是可供 ResolveLinkTarget 查询的目录项。
        if (directory.Parent is not { } parent) return directory.FullName;
        if (directory.ResolveLinkTarget(returnFinalTarget: true) is { } target)
            return ResolveDirectoryPath(target.FullName);
        return NormalizePath(Path.Combine(ResolveDirectoryPath(parent.FullName), directory.Name));
    }

    private static bool IsWithin(string path, string root) =>
        string.Equals(NormalizePath(path), NormalizePath(root), StringComparison.OrdinalIgnoreCase)
        || NormalizePath(path).StartsWith(Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
