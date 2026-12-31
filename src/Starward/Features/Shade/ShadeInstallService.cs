using Starward.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Shade;

internal sealed class ShadeInstallService(ShadeService storage, ShadeNetworkService network)
{
    public async Task<IReadOnlyList<ShadeRelease>> GetReleasesAsync(bool preview, CancellationToken token, ShadeFramework? framework = null)
    {
        string text = await network.GetTextAsync(ShadeSettings.Current.ReleasesUrl, token, useDownloadSource: true);
        var releases = JsonSerializer.Deserialize(text, ShadeJsonContext.Default.ListShadeRelease)
                       ?? throw new InvalidDataException("版本列表为空。");
        return releases.Where(release => !release.Draft && (preview || !release.Preview))
                       .Where(release => NuGet.Versioning.NuGetVersion.TryParse(release.Tag.TrimStart('v', 'V'), out var version) && version.Major >= ShadeSettings.Current.MinimumReleaseMajor)
                       .Where(release => !ShadeSettings.Current.ExcludedReleases.Contains(release.Tag.TrimStart('v', 'V'), StringComparer.OrdinalIgnoreCase))
                       .Where(release => framework is null || release.Assets.Any(asset => MatchesFramework(asset, framework)))
                       .OrderByDescending(release => NuGet.Versioning.NuGetVersion.Parse(release.Tag.TrimStart('v', 'V')))
                       .ThenByDescending(release => release.PublishedAt).ToArray();
    }

    public async Task<string?> GetAvailableUpdatesAsync(CancellationToken token)
    {
        var installed = storage.GetPackages();
        if (installed.Count == 0) return null;
        var options = network.GetOptions();
        var releases = await GetReleasesAsync(options.IncludePreviewUpdates, token);
        var updates = new List<string>();
        foreach (var framework in ShadeSettings.Current.Frameworks)
        {
            bool check = framework.Name switch
            {
                "HoYoShade" => options.CheckHoYoShadeUpdates,
                "OpenHoYoShade" => options.CheckOpenHoYoShadeUpdates,
                _ => throw new InvalidDataException($"框架 {framework.Name} 没有对应的更新偏好。"),
            };
            var packages = installed.Where(package => package.Framework == framework.Name).ToArray();
            if (!check || packages.Length == 0) continue;
            var release = releases.FirstOrDefault(item => item.Assets.Any(asset => MatchesFramework(asset, framework)));
            foreach (var package in packages.Where(package => !NuGet.Versioning.NuGetVersion.TryParse(package.Version.TrimStart('v', 'V'), out _)))
                updates.Add($"{framework.Name}：本地版本 {package.Version} 无法比较；在线候选 {release?.Tag ?? "无"}，请手动选择。");
            var local = packages.Select(package => NuGet.Versioning.NuGetVersion.TryParse(package.Version.TrimStart('v', 'V'), out var version) ? version : null)
                .Where(version => version is not null).OrderDescending().FirstOrDefault();
            if (local is not null && release is not null && NuGet.Versioning.NuGetVersion.Parse(release.Tag.TrimStart('v', 'V')) > local)
                updates.Add($"{framework.Name}：{local} → {release.Tag}");
        }
        return updates.Count == 0 ? null : string.Join(Environment.NewLine, updates);
    }

    internal static bool MatchesFramework(ShadeReleaseAsset asset, ShadeFramework framework) =>
        asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
        && asset.Name.Contains(framework.AssetKeyword, StringComparison.OrdinalIgnoreCase)
        && !framework.ExcludeKeywords.Any(word => asset.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    public async Task<ShadePackage> InstallFrameworkAsync(ShadeFramework framework, ShadeRelease release,
        ShadePresetPolicy policy, IProgress<ShadeProgress> progress, CancellationToken token)
    {
        using var downloadUse = network.UseDownloads();
        var assets = release.Assets.Where(asset => MatchesFramework(asset, framework)).ToArray();
        if (assets.Length != 1) throw new InvalidDataException($"{framework.Name} 的ZIP资产匹配到 {assets.Length} 项，请选择明确的版本或本地包。");
        string file = await network.DownloadAsync(assets[0].Url, framework.Name + "-" + SafeFileName(release.Tag) + ".zip", progress, token);
        token.ThrowIfCancellationRequested();
        return await storage.ImportPackageAsync(file, release.Tag, framework.Name, policy, token, assets[0].Url);
    }

    public async Task<IReadOnlyList<ShadeCatalogItem>> GetCatalogAsync(CancellationToken token)
    {
        string effects = await network.GetTextAsync(ShadeSettings.Current.EffectsUrl, token, useDownloadSource: true);
        string addons = await network.GetTextAsync(ShadeSettings.Current.AddonsUrl, token, useDownloadSource: true);
        return ParseCatalog(effects, "Effect").Concat(ParseCatalog(addons, "Addon")).ToArray();
    }

    public async Task<ShadePackage> InstallComponentsAsync(ShadePackage package, IReadOnlyList<ShadeCatalogItem> items,
        IProgress<ShadeProgress> progress, CancellationToken token)
    {
        using var downloadUse = network.UseDownloads();
        if (items.Count == 0) throw new InvalidOperationException("请选择至少一个效果包或Addon。");
        var files = new List<(ShadeCatalogItem Item, string File)>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (string.IsNullOrWhiteSpace(item.Url)) throw new InvalidOperationException($"{item.Name} 没有可下载地址，请通过本地导入。");
            string label = $"组件 {index + 1}/{items.Count} · {item.Name}";
            IProgress<ShadeProgress> batch = new Progress<ShadeProgress>(value => progress.Report(value with { Message = label + " · " + value.Message }));
            progress.Report(new(label));
            string name = SafeFileName(item.Kind + "-" + item.Id) + Path.GetExtension(new Uri(item.Url).AbsolutePath);
            if (!names.Add(name)) throw new InvalidDataException($"同批组件下载文件重名：{name}");
            string file = await network.DownloadAsync(item.Url, name, batch, token);
            files.Add((item, file));
        }
        return await Task.Run(() => storage.DerivePackage(package, files, token), token);
    }

    internal static IEnumerable<ShadeCatalogItem> ParseCatalog(string text, string kind)
    {
        var sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string>? current = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line.StartsWith('[') && line.EndsWith(']')) { current = new(StringComparer.OrdinalIgnoreCase); sections.Add(line[1..^1], current); }
            else if (current is not null && line.IndexOf('=') is int index && index > 0) current[line[..index].Trim()] = line[(index + 1)..].Trim();
        }
        foreach (var (id, fields) in sections)
        {
            string Get(string name) => fields.GetValueOrDefault(name, "");
            bool required = kind == "Effect" && Get("Required") == "1";
            bool enabled = Get("Enabled") == "1";
            bool basic = kind == "Effect" && (required || enabled);
            string url = kind == "Addon" && Get("DownloadUrl64").Length > 0 ? Get("DownloadUrl64") : Get("DownloadUrl");
            string[] effects = SplitList(Get("EffectFiles"));
            yield return new ShadeCatalogItem
            {
                Id = id, Kind = kind, Name = Get("PackageName"), Description = Get("PackageDescription"), Url = url,
                RepositoryUrl = Get("RepositoryUrl"), InstallPath = Get("InstallPath"), TextureInstallPath = Get("TextureInstallPath"),
                EffectInstallPath = Get("EffectInstallPath"), DeniedEffects = SplitList(Get("DenyEffectFiles")), EffectFiles = effects, SelectedEffects = effects,
                Required = required, Enabled = enabled, Basic = basic, Selected = basic || (kind == "Addon" && enabled),
            };
        }
    }
    private static string[] SplitList(string value) => value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(item => item.Trim('"')).ToArray();
    private static string SafeFileName(string value) => string.Concat(value.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
}

internal sealed partial class ShadeService
{
    public string GetPackagePath(ShadePackage package) => PackagePath(package.Id);

    private static void NormalizeArchiveRoot(string root)
    {
        if (File.Exists(Path.Join(root, "inject.exe"))) return;
        string[] directories = Directory.GetDirectories(root);
        if (Directory.GetFiles(root).Length != 0 || directories.Length != 1 || !File.Exists(Path.Join(directories[0], "inject.exe")))
            throw new InvalidDataException("ZIP需要包含完整框架根目录，或单一包含框架的顶层文件夹。");
        foreach (string file in Directory.GetFiles(directories[0])) File.Move(file, Path.Join(root, Path.GetFileName(file)));
        foreach (string directory in Directory.GetDirectories(directories[0])) Directory.Move(directory, Path.Join(root, Path.GetFileName(directory)));
        Directory.Delete(directories[0]);
    }

    private void ApplyPresetPolicy(string staging, ShadePackage package, ShadePackage? previous, ShadePresetPolicy policy)
    {
        string target = Path.Join(staging, "Presets");
        string? old = previous is null ? null : Path.Join(PackagePath(previous.Id), "Presets");
        if (old is null || !Directory.Exists(old)) return;
        if (policy == ShadePresetPolicy.Versioned && Directory.Exists(target))
        {
            string temporary = Path.Join(staging, "incoming-presets");
            Directory.Move(target, temporary);
            Directory.CreateDirectory(target);
            Directory.Move(temporary, Path.Join(target, package.Id));
        }
        else if (policy == ShadePresetPolicy.Keep && old is not null && Directory.Exists(old) && Directory.Exists(target)) Directory.Delete(target, recursive: true);
        foreach (string file in Directory.EnumerateFiles(old, "*", SearchOption.AllDirectories))
        {
            string destination = Child(target, Path.GetRelativePath(old, file));
            if (policy == ShadePresetPolicy.Replace && File.Exists(destination)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: policy == ShadePresetPolicy.Keep);
        }
    }

    private static HashSet<string> OwnedFiles(string root, IEnumerable<ShadeComponent> components) =>
        components.Where(component => component.Kind != "Framework").SelectMany(component => component.Files)
            .Select(relative => Child(root, relative)).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static string ComponentPath(string root, string relative)
    {
        string path = Child(root, relative);
        if (!path.StartsWith(Path.Join(root, "reshade-shaders") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"组件文件超出着色器资源目录：{relative}");
        return path;
    }

    private static void ClaimFile(HashSet<string> occupied, string destination, string relative)
    {
        if (!occupied.Add(destination))
            throw new InvalidOperationException($"组件文件已由其他组件或同批文件占用：{relative}");
    }

    public ShadePackage DerivePackage(ShadePackage package, IReadOnlyList<(ShadeCatalogItem Item, string File)> items, CancellationToken token)
    {
        return Derive(package, root =>
        {
            var changed = new List<ShadeComponent>();
            foreach (var (item, file) in items)
            {
                token.ThrowIfCancellationRequested();
                string extracted = Path.Join(Root, "imports", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(extracted);
                var installed = new List<string>();
                if (changed.Any(component => component.Kind == item.Kind && component.Id == item.Id))
                    throw new InvalidDataException($"同一批次重复选择组件：{item.Name}");
                var otherFiles = OwnedFiles(root, package.Components
                    .Where(other => other.Kind != item.Kind || other.Id != item.Id).Concat(changed));
                void InstallFile(string input, string relative)
                {
                    token.ThrowIfCancellationRequested();
                    string destination = ComponentPath(root, relative);
                    ClaimFile(otherFiles, destination, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(input, destination, overwrite: true);
                    installed.Add(Path.GetRelativePath(root, destination));
                }
                foreach (string relative in package.Components.Where(component => component.Kind == item.Kind && component.Id == item.Id).SelectMany(component => component.Files))
                {
                    string oldFile = ComponentPath(root, relative);
                    if (otherFiles.Contains(oldFile))
                        throw new InvalidOperationException($"组件文件被其他组件共用，无法更新：{relative}");
                    if (File.Exists(oldFile)) File.Delete(oldFile);
                }
                using var signature = File.OpenRead(file);
                bool executable = signature.ReadByte() == 'M' && signature.ReadByte() == 'Z';
                signature.Close();
                if (item.Kind == "Addon" && executable)
                    InstallFile(file, Path.Join("reshade-shaders", "Addons", Path.GetFileNameWithoutExtension(file) + ".addon64"));
                else
                {
                    ExtractZip(file, extracted, token);
                    if (item.Kind == "Addon")
                    {
                        string[] addons = Directory.GetFiles(extracted, "*.addon64", SearchOption.AllDirectories);
                        if (addons.Length == 0)
                        {
                            string[] generic = Directory.GetFiles(extracted, "*.addon", SearchOption.AllDirectories);
                            addons = generic.Length == 1 ? generic : generic.Where(path => path.Contains("x64", StringComparison.OrdinalIgnoreCase) || Path.GetFileNameWithoutExtension(path).EndsWith("64")).ToArray();
                        }
                        if (addons.Length != 1) throw new InvalidDataException($"{item.Name} 的64位Addon匹配到 {addons.Length} 项。");
                        InstallFile(addons[0], Path.Join("reshade-shaders", "Addons", Path.GetFileNameWithoutExtension(addons[0]) + ".addon64"));
                    }
                    string[] shaders = Directory.GetDirectories(extracted, "Shaders", SearchOption.AllDirectories);
                    string[] textures = Directory.GetDirectories(extracted, "Textures", SearchOption.AllDirectories);
                    // Layout selection is explicit; a catalog without these folders may use its archive root.
                    string shaderRoot = shaders.Length == 1 ? shaders[0] : extracted;
                    foreach (string input in Directory.EnumerateFiles(shaderRoot, "*", SearchOption.AllDirectories))
                    {
                        string extension = Path.GetExtension(input).ToLowerInvariant();
                        if (extension is not (".fx" or ".fxh" or ".addonfx")) continue;
                        string name = Path.GetFileName(input);
                        if (item.DeniedEffects.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                        if (extension == ".fx" && item.EffectFiles.Length > 0 && item.EffectFiles.Contains(name, StringComparer.OrdinalIgnoreCase) && !item.SelectedEffects.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                        string install = item.Kind == "Addon" ? item.EffectInstallPath : item.InstallPath;
                        InstallFile(input, Path.Join(ComponentFolder(install, "Shaders"), Path.GetRelativePath(shaderRoot, input)));
                    }
                    foreach (string texture in textures)
                        foreach (string input in Directory.EnumerateFiles(texture, "*", SearchOption.AllDirectories))
                            InstallFile(input, Path.Join(ComponentFolder(item.TextureInstallPath, "Textures"), Path.GetRelativePath(texture, input)));
                }
                if (installed.Count == 0) throw new InvalidDataException($"{item.Name} 没有可安装文件。");
                changed.Add(new ShadeComponent { Id = item.Id, Kind = item.Kind, Source = item.Url, Version = DateTimeOffset.UtcNow.ToString("O"), Files = installed.ToArray() });
            }
            return changed;
        }, token);
    }

    private static string ComponentFolder(string path, string kind)
    {
        string relative = path.Replace('\\', '/').TrimStart('.', '/');
        return relative.Length == 0 ? "reshade-shaders/" + kind
            : relative.StartsWith("reshade-shaders/", StringComparison.OrdinalIgnoreCase) ? relative : "reshade-shaders/" + relative;
    }

    private ShadePackage Derive(ShadePackage original, Func<string, List<ShadeComponent>> apply, CancellationToken token = default)
    {
        string id = Guid.NewGuid().ToString("N");
        string staging = Path.Join(Root, "imports", id);
        CopyDirectory(PackagePath(original.Id), staging, token);
        var components = apply(staging);
        ValidateRuntime(staging);
        // 新组件可替换框架底包资源，备份恢复可显式覆盖。派生版仅保留实际写入者的文件归属。
        var claimed = OwnedFiles(staging, components);
        var package = new ShadePackage { Id = id, SchemaVersion = 2, Framework = original.Framework, Version = original.Version,
            Source = original.Source, ImportedAt = DateTimeOffset.Now, Components = original.Components.Where(old => !components.Any(item => item.Kind == old.Kind && item.Id == old.Id))
                .Select(old => new ShadeComponent { Id = old.Id, Kind = old.Kind, Source = old.Source, Version = old.Version,
                    Files = old.Files.Where(relative =>
                    {
                        string path = Child(staging, relative);
                        return File.Exists(path) && !claimed.Contains(path);
                    }).ToArray() })
                .Where(old => old.Kind == "Framework" || old.Files.Length > 0).Concat(components).ToList() };
        Write(Path.Join(staging, "package.json"), package, ShadeJsonContext.Default.ShadePackage);
        token.ThrowIfCancellationRequested();
        Directory.Move(staging, PackagePath(id));
        return package;
    }

    public Task<ShadePackage> ImportLocalEffectsAsync(ShadePackage package, string source, bool zip, CancellationToken token) => Task.Run(() =>
    {
        string extracted = source;
        if (zip) { extracted = Path.Join(Root, "imports", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(extracted); ExtractZip(source, extracted, token); }
        return Derive(package, root =>
        {
            var files = new List<string>();
            var occupied = OwnedFiles(root, package.Components);
            foreach (string folderName in new[] { "Shaders", "Textures", "Addons" })
            {
                string folder = Path.Join(extracted, folderName);
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    token.ThrowIfCancellationRequested();
                    string relative = Path.Join("reshade-shaders", folderName, Path.GetRelativePath(folder, file));
                    string destination = ComponentPath(root, relative);
                    ClaimFile(occupied, destination, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(file, destination, overwrite: true);
                    files.Add(relative);
                }
            }
            if (files.Count == 0) throw new InvalidDataException("本地资源根目录需包含 Shaders、Textures 或 Addons 文件夹。");
            return [new ShadeComponent { Id = Guid.NewGuid().ToString("N"), Kind = "Local", Source = Path.GetFileName(source), Files = files.ToArray() }];
        }, token);
    }, token);

    public string GetPackageStatus(ShadePackage package)
    {
        string root = PackagePath(package.Id);
        long total = 0, shaders = 0, presets = 0;
        if (Directory.Exists(root))
        {
            foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                long length = new FileInfo(file).Length;
                total += length;
                string relative = Path.GetRelativePath(root, file);
                if (relative.StartsWith("reshade-shaders" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) shaders += length;
                if (relative.StartsWith("Presets" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) presets += length;
            }
        }
        return $"{package.Framework} {package.Version}\n来源：{package.Source}\nReShade：{FileVersionInfo.GetVersionInfo(Path.Join(root, "ReShade64.dll")).ProductVersion}\n组件：{package.Components.Count} · 总大小：{total / 1048576d:F1} MB\n着色器：{shaders / 1048576d:F1} MB · 预设：{presets / 1048576d:F1} MB";
    }

    public Task RemovePackageAsync(ShadePackage package) => Task.Run(() =>
    {
        lock (ProfileLock)
        {
            var profiles = Directory.Exists(Profiles) ? Directory.EnumerateFiles(Profiles, "*.json").Select(path => Read(path, ShadeJsonContext.Default.ShadeProfile)) : [];
            if (profiles.Any(profile => string.Equals(profile.PackageId, package.Id, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("该版本仍被游戏配置引用，请先选择其他版本并保存。");
            string folder = PackagePath(package.Id);
            _ = ReadPackage(Path.Join(folder, "package.json"));
            Directory.Delete(folder, recursive: true);
        }
    });

    public Task<ShadePackage> RemoveEffectsAsync(ShadePackage package, CancellationToken token) => Task.Run(() => Derive(package, root =>
    {
        string folder = Path.Join(root, "reshade-shaders");
        Directory.Delete(folder, recursive: true);
        foreach (string name in new[] { "Shaders", "Textures", "Addons" }) Directory.CreateDirectory(Path.Join(folder, name));
        // FileList also contains shader resources; removing them must update the owned presence list.
        string list = Path.Join(root, "LauncherResource", "FileList.txt");
        File.WriteAllLines(list, File.ReadAllLines(list).Where(line => !line.Trim().StartsWith("reshade-shaders", StringComparison.OrdinalIgnoreCase)));
        return [new ShadeComponent { Id = "effects-cleared", Kind = "Maintenance" }];
    }, token), token);

    public Task ResetRuntimeConfigAsync(GameBiz biz) => Task.Run(() =>
    {
        string folder = Path.Join(Root, "runtime", biz);
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("该区服尚无运行副本。");
        foreach (string file in Directory.EnumerateFiles(folder, "ReShade.ini", SearchOption.TopDirectoryOnly)) File.Delete(file);
        foreach (string session in Directory.EnumerateDirectories(folder))
        {
            string ini = Path.Join(session, "ReShade.ini");
            if (File.Exists(ini)) File.Delete(ini);
        }
    });

    public async Task<IReadOnlyList<string>> GetReShadeVersionsAsync(ShadeNetworkService network, CancellationToken token)
    {
        string json = await network.GetTextAsync(ShadeSettings.Current.ReShadeReleasesUrl, token, useDownloadSource: true);
        var releases = JsonSerializer.Deserialize(json, ShadeJsonContext.Default.ListShadeRelease) ?? throw new InvalidDataException("ReShade 版本列表为空。");
        return releases.Where(item => !item.Draft && !item.Preview)
            .Select(item => item.Tag.TrimStart('v', 'V'))
            .Where(version => NuGet.Versioning.NuGetVersion.TryParse(version, out _))
            .OrderByDescending(version => NuGet.Versioning.NuGetVersion.Parse(version)).ToArray();
    }

    public async Task<string> DownloadReShadeAsync(ShadeNetworkService network, string version, bool addon, IProgress<ShadeProgress> progress, CancellationToken token)
    {
        using var downloadUse = network.UseDownloads();
        if (!Version.TryParse(version, out _)) throw new InvalidDataException("ReShade版本需为数字版本，例如 6.6.2。");
        string url = (addon ? ShadeSettings.Current.ReShadeAddonDownloadTemplate : ShadeSettings.Current.ReShadeDownloadTemplate).Replace("{version}", version);
        string archive = await network.DownloadAsync(url, $"ReShade-{version}-{addon}.exe", progress, token);
        return await Task.Run(async () =>
        {
            string folder = Path.Join(Root, "imports", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string dll = Path.Join(folder, "ReShade64.dll");
            using (var extractor = new SharpSevenZip.SharpSevenZipExtractor(archive))
            using (var output = File.Create(dll)) extractor.ExtractFile("ReShade64.dll", output);
            return await ImportReShadeAsync(dll);
        }, token);
    }

    public IReadOnlyList<string> GetScreenshotDirectories(GameBiz biz)
    {
        string root = Path.Join(Root, "runtime", biz);
        return Directory.Exists(root) ? Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
            .Where(folder => Path.GetFileName(folder).Equals("ScreenShot", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(folder).Equals("Screenshots", StringComparison.OrdinalIgnoreCase)).ToArray() : [];
    }

    private static void ValidateLaunchOptions(GameBiz biz, ShadeProfile profile)
    {
        if (!profile.Enabled) return;
        if (!Enum.IsDefined(profile.LaunchMode)) throw new InvalidDataException("启动模式无效。");
        if (profile.LaunchMode is ShadeLaunchMode.Photography or ShadeLaunchMode.PhotographyOnly)
        {
            var plugin = ShadeSettings.Current.Plugins.SingleOrDefault(item => item.Game == biz.Game)
                         ?? throw new NotSupportedException("当前游戏没有摄影插件配置。");
            if (!File.Exists(Path.Join(profile.PluginDirectory, plugin.Executable))) throw new FileNotFoundException("摄影插件目录中缺少 " + plugin.Executable);
            if (biz.Value.Contains("beta", StringComparison.OrdinalIgnoreCase)) throw new NotSupportedException("摄影插件仅支持非Beta客户端。");
        }
        if (profile.LaunchMode == ShadeLaunchMode.CustomProcess) ValidateCustomProcess(profile.CustomProcess);
        if (profile.LaunchMode == ShadeLaunchMode.ExternalStarward && !File.Exists(profile.ExternalStarward)) throw new FileNotFoundException("外部Starward路径不存在。");
    }

    private static void ValidateCustomProcess(string? process)
    {
        if (string.IsNullOrWhiteSpace(process) || process.Length <= 4 || process.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || Path.GetFileName(process) != process || !process.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("自定义目标需为进程文件名，例如 Game.exe。");
    }
}
