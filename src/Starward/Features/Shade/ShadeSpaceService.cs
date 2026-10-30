using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Shade;

internal sealed partial class ShadeService
{
    public string GetInstallationIntent(string framework, string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        var previous = GetPackages().FirstOrDefault(package => package.Framework == framework);
        if (previous is null) return $"{framework}：首次安装 {version}";
        if (!NuGet.Versioning.NuGetVersion.TryParse(version.TrimStart('v', 'V'), out var incoming)
            || !NuGet.Versioning.NuGetVersion.TryParse(previous.Version.TrimStart('v', 'V'), out var installed))
            return $"{framework}：手动版本 {previous.Version} → {version}（版本标签无法比较）";
        string intent = incoming.CompareTo(installed) switch { > 0 => "升级", 0 => "同版重装", < 0 => "降级" };
        return $"{framework}：{intent} {previous.Version} → {version}";
    }

    public Task<IReadOnlyList<ShadeSpaceEntry>> GetSpaceUsageAsync(CancellationToken token) => Task.Run<IReadOnlyList<ShadeSpaceEntry>>(() =>
    {
        var entries = new List<ShadeSpaceEntry>();
        AddChildren("框架组件", Packages, path => Directory.Exists(path)
            ? ReadPackage(Path.Join(path, "package.json")).DisplayName : Path.GetFileName(path), "移除版本使用安装页入口，保留引用检查");
        foreach (string biz in Children("会话", Path.Join(Root, "runtime")))
        {
            if (Directory.Exists(biz)) AddChildren("会话", biz, path => Path.GetFileName(biz) + " / " + Path.GetFileName(path), "包含历史预设与截图，打开目录检查后管理");
            else entries.Add(MeasureSpace("会话", Path.GetFileName(biz), biz, "会话根中的文件", token: token));
        }
        AddChildren("游戏配置备份", Path.Join(Root, "backups"), Path.GetFileName, "保留游戏 INI 恢复记录");
        AddChildren("用户预设", Path.Join(Root, "presets"), Path.GetFileName, "区服配置与会话回写的预设来源");
        AddChildren("自选 DLL", Path.Join(Root, "reshade"), Path.GetFileName, "可能被区服配置引用");
        AddChildren("导入暂存", Path.Join(Root, "imports"), Path.GetFileName, "可能属于其他窗口正在进行的导入");
        foreach (string path in Children("旧根／恢复暂存", AppConfig.UserDataFolder).Where(path => Directory.Exists(path)
            && (Path.GetFileName(path).StartsWith("Shade-before-restore-", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(path).StartsWith("Shade-restore-", StringComparison.OrdinalIgnoreCase))))
        {
            token.ThrowIfCancellationRequested();
            entries.Add(MeasureSpace("旧根／恢复暂存", Path.GetFileName(path), path, "管理目录完整副本；打开检查后管理", token: token));
        }
        foreach (string path in Children("管理配置", Root).Where(path => !Directory.Exists(path)))
            entries.Add(MeasureSpace("管理配置", Path.GetFileName(path), path, "保留配置原值", token: token));
        if (Directory.Exists(Profiles)) entries.Add(MeasureSpace("管理配置", "profiles", Profiles, "区服引用权威", token: token));
        return entries;

        string[] Children(string category, string root)
        {
            try { return Directory.GetFileSystemEntries(root); }
            catch (DirectoryNotFoundException) { return []; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                entries.Add(new(category, Path.GetFileName(root), root, null, ex.Message));
                return [];
            }
        }
        void AddChildren(string category, string root, Func<string, string?> label, string detail)
        {
            foreach (string path in Children(category, root))
            {
                token.ThrowIfCancellationRequested();
                try { entries.Add(MeasureSpace(category, label(path)!, path, detail, token: token)); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
                {
                    entries.Add(new(category, Path.GetFileName(path), path, null, ex.Message));
                }
            }
        }
    }, token);

    internal static ShadeSpaceEntry MeasureSpace(string category, string name, string path, string detail,
        ShadeSpaceKind kind = ShadeSpaceKind.Directory, bool canClean = false, CancellationToken token = default)
    {
        try
        {
            long bytes = 0;
            foreach (string file in Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories) : [path])
            {
                token.ThrowIfCancellationRequested();
                bytes += new FileInfo(file).Length;
            }
            return new(category, name, path, bytes, detail, kind, canClean);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(category, name, path, null, ex.Message, kind, canClean);
        }
    }
}
