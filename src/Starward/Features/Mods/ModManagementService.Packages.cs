using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Mods;

public sealed partial class ModManagementService
{
    internal Task InstallPackagesAsync(ModInstallation installation, string importerZip, string libraryZip,
        IProgress<string> progress, CancellationToken token) => MutateAsync(installation, async () =>
    {
        var adapter = _settings.GetAdapter(installation.GameBiz);
        string root = Path.Join(Root, "environments", Guid.NewGuid().ToString("N"));
        if (Overlaps(root, installation.InstallPath)) throw new IOException("组件副本不能位于游戏目录内。");
        Directory.CreateDirectory(Root);
        string parent = Path.GetDirectoryName(root)!;
        if (Overlaps(ResolveDirectoryPath(Root), installation.InstallPath))
            throw new IOException("组件存储不能与游戏目录重叠。");
        Directory.CreateDirectory(parent);
        EnsureRegularPath(parent);
        EnsureDestinationAvailable(root);
        progress.Report("组件副本：" + root);
        string importer = Path.Join(root, adapter.Importer);
        using (var zip = ZipFile.OpenRead(importerZip))
        {
            string prefix = PackagePrefix(zip, "d3dx.ini");
            foreach (var entry in zip.Entries)
            {
                token.ThrowIfCancellationRequested();
                if (!entry.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || entry.Name.Length == 0) continue;
                string relative = entry.FullName[prefix.Length..];
                if (Path.IsPathRooted(relative) || relative.Contains(':') || relative.Replace('\\', '/').Split('/').Contains(".."))
                    throw new InvalidDataException("组件路径无效：" + relative);
                string path = ChildPath(importer, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                entry.ExtractToFile(path);
            }
        }
        using (var zip = ZipFile.OpenRead(libraryZip))
        {
            string prefix = PackagePrefix(zip, "d3d11.dll");
            foreach (string name in _settings.RequiredImporterFiles.Where(file => file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
            {
                token.ThrowIfCancellationRequested();
                var entry = zip.GetEntry(prefix + name);
                if (entry is null || entry.Length == 0) throw new InvalidDataException("公共组件包缺少有效文件：" + name);
                entry.ExtractToFile(ChildPath(importer, name));
            }
        }
        Directory.CreateDirectory(Path.Join(importer, _settings.ModsDirectory));
        var environment = InspectImporter(installation, importer, out var version);
        await EnsureStoppedAsync(installation, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        Bind(installation, environment, version);
    }, token);

    private static string PackagePrefix(ZipArchive zip, string marker)
    {
        var entries = zip.Entries.Where(entry => entry.Name.Equals(marker, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if (entries.Length != 1) throw new InvalidDataException("组件包中需要唯一的 " + marker);
        return entries[0].FullName[..^marker.Length];
    }
}
