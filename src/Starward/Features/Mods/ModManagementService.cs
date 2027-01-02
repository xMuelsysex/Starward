using Starward.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Mods;

public sealed partial class ModManagementService
{
    private readonly ModSettings _settings;
    private readonly Func<ModInstallation, CancellationToken, Task<bool>> _isGameRunning;
    private readonly SemaphoreSlim _mutation = new(1, 1);
    public string Root { get; }

    // 接线时传入现有启动服务的进程判定，管理模块保持单一运行状态来源。
    public ModManagementService(string root, ModSettings settings, Func<ModInstallation, CancellationToken, Task<bool>> isGameRunning)
    {
        Root = NormalizePath(root);
        settings.Validate();
        _settings = settings;
        _isGameRunning = isGameRunning;
    }

    public ModSettings Settings => _settings;

    public ModInstallation GetInstallation(GameBiz biz, string installPath)
    {
        _ = _settings.GetAdapter(biz);
        return new(biz.Value, ResolveDirectoryPath(installPath));
    }

    public ModProfile GetProfile(ModInstallation installation)
    {
        string? path = FindProfilePath(installation);
        return path is null ? new() { Installation = installation } : ReadProfile(path);
    }

    public ModEntry[] GetMods(ModInstallation installation) => GetMods(installation, GetProfile(installation), out _);

    internal ModEntry[] GetMods(ModInstallation installation, ModProfile profile, out string? version)
    {
        var environment = ValidateEnvironment(installation, profile, out version);
        return GetMods(environment);
    }

    private ModEntry[] GetMods(ModEnvironment environment)
    {
        var entries = new List<ModEntry>();
        foreach (string path in Directory.EnumerateDirectories(environment.ModsPath))
        {
            string name = Path.GetFileName(path);
            string id = GetModId(name);
            bool linked = File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
            bool manageable = !linked && id.Length > 0 && !IsExcluded(id);
            entries.Add(new(id, id, path, !IsExcluded(name), manageable,
                linked ? "链接目录：请通过原工具管理。" : manageable
                    ? "目录级启停；子目录和 INI 内的独立开关保持原样。"
                    : "目录名仅含停用标记或重复停用标记，请先在原目录中整理。"));
        }
        foreach (string path in Directory.EnumerateFiles(environment.ModsPath, "*.ini"))
        {
            string name = Path.GetFileName(path);
            if (_settings.ExcludedIniFiles.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
            entries.Add(new(name, name, path, !IsExcluded(name), false, "根目录 INI：请放入独立 Mod 文件夹后管理启停。"));
        }
        var duplicate = entries.GroupBy(entry => entry.Id, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null) throw new IOException("存在启停后同名的 Mod，请在目录中整理后刷新：" + duplicate.Key);
        return entries.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public Task BindEnvironmentAsync(ModInstallation installation, string launcherPath, CancellationToken token) =>
        MutateAsync(installation, () => Bind(installation, InspectEnvironment(installation, launcherPath), token), token);

    public Task BindImporterAsync(ModInstallation installation, string folder, CancellationToken token) =>
        MutateAsync(installation, () => Bind(installation, InspectImporter(installation, folder, out var version), token, version), token);

    private void Bind(ModInstallation installation, ModEnvironment environment, CancellationToken token, string? version = null, bool launchConfirmed = false)
    {
        EnsureIndependentEnvironment(installation, environment);
        var profile = GetProfile(installation);
        if (profile.Environment is { } previous && previous != environment)
        {
            string label = previous.LauncherPath is null ? profile.BoundVersion ?? "Importer" : "XXMI";
            profile.History = [new(previous, $"{label} · {previous.ImporterPath}"),
                .. profile.History.Where(item => item.Environment != environment && item.Environment != previous)];
        }
        profile.BoundVersion = version;
        profile.Environment = environment;
        profile.LaunchConfirmed = launchConfirmed;
        token.ThrowIfCancellationRequested();
        SaveProfile(profile);
    }

    internal Task RestoreEnvironmentAsync(ModInstallation installation, ModEnvironment selected, CancellationToken token) =>
        MutateAsync(installation, () =>
        {
            if (!GetProfile(installation).History.Any(item => item.Environment == selected)) throw new InvalidOperationException("历史绑定已变化，请刷新。");
            string? version = null;
            var current = selected.LauncherPath is null
                ? InspectImporter(installation, selected.ImporterPath, out version)
                : InspectEnvironment(installation, selected.LauncherPath);
            if (!SameEnvironment(current, selected)) throw new InvalidDataException("历史环境路径已变化，请重新绑定。");
            Bind(installation, current, token, version);
        }, token);

    public Task SetEnabledAsync(ModInstallation installation, string id, bool enabled, CancellationToken token) =>
        MutateAsync(installation, () =>
        {
            var entry = GetMods(installation).SingleOrDefault(mod => string.Equals(mod.Id, id, StringComparison.OrdinalIgnoreCase))
                ?? throw new IOException("所选 Mod 目录已改变，请刷新后重新选择：" + id);
            token.ThrowIfCancellationRequested();
            RenameMod(entry, enabled);
        }, token);

    public Task SavePresetAsync(ModInstallation installation, string name, CancellationToken token) =>
        MutateAsync(installation, () =>
        {
            name = name.Trim();
            if (name.Length == 0) throw new ArgumentException("请填写组合预设名称。", nameof(name));
            var profile = GetProfile(installation);
            if (profile.Presets.Any(preset => string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new IOException("组合预设名称已存在，请使用新名称：" + name);
            var enabled = GetMods(installation).Where(mod => mod.CanToggle && mod.Enabled).Select(mod => mod.Id).ToArray();
            profile.Presets = [.. profile.Presets, new(name, enabled)];
            token.ThrowIfCancellationRequested();
            SaveProfile(profile);
        }, token);

    public Task ApplyPresetAsync(ModInstallation installation, string name, CancellationToken token) =>
        MutateAsync(installation, () =>
        {
            var preset = GetProfile(installation).Presets.SingleOrDefault(preset => string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new IOException("所选组合预设已改变，请刷新后重新选择：" + name);
            var mods = GetMods(installation);
            var enabled = preset.EnabledMods.ToHashSet(StringComparer.OrdinalIgnoreCase);
            string[] missing = enabled.Except(mods.Where(mod => mod.CanToggle).Select(mod => mod.Id), StringComparer.OrdinalIgnoreCase).ToArray();
            if (missing.Length > 0) throw new IOException("预设中的 Mod 已缺失或当前为只读，请整理后重新保存：" + string.Join("、", missing));
            var changes = mods.Where(mod => mod.CanToggle && mod.Enabled != enabled.Contains(mod.Id)).ToArray();
            foreach (var mod in changes) EnsureDestinationAvailable(GetTogglePath(mod, !mod.Enabled));
            // 预先检查整个计划；IO 中断时保留磁盘现状，刷新后显示实际已完成的状态。
            token.ThrowIfCancellationRequested();
            foreach (var mod in changes) RenameMod(mod, !mod.Enabled);
        }, token);

    public Task ImportModAsync(ModInstallation installation, string source, IProgress<string> progress, CancellationToken token) =>
        ImportModAsync(installation, source, enabled: true, progress, token);

    internal Task ImportMarketModAsync(ModInstallation installation, string source, IProgress<string> progress, CancellationToken token) =>
        ImportModAsync(installation, source, enabled: false, progress, token);

    private Task ImportModAsync(ModInstallation installation, string source, bool enabled, IProgress<string> progress, CancellationToken token) =>
        MutateAsync(installation, async () =>
        {
            var environment = GetBoundEnvironment(installation);
            string name = Directory.Exists(source) ? Path.GetFileName(NormalizePath(source)) : Path.GetFileNameWithoutExtension(source);
            if (name.Length == 0 || IsExcluded(name)) throw new ArgumentException("导入名称需为启用状态的独立 Mod 目录名。", nameof(source));
            string destination = GetModPath(environment.ModsPath, name, enabled);
            void CheckName()
            {
                if (GetMods(environment).Any(mod => string.Equals(mod.Id, name, StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("已有同名 Mod，原目录保持原样：" + name);
                EnsureDestinationAvailable(GetModPath(environment.ModsPath, name, enabled: true));
                EnsureDestinationAvailable(GetModPath(environment.ModsPath, name, enabled: false));
            }
            CheckName();
            // 在实际 Mods 的同盘外侧暂存，发布前保持加载器扫描目录原样。
            string staging = Path.Join(Path.GetDirectoryName(environment.ModsPath)!, _settings.ImportStagingDirectory, Guid.NewGuid().ToString("N"), name);
            progress.Report("导入暂存目录（失败或取消时保留）：" + staging);
            CopyOrExtract(source, staging, token);
            if (!EnumerateIniFiles(staging).Any()) throw new InvalidDataException("导入内容中没有 Mod INI；暂存内容保留于：" + staging);
            token.ThrowIfCancellationRequested();
            await EnsureStoppedAsync(installation, token).ConfigureAwait(false);
            if (!SameEnvironment(GetBoundEnvironment(installation), environment)) throw new InvalidDataException("加载环境已改变，请重新绑定后导入。暂存目录：" + staging);
            CheckName();
            token.ThrowIfCancellationRequested();
            Directory.Move(staging, destination);
        }, token);

    public Task ImportEnvironmentAsync(ModInstallation installation, string source, IProgress<string> progress, CancellationToken token) =>
        MutateAsync(installation, async () =>
        {
            string destination = Path.Join(Root, "environments", Guid.NewGuid().ToString("N"));
            progress.Report("独立环境导入目录（失败或取消时保留）：" + destination);
            CopyOrExtract(source, destination, token);
            string[] launchers = Directory.GetFiles(destination, _settings.LauncherExecutable, SearchOption.AllDirectories);
            if (launchers.Length != 1) throw new InvalidDataException("完整离线环境需包含唯一的 " + _settings.LauncherExecutable + "；保留目录：" + destination);
            await EnsureStoppedAsync(installation, token).ConfigureAwait(false);
            var environment = InspectEnvironment(installation, launchers[0]);
            if (!IsWithin(environment.ImporterPath, ResolveDirectoryPath(destination)) || !IsWithin(environment.ModsPath, ResolveDirectoryPath(destination)))
                throw new InvalidDataException("离线副本中的 importer 仍引用外部目录。请在保留目录中将 importer 调整至副本内，再绑定环境：" + destination);
            Bind(installation, environment, token);
        }, token);

    private Task MutateAsync(ModInstallation installation, Action change, CancellationToken token) =>
        MutateAsync(installation, () => { change(); return Task.CompletedTask; }, token);

    private async Task MutateAsync(ModInstallation installation, Func<Task> change, CancellationToken token)
    {
        await _mutation.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await EnsureStoppedAsync(installation, token).ConfigureAwait(false);
            await Task.Run(change, token).ConfigureAwait(false);
        }
        finally { _mutation.Release(); }
    }

    private async Task EnsureStoppedAsync(ModInstallation installation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        bool running = await _isGameRunning(installation, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (running)
            throw new InvalidOperationException("请退出当前游戏后再应用 Mod、环境或预设变更。");
    }

    private void RenameMod(ModEntry mod, bool enabled)
    {
        if (!mod.CanToggle) throw new InvalidOperationException(mod.Detail);
        if (mod.Enabled == enabled) return;
        string destination = GetTogglePath(mod, enabled);
        EnsureDestinationAvailable(destination);
        Directory.Move(mod.FullPath, destination);
    }

    private string GetTogglePath(ModEntry mod, bool enabled) => GetModPath(Path.GetDirectoryName(mod.FullPath)!, mod.Id, enabled);
    private string GetModPath(string directory, string name, bool enabled) => Path.Join(directory, enabled ? name : _settings.DisabledPrefix + name);
    private bool IsExcluded(string name) => name.StartsWith(_settings.ExcludedPrefix, StringComparison.OrdinalIgnoreCase);
    private string GetModId(string name) => name.StartsWith(_settings.DisabledPrefix, StringComparison.OrdinalIgnoreCase)
        ? name[_settings.DisabledPrefix.Length..]
        : IsExcluded(name) ? name[_settings.ExcludedPrefix.Length..].TrimStart('_') : name;

    private static ModEnvironment RequireEnvironment(ModProfile profile) => profile.Environment
        ?? throw new InvalidOperationException("请先绑定 Importer 目录或完整 XXMI 环境。");

    private static void EnsureDestinationAvailable(string path)
    {
        if (Directory.Exists(path) || File.Exists(path)) throw new IOException("目标已存在，原内容保持原样：" + path);
    }

    internal static string NormalizePath(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    private static bool SameInstallation(ModInstallation left, ModInstallation right) =>
        left.GameBiz == right.GameBiz && string.Equals(left.InstallPath, right.InstallPath, StringComparison.OrdinalIgnoreCase);

    private IEnumerable<string> ProfileFiles() => Directory.Exists(Path.Join(Root, "profiles"))
        ? Directory.EnumerateFiles(Path.Join(Root, "profiles"), "*.json") : [];
    private static ModProfile ReadProfile(string path) => JsonSerializer.Deserialize(File.ReadAllText(path), ModJsonContext.Default.ModProfile)
        ?? throw new InvalidDataException("Mod 配置为空：" + path);
    private string? FindProfilePath(ModInstallation installation) => ProfileFiles().SingleOrDefault(path => SameInstallation(ReadProfile(path).Installation, installation));

    private void SaveProfile(ModProfile profile)
    {
        string path = FindProfilePath(profile.Installation) ?? Path.Join(Root, "profiles", Guid.NewGuid().ToString("N") + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(profile, ModJsonContext.Default.ModProfile));
        File.Move(temporary, path, overwrite: true);
    }
}
