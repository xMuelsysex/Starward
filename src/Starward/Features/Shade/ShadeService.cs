using CommunityToolkit.Mvvm.Messaging;
using Starward.Core;
using Starward.Features.GameLauncher;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;

namespace Starward.Features.Shade;

internal sealed partial class ShadeService
{
    public string Root => Path.Join(AppConfig.UserDataFolder, "Shade");
    private string Packages => Path.Join(Root, "packages");
    private string Profiles => Path.Join(Root, "profiles");
    private static readonly object ProfileLock = new();

    public IReadOnlyList<ShadePackage> GetPackages()
    {
        if (!Directory.Exists(Packages)) return [];
        return Directory.EnumerateDirectories(Packages)
                        .Select(folder => Path.Join(folder, "package.json")).Where(File.Exists)
                        .Select(path => ReadPackage(path))
                        .OrderByDescending(package => package.ImportedAt).ToArray();
    }

    public ShadeProfile GetProfile(GameBiz biz)
    {
        lock (ProfileLock)
        {
            string path = ProfilePath(biz);
            return File.Exists(path) ? Read(path, ShadeJsonContext.Default.ShadeProfile) : new();
        }
    }

    public IReadOnlyList<ShadePluginBinding> GetPluginBindings(GameBiz currentBiz, string? currentDirectory, bool includeSavedBindings)
    {
        lock (ProfileLock)
        {
            var bindings = new List<ShadePluginBinding>();
            if (!string.IsNullOrWhiteSpace(currentDirectory)) bindings.Add(new(currentBiz, currentDirectory));
            if (includeSavedBindings && Directory.Exists(Profiles))
            {
                foreach (string path in Directory.EnumerateFiles(Profiles, "*.json").Order(StringComparer.OrdinalIgnoreCase))
                {
                    GameBiz biz = Path.GetFileNameWithoutExtension(path);
                    if (biz == currentBiz) continue;
                    var profile = Read(path, ShadeJsonContext.Default.ShadeProfile);
                    if (!string.IsNullOrWhiteSpace(profile.PluginDirectory)) bindings.Add(new(biz, profile.PluginDirectory));
                }
            }
            return bindings;
        }
    }

    public ShadeProfile SaveProfile(GameBiz biz, ShadeProfile profile)
    {
        lock (ProfileLock)
        {
            if (GetProfile(biz).Revision != profile.Revision)
                throw new InvalidOperationException("区服配置已被启动流程或其他页面更新，请重新载入后保存。");
            if (!ShadeSettings.Current.Supports(biz)) throw new NotSupportedException($"{biz} 尚未配置着色器支持。");
            var package = profile.PackageId is null ? null : GetPackage(profile.PackageId);
            if (profile.Enabled && profile.LaunchMode != ShadeLaunchMode.PhotographyOnly)
            {
                if (package is null) throw new InvalidOperationException("请选择已安装的着色器组件。");
                ValidateRuntime(PackagePath(package.Id));
                if (string.IsNullOrWhiteSpace(profile.Preset)) throw new InvalidOperationException("请选择预设。");
                _ = PresetPath(biz, package, profile.Preset);
                _ = GetReShadeDllPath(package, profile.ReShadeDll);
            }
            ValidateLaunchOptions(biz, profile);
            var saved = profile with { Revision = Guid.NewGuid().ToString("N") };
            Directory.CreateDirectory(Profiles);
            Write(ProfilePath(biz), saved, ShadeJsonContext.Default.ShadeProfile);
            return saved;
        }
    }

    public bool IsEnabled(GameBiz biz) => ShadeSettings.Current.Supports(biz) && GetProfile(biz).Enabled;

    public Task<ShadePackage> ImportPackageAsync(string zipPath, string version, string framework = "HoYoShade",
        ShadePresetPolicy policy = ShadePresetPolicy.Versioned,
        System.Threading.CancellationToken cancellationToken = default, string? source = null) => Task.Run(() =>
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        var package = new ShadePackage
        {
            Id = Guid.NewGuid().ToString("N"), Version = version.Trim(),
            Source = source ?? Path.GetFileName(zipPath), ImportedAt = DateTimeOffset.Now, Framework = framework, SchemaVersion = 2,
        };
        string staging = Path.Join(Root, "imports", package.Id);
        Directory.CreateDirectory(staging);
        ExtractZip(zipPath, staging, cancellationToken);
        NormalizeArchiveRoot(staging);
        ValidateRuntime(staging);
        var previous = GetPackages().FirstOrDefault(item => item.Framework == framework);
        ApplyPresetPolicy(staging, package, previous, policy);
        package.Components.Add(new ShadeComponent { Id = framework, Kind = "Framework", Version = package.Version,
            Source = package.Source, Files = Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(staging, file)).ToArray() });
        Write(Path.Join(staging, "package.json"), package, ShadeJsonContext.Default.ShadePackage);
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(Packages);
        Directory.Move(staging, PackagePath(package.Id));
        return package;
    }, cancellationToken);

    public IReadOnlyList<ShadePreset> GetPresets(GameBiz biz, ShadePackage package)
    {
        string packaged = Path.Join(PackagePath(package.Id), "Presets");
        string custom = Path.Join(Root, "presets", biz);
        return ListIni(packaged).Select(path => new ShadePreset("package/" + Path.GetRelativePath(packaged, path),
                         $"{package.Framework} {package.Version} · {ReadablePresetPath(Path.GetRelativePath(packaged, path))}"))
                     .Concat(ListIni(custom).Select(path => new ShadePreset("user/" + Path.GetRelativePath(custom, path),
                         "用户 · " + ReadablePresetPath(Path.GetRelativePath(custom, path)))))
                     .Concat(GetSessions(biz).SelectMany(session => ListIni(Path.Join(session.Runtime, "Presets"))
                         .Select(path => new ShadePreset("session/" + Path.GetRelativePath(Path.Join(Root, "runtime", biz), path),
                             $"历史会话 · {session.CreatedAt.LocalDateTime:yyyy-MM-dd HH:mm:ss} · {ReadablePresetPath(Path.GetFileName(session.Runtime))} · {Path.GetRelativePath(Path.Join(session.Runtime, "Presets"), path)}"))))
                     .OrderBy(preset => preset.DisplayName).ToArray();
    }

    private static string ReadablePresetPath(string relative) => string.Join(Path.DirectorySeparatorChar,
        relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar })
            .Select(part => Guid.TryParseExact(part, "N", out _) ? "副本 " + part[..8] : part));

    public Task<ShadePreset> ImportPresetAsync(GameBiz biz, string path) => Task.Run(() =>
    {
        string folder = Path.Join(Root, "presets", biz, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string target = Path.Join(folder, Path.GetFileName(path));
        File.Copy(path, target);
        return new ShadePreset("user/" + Path.GetRelativePath(Path.Join(Root, "presets", biz), target));
    });

    public Task<string> ImportReShadeAsync(string path) => Task.Run(() =>
    {
        string relative = Path.Join("reshade", Guid.NewGuid().ToString("N"), "ReShade64.dll");
        string target = Child(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(path, target);
        return relative;
    });

    public string GetPresetPath(GameBiz biz, ShadePackage package, ShadePreset preset) => PresetPath(biz, package, preset.RelativePath);

    public string GetInjectionCommand(GameBiz biz, ShadePackage package, ShadeLaunchMode mode, string? customProcess)
    {
        string injector = Path.GetFullPath(Path.Join(PackagePath(package.Id), "inject.exe"));
        if (!File.Exists(injector)) throw new FileNotFoundException("所选框架缺少 inject.exe。", injector);
        string target;
        if (mode == ShadeLaunchMode.CustomProcess)
        {
            ValidateCustomProcess(customProcess);
            target = customProcess!;
        }
        else target = GameLauncherService.GetGameExeName(biz) ?? throw new NotSupportedException("当前区服尚未配置目标进程名。");
        return $"\"{injector}\" \"{target}\"";
    }

    public string GetReShadeDllPath(ShadePackage package, string? relativePath)
    {
        string path = relativePath is null ? Child(PackagePath(package.Id), "ReShade64.dll") : Child(Root, relativePath);
        if (!File.Exists(path)) throw new FileNotFoundException("选择的 ReShade DLL 不存在。", path);
        return path;
    }

    public async Task<ShadePreset> CreateEditablePresetAsync(GameBiz biz, ShadePackage package, ShadePreset preset)
    {
        return preset.RelativePath.StartsWith("user/", StringComparison.Ordinal)
            ? preset : await ImportPresetAsync(biz, GetPresetPath(biz, package, preset));
    }

    public Task ExportBackupAsync(string destination) => Task.Run(() =>
    {
        Directory.CreateDirectory(Packages);
        string prefix = Path.GetFullPath(Root) + Path.DirectorySeparatorChar;
        if (Path.GetFullPath(destination).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请选择着色器管理目录以外的备份位置。");
        ZipFile.CreateFromDirectory(Root, destination, CompressionLevel.Fastest, includeBaseDirectory: false);
    });

    public Task RestoreBackupAsync(string zipPath) => Task.Run(() =>
    {
        string incoming = Path.Join(AppConfig.UserDataFolder, "Shade-restore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(incoming);
        ExtractZip(zipPath, incoming);
        if (!Directory.Exists(Path.Join(incoming, "packages"))) throw new InvalidDataException("备份缺少 packages 目录。");
        foreach (string folder in Directory.EnumerateDirectories(Path.Join(incoming, "packages")))
        {
            _ = ReadPackage(Path.Join(folder, "package.json"));
            ValidateRuntime(folder);
        }
        string profiles = Path.Join(incoming, "profiles");
        if (Directory.Exists(profiles))
        {
            foreach (string path in Directory.EnumerateFiles(profiles, "*.json"))
            {
                var profile = Read(path, ShadeJsonContext.Default.ShadeProfile);
                ValidateRestoredProfile(incoming, new GameBiz(Path.GetFileNameWithoutExtension(path)), profile);
                profile.Enabled = false;
                profile.Revision = Guid.NewGuid().ToString("N");
                Write(path, profile, ShadeJsonContext.Default.ShadeProfile);
            }
        }
        lock (ProfileLock)
        {
            string previous = Root + "-before-restore-" + Guid.NewGuid().ToString("N");
            if (Directory.Exists(Root)) Directory.Move(Root, previous);
            try
            {
                Directory.Move(incoming, Root);
            }
            catch (Exception ex)
            {
                try
                {
                    if (Directory.Exists(previous)) Directory.Move(previous, Root);
                }
                catch (Exception restoreError)
                {
                    throw new AggregateException("恢复管理目录失败，原目录也未能移回；原副本位于：" + previous, ex, restoreError);
                }
                throw;
            }
        }
    });

    public IReadOnlyList<ShadeGameBackup> GetGameBackups(GameBiz biz)
    {
        string folder = Path.Join(Root, "backups", biz);
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder, "backup.json", SearchOption.AllDirectories)
                        .Select(path => ReadGameBackup(path))
                        .OrderByDescending(backup => backup.CreatedAt).ToArray();
    }

    public Task RestoreGameConfigAsync(GameBiz biz, ShadeGameBackup backup) => Task.Run(() =>
    {
        if (backup.GameBiz != biz.Value) throw new InvalidDataException("游戏配置备份与当前区服不一致。");
        string target = backup.Target;
        if (!Path.IsPathFullyQualified(target) || !Path.GetFileName(target).Equals("ReShade.ini", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("备份的游戏配置目标无效。");
        if (!Directory.Exists(Path.GetDirectoryName(target))) throw new DirectoryNotFoundException("备份的原游戏目录已不存在。");
        BackupGameConfig(biz, target);
        RestoreGameConfig(backup);
    });

    // Called only after the launcher has obtained per-launch consent and resolved the real game executable.
    public Task<ShadeLaunchSession> PrepareLaunchAsync(GameBiz biz, string executablePath, bool configureGame = true) => Task.Run(() =>
    {
        ShadeProfile profile;
        ShadePackage package;
        string presetReference, preset;
        lock (ProfileLock)
        {
            profile = GetProfile(biz);
            package = GetPackage(profile.PackageId);
            presetReference = profile.Preset ?? throw new InvalidOperationException("未选择预设。");
            preset = PresetPath(biz, package, presetReference);
            if (!presetReference.StartsWith("user/", StringComparison.Ordinal))
            {
                string folder = Path.Join(Root, "presets", biz, Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                string editable = Path.Join(folder, Path.GetFileName(preset));
                File.Copy(preset, editable);
                profile = SaveProfile(biz, profile with { Preset = "user/" + Path.GetRelativePath(Path.Join(Root, "presets", biz), editable) });
                presetReference = profile.Preset!;
                preset = editable;
            }
        }
        string source = PackagePath(package.Id);
        ValidateRuntime(source);
        DateTime presetWrittenAt = File.GetLastWriteTimeUtc(preset);
        // A fresh session also drops any DLL override used by the previous launch.
        string runtime = Path.GetFullPath(Path.Join(Root, "runtime", biz, Guid.NewGuid().ToString("N")));
        CopyDirectory(source, runtime);
        if (profile.ReShadeDll is not null) File.Copy(GetReShadeDllPath(package, profile.ReShadeDll), Path.Join(runtime, "ReShade64.dll"), overwrite: true);
        string template = File.ReadAllText(Path.Join(source, "LauncherResource", "Sample.ini"));
        string deployedPreset = Path.Join(runtime, "Presets", "Starward.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(deployedPreset)!);
        File.Copy(preset, deployedPreset, overwrite: true);
        var sample = new ShadeIniFile(template);
        sample.Set("GENERAL", "PresetPath", deployedPreset);
        string screenshots = Path.Join(runtime, "ScreenShot");
        Directory.CreateDirectory(screenshots);
        sample.Set("SCREENSHOT", "SavePath", screenshots);
        // INIBuild replaces ROOT_PATH and computes DisabledAddons from its own package whitelist.
        sample.Save(Path.Join(runtime, "LauncherResource", "Sample.ini"));
        RunIniBuilder(runtime);
        template = File.ReadAllText(Path.Join(runtime, "ReShade.ini"));
        CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default.Send(new ShadeScreenshotDirectoryMessage(biz, screenshots));
        var session = new ShadeLaunchSession(biz, package.Id, runtime, null, presetReference, presetWrittenAt, DateTimeOffset.UtcNow);
        WriteSession(session);
        if (!configureGame) return session;
        string gameIni = Path.Join(Path.GetDirectoryName(executablePath), "ReShade.ini");
        ShadeGameBackup backup = BackupGameConfig(biz, gameIni);
        var config = new ShadeIniFile(File.Exists(gameIni) ? File.ReadAllText(gameIni) : template);
        config.Set("GENERAL", "PresetPath", deployedPreset);
        config.Set("GENERAL", "EffectSearchPaths", Path.Join(runtime, "reshade-shaders", "Shaders", "**"));
        config.Set("GENERAL", "TextureSearchPaths", Path.Join(runtime, "reshade-shaders", "Textures", "**"));
        config.Set("ADDON", "AddonPath", Path.Join(runtime, "reshade-shaders", "Addons"));
        var generated = new ShadeIniFile(template);
        config.Set("ADDON", "DisabledAddons", generated.Get("ADDON", "DisabledAddons") ?? throw new InvalidDataException("生成的配置缺少 DisabledAddons。"));
        config.Set("SCREENSHOT", "SavePath", screenshots);
        session = session with { Backup = backup };
        try
        {
            config.Save(gameIni);
            WriteSession(session);
            return session;
        }
        catch (Exception ex)
        {
            try { RestoreGameConfig(backup); }
            catch (Exception restoreError) { throw new AggregateException("写入会话和恢复游戏配置均失败。", ex, restoreError); }
            throw;
        }
    });

    private IReadOnlyList<ShadeLaunchSession> GetSessions(GameBiz biz)
    {
        string root = Path.Join(Root, "runtime", biz);
        if (!Directory.Exists(root)) return [];
        return Directory.EnumerateFiles(root, "session.json", SearchOption.AllDirectories)
            .Select(path => Read(path, ShadeJsonContext.Default.ShadeLaunchSession) with { Runtime = Path.GetDirectoryName(path)! })
            .OrderByDescending(session => session.CreatedAt).ToArray();
    }

    private static void WriteSession(ShadeLaunchSession session) =>
        Write(Path.Join(session.Runtime, "session.json"), session, ShadeJsonContext.Default.ShadeLaunchSession);

    private static string ActivePresetPath(ShadeLaunchSession session)
    {
        string ini = session.Backup is null ? Path.Join(session.Runtime, "ReShade.ini") : session.Backup.Target;
        var config = new ShadeIniFile(File.ReadAllText(ini));
        string addonPath = config.Get("ADDON", "AddonPath") ?? throw new InvalidDataException("会话配置缺少 AddonPath。");
        if (!Path.GetFullPath(addonPath, Path.GetDirectoryName(ini)!).Equals(
            Path.Join(session.Runtime, "reshade-shaders", "Addons"), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("游戏配置已切换至其他运行副本，请从历史会话选择需要保留的预设。");
        string preset = config.Get("GENERAL", "PresetPath") ?? throw new InvalidDataException("会话配置缺少 PresetPath。");
        return Path.GetFullPath(preset, Path.GetDirectoryName(ini)!);
    }

    public Task<ShadePreset> ImportCurrentPresetAsync(GameBiz biz)
    {
        var session = GetSessions(biz).FirstOrDefault() ?? throw new InvalidOperationException("当前区服尚无持久化会话。");
        return ImportPresetAsync(biz, ActivePresetPath(session));
    }

    public void SaveSessionPreset(ShadeLaunchSession session)
    {
        string active = ActivePresetPath(session);
        string snapshot = Path.Join(session.Runtime, "Presets", "Starward.ini");
        if (!active.Equals(snapshot, StringComparison.OrdinalIgnoreCase)) File.Copy(active, snapshot, overwrite: true);
        string source = Child(Path.Join(Root, "presets", session.GameBiz), session.PresetReference[5..]);
        if (File.GetLastWriteTimeUtc(source) != session.PresetWrittenAt)
            throw new IOException("用户预设在游戏运行期间已被编辑，会话预设保留于：" + session.Runtime);
        File.Copy(snapshot, source, overwrite: true);
    }

    public void RollbackLaunch(ShadeLaunchSession session)
    {
        if (session.Backup is not null) RestoreGameConfig(session.Backup);
    }

    private void RestoreGameConfig(ShadeGameBackup backup)
    {
        if (backup.Existed)
            File.Copy(Path.Join(Child(Path.Join(Root, "backups", backup.GameBiz), backup.Id), "ReShade.ini"), backup.Target, overwrite: true);
        else if (File.Exists(backup.Target))
            File.Delete(backup.Target);
    }

    private ShadeGameBackup BackupGameConfig(GameBiz biz, string target)
    {
        var backup = new ShadeGameBackup
        {
            Id = Guid.NewGuid().ToString("N"), GameBiz = biz.Value, Target = target,
            Existed = File.Exists(target), CreatedAt = DateTimeOffset.Now,
        };
        string folder = Path.Join(Root, "backups", biz, backup.Id);
        Directory.CreateDirectory(folder);
        if (backup.Existed) File.Copy(target, Path.Join(folder, "ReShade.ini"));
        Write(Path.Join(folder, "backup.json"), backup, ShadeJsonContext.Default.ShadeGameBackup);
        return backup;
    }

    public ShadePackage GetPackage(string? id) => GetPackages().FirstOrDefault(package => package.Id == id)
        ?? throw new InvalidOperationException("选择的着色器组件不存在，请重新选择组件版本。");

    private string PresetPath(GameBiz biz, ShadePackage package, string relativePath)
    {
        string path = relativePath.StartsWith("package/", StringComparison.Ordinal)
            ? Child(Path.Join(PackagePath(package.Id), "Presets"), relativePath[8..])
            : relativePath.StartsWith("user/", StringComparison.Ordinal)
                ? Child(Path.Join(Root, "presets", biz), relativePath[5..])
                : relativePath.StartsWith("session/", StringComparison.Ordinal)
                    ? Child(Path.Join(Root, "runtime", biz), relativePath[8..])
                    : throw new InvalidDataException("预设路径格式不正确。");
        if (!File.Exists(path)) throw new FileNotFoundException("预设文件不存在。", path);
        return path;
    }

    private string PackagePath(string id) => Child(Packages, id);
    private string ProfilePath(GameBiz biz) => Path.Join(Profiles, biz + ".json");

    private static IEnumerable<string> ListIni(string root) => Directory.Exists(root)
        ? Directory.EnumerateFiles(root, "*.ini", SearchOption.AllDirectories) : [];

    private static void ValidateRuntime(string root)
    {
        foreach (string file in new[] { "inject.exe", "ReShade64.dll", "LauncherResource/Sample.ini", "LauncherResource/INIBuild.exe", "LauncherResource/FileList.txt" })
        {
            if (!File.Exists(Path.Join(root, file))) throw new InvalidDataException($"组件缺少 {file}，ZIP 根目录必须是完整 HoYoShade 运行时。");
        }
        if (!Directory.Exists(Path.Join(root, "reshade-shaders"))) throw new InvalidDataException("组件缺少 reshade-shaders。");
        // Match the runtime's FileList presence contract before it can modify a game directory.
        string[] entries = File.ReadAllLines(Path.Join(root, "LauncherResource", "FileList.txt"))
                               .Select(line => line.Trim()).Where(line => line.Length > 0 && line[0] is not '#' and not ';').ToArray();
        if (entries.Length == 0) throw new InvalidDataException("组件 FileList.txt 为空。");
        foreach (string entry in entries)
        {
            string path = Child(root, entry);
            if (!File.Exists(path) && !Directory.Exists(path)) throw new InvalidDataException($"组件清单所需资源不存在：{entry}");
        }
    }

    private static string Child(string root, string relative)
    {
        string prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        string path = Path.GetFullPath(Path.Combine(prefix, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("资源路径越出管理目录。");
        return path;
    }

    private static void ExtractZip(string archive, string destination, System.Threading.CancellationToken cancellationToken = default)
    {
        using var zip = ZipFile.OpenRead(archive);
        foreach (var entry in zip.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string path = Child(destination, entry.FullName);
            if (entry.Name.Length == 0) Directory.CreateDirectory(path);
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                entry.ExtractToFile(path);
            }
        }
    }

    private static void CopyDirectory(string source, string destination, System.Threading.CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(destination);
        foreach (string folder in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.Join(destination, Path.GetRelativePath(source, folder)));
        }
        foreach (string path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string target = Path.Join(destination, Path.GetRelativePath(source, path));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(path, target);
        }
    }

    private static void ValidateRestoredProfile(string root, GameBiz biz, ShadeProfile profile)
    {
        if (!ShadeSettings.Current.Supports(biz)) throw new InvalidDataException($"备份包含不支持的游戏配置：{biz}");
        if (profile.PackageId is not null)
        {
            string packageRoot = Child(Path.Join(root, "packages"), profile.PackageId);
            _ = ReadPackage(Path.Join(packageRoot, "package.json"));
            if (profile.Preset is not null)
            {
                string preset = profile.Preset.StartsWith("package/", StringComparison.Ordinal)
                    ? Child(Path.Join(packageRoot, "Presets"), profile.Preset[8..])
                    : profile.Preset.StartsWith("user/", StringComparison.Ordinal)
                        ? Child(Path.Join(root, "presets", biz), profile.Preset[5..])
                        : profile.Preset.StartsWith("session/", StringComparison.Ordinal)
                            ? Child(Path.Join(root, "runtime", biz), profile.Preset[8..])
                            : throw new InvalidDataException("备份预设路径无效。");
                if (!File.Exists(preset)) throw new InvalidDataException("备份缺少所选预设。");
            }
        }
        else if (profile.Preset is not null) throw new InvalidDataException("备份预设缺少组件引用。");
        if (profile.ReShadeDll is not null && !File.Exists(Child(root, profile.ReShadeDll)))
            throw new InvalidDataException("备份缺少所选 ReShade DLL。");
    }

    private static ShadePackage ReadPackage(string path)
    {
        var package = Read(path, ShadeJsonContext.Default.ShadePackage);
        if (package.SchemaVersion is < 1 or > 2 || !ShadeSettings.Current.Frameworks.Any(framework => framework.Name == package.Framework))
            throw new InvalidDataException("不支持的组件清单版本或框架。");
        if (!Guid.TryParseExact(package.Id, "N", out _) || Path.GetFileName(Path.GetDirectoryName(path)) != package.Id)
            throw new InvalidDataException("组件清单与所在目录不一致。");
        return package;
    }

    private static ShadeGameBackup ReadGameBackup(string path)
    {
        var backup = Read(path, ShadeJsonContext.Default.ShadeGameBackup);
        if (!Guid.TryParseExact(backup.Id, "N", out _) || Path.GetFileName(Path.GetDirectoryName(path)) != backup.Id)
            throw new InvalidDataException("游戏配置备份清单与所在目录不一致。");
        return backup;
    }

    private static void RunIniBuilder(string runtime)
    {
        var info = new System.Diagnostics.ProcessStartInfo
        {
            FileName = Path.Join(runtime, "LauncherResource", "INIBuild.exe"),
            WorkingDirectory = runtime, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        using var process = System.Diagnostics.Process.Start(info) ?? throw new IOException("无法启动 HoYoShade 配置生成器。");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(checked(ShadeSettings.Current.ReadyTimeoutSeconds * 1000)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("HoYoShade 配置生成超时。");
        }
        Task.WaitAll(output, error);
        if (process.ExitCode != 0) throw new IOException($"HoYoShade 配置生成失败 ({process.ExitCode})：{error.Result} {output.Result}");
    }

    private static T Read<T>(string path, JsonTypeInfo<T> typeInfo) => JsonSerializer.Deserialize(File.ReadAllText(path), typeInfo)
        ?? throw new InvalidDataException($"无效的着色器文件：{path}");

    internal static void Write<T>(string path, T value, JsonTypeInfo<T> typeInfo)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value, typeInfo));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
