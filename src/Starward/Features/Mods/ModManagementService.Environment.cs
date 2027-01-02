using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Starward.Features.Mods;

public sealed partial class ModManagementService
{
    private string LauncherRoot(string launcherPath)
    {
        string bin = Path.GetDirectoryName(launcherPath)!;
        if (string.IsNullOrEmpty(_settings.PortableBin)) return bin;
        string? root = Directory.GetParent(bin)?.Parent?.FullName;
        return root is not null && string.Equals(NormalizePath(Path.Join(root, _settings.PortableBin)), bin, StringComparison.OrdinalIgnoreCase)
            ? root : bin;
    }

    public ModEnvironment InspectEnvironment(ModInstallation installation, string launcherPath)
    {
        launcherPath = NormalizePath(launcherPath);
        if (!File.Exists(launcherPath) || !string.Equals(Path.GetFileName(launcherPath), _settings.LauncherExecutable, StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("请选择完整环境中的 " + _settings.LauncherExecutable, launcherPath);
        launcherPath = Path.Join(ResolveDirectoryPath(Path.GetDirectoryName(launcherPath)!), Path.GetFileName(launcherPath));
        string root = LauncherRoot(launcherPath);
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Join(root, _settings.LauncherConfigFile)));
        var adapter = _settings.GetAdapter(installation.GameBiz);
        if (!document.RootElement.TryGetProperty("Importers", out var importers)
            || !importers.TryGetProperty(adapter.Importer, out var package)
            || !package.TryGetProperty("Importer", out var importer))
            throw new InvalidDataException("这份 XXMI 尚未配置 " + adapter.Importer + "，请先配置对应游戏后绑定。");
        string gamePath = ReadImporterPath(importer, "game_folder", adapter.Importer);
        if (!Path.IsPathFullyQualified(gamePath) || !string.Equals(ResolveDirectoryPath(gamePath), installation.InstallPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("XXMI 中的目标游戏目录与当前安装目录不同。请先在这份独立 XXMI 环境中完成配置：" + installation.InstallPath);
        string folder = ReadImporterPath(importer, "importer_folder", adapter.Importer);
        string importerPath = ResolveDirectoryPath(Path.Combine(root, folder));
        if (IsWithin(root, installation.InstallPath) || IsWithin(importerPath, installation.InstallPath))
            throw new InvalidDataException("XXMI 环境及 importer 需要位于游戏目录以外。");
        foreach (string relative in _settings.RequiredLauncherFiles)
        {
            string required = Path.Join(root, relative);
            if (!File.Exists(required)) throw new FileNotFoundException("加载环境的 XXMI 组件尚未准备完整，请通过 XXMI 完成安装。", required);
        }
        return InspectImporter(installation, importerPath, out _, launcherPath);
    }

    private ModEnvironment InspectImporter(ModInstallation installation, string folder, out string? version, string? launcherPath = null)
    {
        var adapter = _settings.GetAdapter(installation.GameBiz);
        string importerPath = launcherPath is null ? ResolveDirectoryPath(folder) : folder;
        version = null;
        if (launcherPath is null)
        {
            if (Overlaps(importerPath, installation.InstallPath) || Overlaps(importerPath, Path.Join(Root, "profiles")))
                throw new InvalidDataException("Importer 不能与游戏目录或 Starward 的 Mod 配置目录重叠。");
            version = ReadImporterVersion(importerPath, adapter.Importer);
        }
        foreach (string relative in _settings.RequiredImporterFiles)
        {
            string required = Path.Join(importerPath, relative.Replace("{importer}", adapter.Importer, StringComparison.Ordinal));
            if (!File.Exists(required)) throw new FileNotFoundException("Importer 缺少组件：" + required, required);
            if (launcherPath is null) EnsureRegularPath(required);
        }
        ValidateIncludeRules(Path.Join(importerPath, "d3dx.ini"));
        string modsPath = Path.Join(importerPath, _settings.ModsDirectory);
        if (!Directory.Exists(modsPath)) throw new DirectoryNotFoundException("加载环境缺少 Mods 目录：" + modsPath);
        if (launcherPath is null) EnsureRegularPath(modsPath);
        modsPath = ResolveDirectoryPath(modsPath);
        if (Overlaps(modsPath, installation.InstallPath))
            throw new InvalidDataException("实际 Mods 目录与游戏安装目录重叠，请在独立环境中使用单独的 Mods 目录：" + modsPath);
        return new(launcherPath, importerPath, modsPath);
    }

    private static string ReadImporterVersion(string importerPath, string importer)
    {
        string core = Path.Join(importerPath, "Core", importer);
        string ini = Path.Join(core, "main.ini");
        if (!File.Exists(ini)) throw new InvalidDataException($"请选择 {importer} 根目录，缺少：{ini}");
        EnsureRegularPath(Path.Join(importerPath, "Core"));
        EnsureRegularPath(core);
        EnsureRegularPath(ini);
        // 上游将小数点后首位作为 minor，剩余数字作为 patch。
        foreach (string line in File.ReadLines(ini))
        {
            var match = Regex.Match(line, @"^\s*global\s+\$version\s*=\s*([0-9]+)\.([0-9])([0-9]*)\s*(?:;.*)?$");
            if (match.Success)
            {
                string patch = match.Groups[3].Value;
                return $"{match.Groups[1].Value}.{match.Groups[2].Value}.{(patch.Length == 0 ? "0" : patch)}";
            }
        }
        throw new InvalidDataException($"无法识别 {importer} 版本：{ini}");
    }

    internal Process StartLauncher(ModInstallation installation, ModEnvironment confirmed)
    {
        if (!_mutation.Wait(0)) throw new InvalidOperationException("正在修改 Mod 或环境，请完成后重试。");
        try
        {
            var current = GetBoundEnvironment(installation);
            if (current != confirmed) throw new InvalidOperationException("绑定环境已改变，请重新确认启动。");
            EnsureRegularPath(current.LauncherPath ?? throw new InvalidOperationException("需要完整 XXMI 环境。"));
            return Process.Start(CreateLaunchStartInfo(installation, current))
                ?? throw new InvalidOperationException("未取得 XXMI 启动进程，请检查加载环境。");
        }
        finally { _mutation.Release(); }
    }

    public ProcessStartInfo GetLaunchStartInfo(ModInstallation installation) =>
        CreateLaunchStartInfo(installation, GetBoundEnvironment(installation));

    private ProcessStartInfo CreateLaunchStartInfo(ModInstallation installation, ModEnvironment current)
    {
        var adapter = _settings.GetAdapter(installation.GameBiz);
        if (current.LauncherPath is null)
            throw new InvalidOperationException("独立 Importer 仅支持 Mod 管理。生成启动参数前请绑定完整 XXMI 环境。");
        var startInfo = new ProcessStartInfo(current.LauncherPath)
        {
            WorkingDirectory = Path.GetDirectoryName(current.LauncherPath)!,
            UseShellExecute = true,
        };
        foreach (string argument in _settings.LaunchArguments)
            startInfo.ArgumentList.Add(argument.Replace("{importer}", adapter.Importer, StringComparison.Ordinal));
        return startInfo;
    }

    public ModEnvironment GetBoundEnvironment(ModInstallation installation) =>
        ValidateEnvironment(installation, GetProfile(installation), out _);

    private ModEnvironment ValidateEnvironment(ModInstallation installation, ModProfile profile, out string? version)
    {
        var bound = RequireEnvironment(profile);
        version = null;
        var current = bound.LauncherPath is null
            ? InspectImporter(installation, bound.ImporterPath, out version)
            : InspectEnvironment(installation, bound.LauncherPath);
        if (!SameEnvironment(current, bound)) throw new InvalidDataException("XXMI 的 importer 路径已改变，请重新绑定并核对当前 Mods 目录。");
        EnsureIndependentEnvironment(installation, current);
        return current;
    }

    private static bool SameEnvironment(ModEnvironment left, ModEnvironment right) =>
        string.Equals(left.LauncherPath, right.LauncherPath, StringComparison.OrdinalIgnoreCase)
        && string.Equals(left.ImporterPath, right.ImporterPath, StringComparison.OrdinalIgnoreCase)
        && string.Equals(left.ModsPath, right.ModsPath, StringComparison.OrdinalIgnoreCase);

    private void EnsureIndependentEnvironment(ModInstallation installation, ModEnvironment environment)
    {
        string[] Paths(ModEnvironment env) => env.LauncherPath is null
            ? [env.ImporterPath, env.ModsPath]
            : [LauncherRoot(env.LauncherPath), env.ImporterPath, env.ModsPath];

        var currentPaths = Paths(environment);
        foreach (string path in ProfileFiles())
        {
            var profile = ReadProfile(path);
            if (SameInstallation(profile.Installation, installation) || profile.Environment is not { } other) continue;
            var otherPaths = Paths(other);
            if (currentPaths.Any(current => otherPaths.Any(otherPath => Overlaps(current, otherPath))))
                throw new InvalidOperationException("该环境或 Mods 目录已用于另一安装目录，请准备独立副本：" + profile.Installation.InstallPath);
        }
    }

    private static string ReadImporterPath(JsonElement importer, string key, string name)
    {
        if (!importer.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidDataException($"XXMI 的 {name} 缺少 {key}，请先完成环境配置。");
        return value.GetString()!;
    }

    private void ValidateIncludeRules(string iniPath)
    {
        string section = "";
        bool includesMods = false;
        bool excludesDisabled = false;
        foreach (string line in File.ReadLines(iniPath))
        {
            string text = line.Trim();
            if (text.StartsWith('[') && text.EndsWith(']')) { section = text[1..^1]; continue; }
            if (!section.Equals("Include", StringComparison.OrdinalIgnoreCase)) continue;
            int separator = text.IndexOf('=');
            if (separator < 0 || text.StartsWith(';')) continue;
            string key = text[..separator].Trim();
            string value = text[(separator + 1)..].Split(';')[0].Trim();
            if (key.Equals("include_recursive", StringComparison.OrdinalIgnoreCase) && value.Equals(_settings.ModsDirectory, StringComparison.OrdinalIgnoreCase)) includesMods = true;
            if (key.Equals("exclude_recursive", StringComparison.OrdinalIgnoreCase) && value.Equals(_settings.ExcludedPrefix + "*", StringComparison.OrdinalIgnoreCase)) excludesDisabled = true;
        }
        if (!includesMods || !excludesDisabled)
            throw new InvalidDataException("d3dx.ini 的 Mods 包含或 DISABLED 排除规则与当前适配不一致，请恢复上游配置后重新绑定。");
    }

    private static bool Overlaps(string left, string right) => IsWithin(left, right) || IsWithin(right, left);
}
