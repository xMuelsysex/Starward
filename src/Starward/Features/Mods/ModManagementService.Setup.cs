using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Mods;

public sealed partial class ModManagementService
{
    internal async Task<ModEnvironment> SetupLauncherAsync(ModInstallation target, ModEnvironment? previous,
        ModMarketService downloads, Action checkTarget, Action<string> status, CancellationToken token)
    {
        if (previous?.LauncherPath is not null) throw new InvalidOperationException("已绑定完整环境，请先核对绑定。");
        status("正在准备 XXMI…");
        string launcher = await Task.Run(() => PreparePortableAsync(target, downloads, token), token);
        string root = LauncherRoot(launcher);
        await EnsureStoppedAsync(target, token);
        checkTarget();
        CheckBinding();
        using var setup = Process.Start(new ProcessStartInfo(launcher)
        {
            WorkingDirectory = Path.GetDirectoryName(launcher)!,
            UseShellExecute = true,
        }) ?? throw new InvalidOperationException("无法打开 XXMI 安装窗口：" + launcher);
        // 上游退出时保存配置；等待期间不占用其他游戏的管理锁。
        status("请在 XXMI 安装后关闭窗口");
        await setup.WaitForExitAsync(token);
        status("正在绑定环境…");
        checkTarget();
        if (setup.ExitCode != 0) throw new InvalidOperationException($"XXMI 退出码 {setup.ExitCode}，请检查 VC++ x64 运行库和日志：{root}");
        ModEnvironment? ready = null;
        await MutateAsync(target, async () =>
        {
            CheckBinding();
            if (!File.Exists(Path.Join(root, _settings.GetAdapter(target.GameBiz).Importer, "d3dx.ini")))
                throw new InvalidDataException("未完成安装，原绑定不变。可重新配置，或打开此启动器完成安装后在工作区绑定：" + launcher);
            var current = InspectEnvironment(target, launcher);
            if (!IsWithin(current.ImporterPath, root) || !IsWithin(current.ModsPath, current.ImporterPath))
                throw new InvalidDataException("首次配置不能引用外部目录：" + root);
            if (previous is not null)
            {
                if (GetBoundEnvironment(target) != previous || Overlaps(previous.ModsPath, root))
                    throw new InvalidOperationException("原 Mods 路径已变化或与新环境重叠。");
                EnsureRegularPath(Path.Join(current.ImporterPath, _settings.ModsDirectory));
                foreach (string entry in Directory.EnumerateFileSystemEntries(previous.ModsPath))
                    EnsureDestinationAvailable(Path.Join(current.ModsPath, Path.GetFileName(entry)));
                CopyDirectory(previous.ModsPath, current.ModsPath, token);
            }
            await EnsureStoppedAsync(target, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            Bind(target, current);
            ready = current;
        }, token);
        return ready!;

        void CheckBinding()
        {
            token.ThrowIfCancellationRequested();
            if (GetProfile(target).Environment != previous) throw new InvalidOperationException("绑定已变化，请重新确认。");
        }
    }

    private async Task<string> PreparePortableAsync(ModInstallation target, ModMarketService downloads, CancellationToken token)
    {
        await EnsureStoppedAsync(target, token).ConfigureAwait(false);
        string importer = _settings.GetAdapter(target.GameBiz).Importer;
        if (string.IsNullOrWhiteSpace(_settings.PortableBin) || _settings.PortableSha256?.Length != 64)
            throw new InvalidDataException("缺少 XXMI 便携版路径或发布摘要，请更新 Mod 参数文件。");
        if (Overlaps(Root, target.InstallPath)) throw new IOException("Mod 存储不能与游戏目录重叠。");
        Directory.CreateDirectory(Root);
        string storage = ResolveDirectoryPath(Root);
        if (Overlaps(storage, target.InstallPath) || storage.Contains('{') || storage.Contains('}'))
            throw new IOException("请使用游戏目录外且不含花括号的 Mod 存储路径。");
        string parent = Path.Join(storage, "environments");
        Directory.CreateDirectory(parent);
        EnsureRegularPath(parent);
        string destination = Path.Join(parent, Guid.NewGuid().ToString("N"));
        EnsureDestinationAvailable(destination);
        Directory.CreateDirectory(destination);
        // 对同一独占流校验并解压，不能使用仅按大小检查的市场缓存。
        await using var file = new FileStream(Path.Join(destination, "portable.partial"), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        await downloads.DownloadPortableAsync(file, token).ConfigureAwait(false);
        file.Position = 0;
        byte[] digest = await SHA256.HashDataAsync(file, token).ConfigureAwait(false);
        if (!Convert.ToHexString(digest).Equals(_settings.PortableSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("XXMI 便携包与官方发布摘要不符，已停止安装。");
        file.Position = 0;
        using var zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
        foreach (var entry in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            string path = ChildPath(destination, entry.FullName);
            if (entry.Name.Length == 0) Directory.CreateDirectory(path);
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                entry.ExtractToFile(path);
            }
        }
        var launchers = Directory.EnumerateFiles(destination, _settings.LauncherExecutable, SearchOption.AllDirectories).Take(2).ToArray();
        if (launchers.Length != 1) throw new InvalidDataException("便携包需要唯一的启动器：" + destination);
        string launcher = launchers[0];
        string root = LauncherRoot(launcher);
        if (!IsWithin(root, destination) || root == Path.GetDirectoryName(launcher))
            throw new InvalidDataException("官方便携包目录布局已改变：" + destination);
        var seed = new JsonObject
        {
            ["Launcher"] = new JsonObject { ["active_importer"] = importer, ["enabled_importers"] = new JsonArray(JsonValue.Create(importer)) },
            ["Importers"] = new JsonObject
            {
                [importer] = new JsonObject
                {
                    ["Importer"] = new JsonObject { ["game_folder"] = target.InstallPath, ["importer_folder"] = importer + "/" },
                },
            },
        };
        using var config = new FileStream(ChildPath(root, _settings.LauncherConfigFile), FileMode.CreateNew, FileAccess.Write);
        using var writer = new System.Text.Json.Utf8JsonWriter(config);
        seed.WriteTo(writer);
        return launcher;
    }
}
