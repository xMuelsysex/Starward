using SharpSevenZip;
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

internal sealed partial class ShadeService
{
    public Task ExportContentBackupAsync(GameBiz biz, ShadePackage package, string destination, ShadeBackupOptions options,
        IProgress<ShadeProgress> progress, CancellationToken token) => Task.Run(() =>
    {
        if (!options.Presets && !options.Configuration && !options.Shaders && !options.Screenshots)
            throw new InvalidOperationException("请至少选择一种备份内容。");
        string extension = Path.GetExtension(destination);
        if (!extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".7z", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("内容备份支持 ZIP 或 7z。");
        string rootPrefix = Path.GetFullPath(Root) + Path.DirectorySeparatorChar;
        if (Path.GetFullPath(destination).StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请选择着色器管理目录以外的备份位置。");
        string source = PackagePath(package.Id);
        string staging = Path.Join(Root, "imports", "backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var sessions = GetSessions(biz).Where(session => session.PackageId == package.Id).ToArray();
        void CopyIfPresent(string input, string relative)
        {
            if (Directory.Exists(input)) CopyDirectory(input, Child(staging, relative), token);
        }
        progress.Report(new("正在准备内容备份"));
        if (options.Presets)
        {
            CopyIfPresent(Path.Join(source, "Presets"), "Presets");
            CopyIfPresent(Path.Join(Root, "presets", biz), "Presets/Starward-User");
            foreach (var session in sessions)
                CopyIfPresent(Path.Join(session.Runtime, "Presets"), "Presets/Starward-Sessions/" + Path.GetFileName(session.Runtime));
        }
        if (options.Configuration)
        {
            token.ThrowIfCancellationRequested();
            string template = File.ReadAllText(Path.Join(source, "LauncherResource", "Sample.ini"));
            string config = template;
            if (sessions.FirstOrDefault() is { } latest)
            {
                string path = Path.Join(latest.Runtime, "ReShade.ini");
                if (!File.Exists(path)) throw new FileNotFoundException("最近会话的配置已被重置或移除，请生成新的会话配置，或取消勾选 ReShade 配置后导出。", path);
                config = File.ReadAllText(path);
            }
            ContentTemplate(config, template).Save(Path.Join(staging, "ReShade.ini"));
        }
        if (options.Shaders) CopyIfPresent(Path.Join(source, "reshade-shaders"), "reshade-shaders");
        if (options.Screenshots)
        {
            CopyIfPresent(Path.Join(source, "ScreenShot"), "ScreenShot");
            CopyIfPresent(Path.Join(source, "Screenshots"), "Screenshots");
            foreach (var session in sessions)
                CopyIfPresent(Path.Join(session.Runtime, "ScreenShot"), "ScreenShot/Starward-Sessions/" + Path.GetFileName(session.Runtime));
        }
        var manifest = new ShadeBackupManifest
        {
            ManifestVersion = 1, SourceFramework = package.Framework, FrameworkVersion = package.Version,
            ReShadeVersion = FileVersionInfo.GetVersionInfo(Path.Join(source, "ReShade64.dll")).ProductVersion ?? "",
            CreatedAt = DateTimeOffset.UtcNow,
            IncludesPresets = ListIni(Path.Join(staging, "Presets")).Any(),
            PresetCount = ListIni(Path.Join(staging, "Presets")).Count(),
            IncludesReShadeIni = File.Exists(Path.Join(staging, "ReShade.ini")),
            IncludesShaders = HasFiles(Path.Join(staging, "reshade-shaders")),
            IncludesScreenshots = HasFiles(Path.Join(staging, "ScreenShot")) || HasFiles(Path.Join(staging, "Screenshots")),
        };
        if (!manifest.HasContent) throw new InvalidDataException("所选内容中没有可备份的文件。");
        Write(Path.Join(staging, "manifest.json"), manifest, ShadeJsonContext.Default.ShadeBackupManifest);
        token.ThrowIfCancellationRequested();
        var compressor = new SharpSevenZipCompressor
        {
            ArchiveFormat = extension.Equals(".7z", StringComparison.OrdinalIgnoreCase) ? OutArchiveFormat.SevenZip : OutArchiveFormat.Zip,
            CompressionLevel = SharpSevenZip.CompressionLevel.Normal, PreserveDirectoryRoot = false,
        };
        compressor.Compressing += (_, e) => progress.Report(new("正在压缩内容备份", CompletionPercent: e.PercentDone));
        compressor.FileCompressionStarted += (_, e) => e.Cancel = token.IsCancellationRequested;
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { compressor.CompressDirectory(staging, temporary); }
        catch (Exception ex) when (token.IsCancellationRequested) { throw new OperationCanceledException("内容备份已取消，暂存文件保留于：" + staging, ex, token); }
        token.ThrowIfCancellationRequested();
        Directory.Delete(staging, recursive: true);
        token.ThrowIfCancellationRequested();
        File.Move(temporary, destination, overwrite: true);
    }, token);

    public Task<ShadeBackupPreview> InspectContentBackupAsync(string archivePath, CancellationToken token) => Task.Run(() =>
    {
        using var archive = new SharpSevenZipExtractor(archivePath);
        token.ThrowIfCancellationRequested();
        return InspectContentArchive(archivePath, archive);
    }, token);

    public Task<ShadePackage> RestoreContentBackupAsync(ShadePackage package, ShadeBackupPreview preview,
        ShadeBackupConflict conflict, IProgress<ShadeProgress> progress, CancellationToken token) => Task.Run(() =>
    {
        var file = new FileInfo(preview.ArchivePath);
        if (file.Length != preview.ArchiveLength || file.LastWriteTimeUtc != preview.ArchiveWrittenAt)
            throw new IOException("归档在预览后已改变，请重新预览。");
        string staging = Path.Join(Root, "imports", "restore-content-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        using (var archive = new SharpSevenZipExtractor(preview.ArchivePath))
        {
            _ = InspectContentArchive(preview.ArchivePath, archive);
            // Apply the same child-path boundary used by ZIP package imports before native extraction.
            foreach (string name in archive.ArchiveFileNames) _ = Child(staging, name.Replace('\\', '/'));
            archive.Extracting += (_, e) => progress.Report(new("正在提取内容备份", CompletionPercent: e.FinishPercent));
            archive.FileExtractionStarted += (_, e) => e.Cancel = token.IsCancellationRequested;
            token.ThrowIfCancellationRequested();
            try { archive.ExtractArchive(staging); }
            catch (Exception ex) when (token.IsCancellationRequested) { throw new OperationCanceledException("内容恢复已取消，暂存文件保留于：" + staging, ex, token); }
        }
        token.ThrowIfCancellationRequested();
        string source = preview.Prefix.Length == 0 ? staging : Child(staging, preview.Prefix.TrimEnd('/'));
        var result = Derive(package, target =>
        {
            var installed = new List<string>();
            void Merge(string input, string relative, bool skipExisting = false)
            {
                if (!Directory.Exists(input)) return;
                foreach (string path in Directory.EnumerateFiles(input, "*", SearchOption.AllDirectories))
                {
                    token.ThrowIfCancellationRequested();
                    string name = Path.Join(relative, Path.GetRelativePath(input, path));
                    string destination = Child(target, name);
                    if (skipExisting && File.Exists(destination)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(path, destination, overwrite: true);
                    installed.Add(name);
                }
            }
            string presets = conflict == ShadeBackupConflict.SeparateFolder
                ? Path.Join("Presets", "Restored-" + Guid.NewGuid().ToString("N")) : "Presets";
            if (preview.Manifest.IncludesPresets)
                Merge(Path.Join(source, "Presets"), presets, conflict == ShadeBackupConflict.SkipExisting);
            if (preview.Manifest.IncludesShaders) Merge(Path.Join(source, "reshade-shaders"), "reshade-shaders");
            if (preview.Manifest.IncludesScreenshots)
            {
                Merge(Path.Join(source, "ScreenShot"), "ScreenShot");
                Merge(Path.Join(source, "Screenshots"), "Screenshots");
            }
            if (preview.Manifest.IncludesReShadeIni)
            {
                string template = Path.Join(target, "LauncherResource", "Sample.ini");
                ContentTemplate(File.ReadAllText(Path.Join(source, "ReShade.ini")), File.ReadAllText(template)).Save(template);
                installed.Add("LauncherResource/Sample.ini");
            }
            Directory.Delete(staging, recursive: true);
            progress.Report(new("正在发布恢复后的新组件版本"));
            return [new ShadeComponent { Id = Guid.NewGuid().ToString("N"), Kind = "BackupRestore", Source = Path.GetFileName(preview.ArchivePath),
                Version = preview.Manifest.CreatedAt.ToString("O"), Files = installed.ToArray() }];
        }, token);
        return result;
    }, token);

    private static bool HasFiles(string path) => Directory.Exists(path) && Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Any();

    private static ShadeIniFile ContentTemplate(string text, string template)
    {
        var config = new ShadeIniFile(text);
        var original = new ShadeIniFile(template);
        foreach (var (section, key) in new[] { ("GENERAL", "EffectSearchPaths"), ("GENERAL", "TextureSearchPaths"), ("GENERAL", "PresetPath"),
            ("ADDON", "AddonPath"), ("ADDON", "DisabledAddons"), ("SCREENSHOT", "SavePath") })
            config.Set(section, key, original.Get(section, key) ?? throw new InvalidDataException($"组件模板缺少 {section}/{key}。"));
        foreach (string key in new[] { "Font", "EditorFont", "LatinFont" })
            if (original.Get("STYLE", key) is string value) config.Set("STYLE", key, value);
        return config;
    }

    private static ShadeBackupPreview InspectContentArchive(string archivePath, SharpSevenZipExtractor archive)
    {
        string[] entries = archive.ArchiveFileData.Where(entry => !entry.IsDirectory)
            .Select(entry => entry.FileName.Replace('\\', '/')).ToArray();
        string[] manifests = entries.Where(name => Path.GetFileName(name).Equals("manifest.json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name.Count(c => c == '/')).ToArray();
        if (manifests.Length == 0) throw new InvalidDataException("归档缺少内容清单；整目录 ZIP 请使用管理目录恢复入口。");
        string manifestEntry = manifests[0];
        if (manifests.Skip(1).Any(entry => entry.Count(c => c == '/') == manifestEntry.Count(c => c == '/')))
            throw new InvalidDataException("内容归档根目录需要唯一的 manifest.json。");
        string prefix = manifestEntry[..(manifestEntry.Length - "manifest.json".Length)];
        if (entries.Any(entry => !entry.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("内容清单应位于归档根目录或唯一顶层目录。");
        string manifestName = archive.ArchiveFileNames.Single(entry => entry.Replace('\\', '/').Equals(manifestEntry, StringComparison.OrdinalIgnoreCase));
        using var stream = new MemoryStream();
        archive.ExtractFile(manifestName, stream);
        var manifest = JsonSerializer.Deserialize(stream.ToArray(), ShadeJsonContext.Default.ShadeBackupManifest)
            ?? throw new InvalidDataException("备份清单为空。");
        if (manifest.ManifestVersion != 1 || !manifest.HasContent)
            throw new InvalidDataException("内容清单版本无效或未选择任何内容。");
        string[] relative = entries.Select(entry => entry[prefix.Length..]).ToArray();
        int presets = relative.Count(entry => entry.StartsWith("Presets/", StringComparison.OrdinalIgnoreCase) && entry.EndsWith(".ini", StringComparison.OrdinalIgnoreCase));
        int shaders = relative.Count(entry => entry.StartsWith("reshade-shaders/", StringComparison.OrdinalIgnoreCase));
        int screenshots = relative.Count(entry => entry.StartsWith("ScreenShot/", StringComparison.OrdinalIgnoreCase) || entry.StartsWith("Screenshots/", StringComparison.OrdinalIgnoreCase));
        bool config = relative.Contains("ReShade.ini", StringComparer.OrdinalIgnoreCase);
        if ((manifest.IncludesPresets && presets == 0) || (manifest.IncludesShaders && shaders == 0)
            || (manifest.IncludesScreenshots && screenshots == 0) || (manifest.IncludesReShadeIni && !config))
            throw new InvalidDataException("备份清单声明的内容与归档文件不一致。");
        var file = new FileInfo(archivePath);
        return new(archivePath, prefix, manifest, presets, shaders, screenshots, file.Length, file.LastWriteTimeUtc);
    }
}
