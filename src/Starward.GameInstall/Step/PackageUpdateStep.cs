using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Starward.Core.HoYoPlay;
using Starward.GameInstall.Model;
using Starward.GameInstall.Service;
using System.Text.Json;

namespace Starward.GameInstall.Step;

internal class PackageUpdateStep : PackageStepBase
{

    private readonly ILogger<PackageUpdateStep> _logger;

    public PackageUpdateStep(GameInstallContext context, IServiceProvider serviceProvider) : base(context, serviceProvider)
    {
        _logger = serviceProvider.GetRequiredService<ILogger<PackageUpdateStep>>();
    }


    private GamePackage _package;

    private List<GamePackageFile> _gamePackages;

    private List<GamePackageFile> _audioPackages;

    private List<GamePackageFile> _packageFiles;



    public override async Task PrepareAsync(CancellationToken cancellation = default)
    {
        if (_context.GameConfig.DefaultDownloadMode is not DownloadMode.DOWNLOAD_MODE_FILE)
        {
            _logger.LogWarning("Not support download mode DOWNLOAD_MODE_FILE.");
            throw new NotSupportedException($"Game ({_context.GameId.Id}, {_context.GameId.GameBiz}) not support download mode DOWNLOAD_MODE_FILE.");
        }
        _package ??= (await _hoYoPlayService.GetGamePackageAsync(_context.GameId, cancellation).ConfigureAwait(false)).EnsureNotNull(_context.GameId);
        if (_package.Main is null)
        {
            _logger.LogWarning("Main package resource is null.");
            throw new NotSupportedException($"Main package resource of game ({_context.GameId.Id}, {_context.GameId.GameBiz}) is null.");
        }
        string? localVersion = _context.ConfigIni.GameVersion?.ToString();
        GamePackageResource resource = _package.Main.Patches?.FirstOrDefault(x => x.Version == localVersion) ?? _package.Main.Major
            ?? throw new InvalidDataException("No matching game update package.");
        (_gamePackages, _audioPackages) = GameResourceService.GetDownloadPackageFiles(resource, _context.AudioLanguage);
        _packageFiles = CollectPackages(_gamePackages, _audioPackages);
        _logger.LogInformation("Update package resource version: {version}, file count: {count}.", resource.Version, _packageFiles.Count);
    }



    protected override async Task ExecuteInternalAsync(CancellationToken cancellation = default)
    {
        await MoveCachedResourceAsync(cancellation).ConfigureAwait(false);

        long totalSize = _packageFiles.Sum(x => x.Size);

        _context.ClearProgress();
        _context.Step = RunnerStep.Downloading;
        _context.ProgressDisplay = ProgressDisplay.NetworkSpeed | ProgressDisplay.NetworkBytes;
        _context.NetworkTotalBytes = totalSize;
        _logger.LogInformation("Start downloading {count} package files, total: {totalSize} bytes.", _packageFiles.Count, totalSize);

        await _polly.ForEachAsync(_packageFiles, _context.DownloadParallelism, cancellation, async (item, token) =>
        {
            string path = GetPackagePath(item.Url);
            await DownloadFileAndVerifyAsync(path, item.Url, item.Size, item.MD5, token).ConfigureAwait(false);
        }).ConfigureAwait(false);

        _context.ClearProgress();
        _context.Step = RunnerStep.Patching;
        _context.ProgressDisplay = ProgressDisplay.Progress;
        var manifest = _context.PackageManifest ?? throw new InvalidOperationException("The repair manifest is unavailable.");
        using var batch = new GameFileBatch(_context.InstallPath, _logger);
        var completed = new List<PatchPlan>();
        var removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var protect = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await StagePackageAsync(_gamePackages).ConfigureAwait(false);
        foreach (GamePackageFile package in _audioPackages)
        {
            await StagePackageAsync([package]).ConfigureAwait(false);
        }

        ValidateOutput(batch.StagingPath, _packageFiles);
        protect.Add(Path.Join(_context.InstallPath, "config.ini"));
        foreach (string name in _context.PackageManifestFiles!.Keys)
        {
            protect.Add(Path.Join(_context.InstallPath, name));
            File.Delete(Path.Join(batch.StagingPath, name));
        }
        foreach (var package in _packageFiles) protect.Add(GetPackagePath(package.Url));
        removed.RemoveWhere(path => protect.Contains(path) || manifest.ContainsKey(path) || Directory.Exists(path)
            || File.Exists(Path.Join(batch.StagingPath, Path.GetRelativePath(_context.InstallPath, path))));
        batch.Publish(cancellation, removed.Select(path => Path.GetRelativePath(_context.InstallPath, path)));
        batch.Commit();
        foreach (var path in removed) HardLinkService.DeleteGameFileItem(path);
        foreach (var plan in completed)
        {
            await HardLinkService.InsertGameFileItemAsync(_context.GameId, plan.Target, plan.Size, plan.MD5).ConfigureAwait(false);
        }

        async Task StagePackageAsync(List<GamePackageFile> files)
        {
            double ratio = files.Sum(x => x.Size) / (double)totalSize / 2;
            await ExtractPackagesAsync(files, batch.StagingPath, ratio, cancellation).ConfigureAwait(false);
            await StagePatchesAsync(batch.StagingPath, manifest, completed, removed, protect, ratio, cancellation).ConfigureAwait(false);
        }

        _context.ClearProgress();
        _context.Step = RunnerStep.Cleaning;
        _context.ProgressDisplay = ProgressDisplay.None;
        DeletePackageFiles(_packageFiles);
    }



    protected override Task PostAsync(CancellationToken cancellation = default)
    {
        if (_package.Main.Major is not null && Version.TryParse(_package.Main.Major.Version, out Version? version))
        {
            _context.ConfigIni.GameVersion = version;
            _logger.LogInformation("Set game version to {version}.", version);
        }
        _context.ConfigIni.Settings.Remove("predownload");
        return Task.CompletedTask;
    }


    private sealed record PatchPlan(DiffMapItem Item, string? Source, string Target, string Patch,
        string Output, long Size, string MD5, bool CanRepair);


    private async Task StagePatchesAsync(string staging, IReadOnlyDictionary<string, PkgVersionItem> manifest,
        List<PatchPlan> completed, HashSet<string> removed, HashSet<string> protect, double ratio, CancellationToken cancellation)
    {
        List<PatchPlan> plans = await ReadPatchPlansAsync(staging, manifest, cancellation).ConfigureAwait(false);
        protect.UnionWith(plans.Select(p => p.Target));
        double start = _context.PercentProgress;
        int processed = 0;

        // 所有补丁只读旧安装目录。先完成整批计算，再移动任何一个源文件。
        await Parallel.ForEachAsync(plans, new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, _context.PatchParallelism),
            CancellationToken = cancellation,
        }, async (plan, token) =>
        {
            bool success = await StagePatchAsync(plan, token).ConfigureAwait(false);
            lock (completed)
            {
                if (success)
                {
                    completed.Add(plan);
                    if (plan.Source is not null) removed.Add(plan.Source);
                }
                else if (plan.Source is not null) protect.Add(plan.Source);
                _context.PercentProgress = start + ratio * ++processed / plans.Count;
            }
        }).ConfigureAwait(false);

        foreach (var plan in plans) File.Delete(plan.Patch);
        string delete = Path.Join(staging, "deletefiles.txt");
        if (File.Exists(delete))
        {
            foreach (string line in await File.ReadAllLinesAsync(delete, cancellation).ConfigureAwait(false))
            {
                if (!string.IsNullOrWhiteSpace(line)) removed.Add(GameFileBatch.Child(_context.InstallPath, line));
            }
            File.Delete(delete);
        }

        _context.PercentProgress = start + ratio;
    }


    private async Task<List<PatchPlan>> ReadPatchPlansAsync(string staging,
        IReadOnlyDictionary<string, PkgVersionItem> manifest, CancellationToken cancellation)
    {
        List<DiffMapItem> items = [];
        string legacy = Path.Join(staging, "hdifffiles.txt");
        if (File.Exists(legacy))
        {
            using (var input = File.OpenRead(legacy))
            {
                await foreach (var entry in JsonSerializer.DeserializeAsyncEnumerable<HDiffFile>(input, true, cancellationToken: cancellation).ConfigureAwait(false))
                {
                    if (string.IsNullOrWhiteSpace(entry?.RemoteName)) throw new InvalidDataException("Invalid HDiff file name.");
                    items.Add(new DiffMapItem
                    {
                        SourceFileName = entry.RemoteName,
                        TargetFileName = entry.RemoteName,
                        PatchFileName = entry.RemoteName + ".hdiff",
                    });
                }
            }
            File.Delete(legacy);
        }
        string mapPath = Path.Join(staging, "hdiffmap.json");
        if (File.Exists(mapPath))
        {
            string content = await File.ReadAllTextAsync(mapPath, cancellation).ConfigureAwait(false);
            var map = JsonSerializer.Deserialize<DiffMap>(content);
            items.AddRange(map?.DiffMapItems ?? throw new InvalidDataException("Invalid HDiff map."));
            File.Delete(mapPath);
        }

        var plans = new List<PatchPlan>(items.Count);
        var outputs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            cancellation.ThrowIfCancellationRequested();
            if (item is null || string.IsNullOrWhiteSpace(item.TargetFileName) || string.IsNullOrWhiteSpace(item.PatchFileName))
                throw new InvalidDataException("Invalid patch entry.");
            string target = GameFileBatch.FilePath(_context.InstallPath, item.TargetFileName);
            string output = GameFileBatch.FilePath(staging, item.TargetFileName);
            if (!outputs.Add(output)) throw new InvalidDataException($"Duplicate patch target: {target}");
            manifest.TryGetValue(target, out var expected);
            string md5 = expected?.MD5 ?? item.TargetFileMd5;
            long size = expected?.FileSize ?? item.TargetFileSize;
            if (string.IsNullOrWhiteSpace(md5) || size < 0 || (!string.IsNullOrWhiteSpace(item.TargetFileMd5)
                && (!md5.Equals(item.TargetFileMd5, StringComparison.OrdinalIgnoreCase) || size != item.TargetFileSize)))
                throw new InvalidDataException($"Missing or inconsistent target metadata: {target}");
            string? source = string.IsNullOrWhiteSpace(item.SourceFileName) ? null
                : GameFileBatch.FilePath(_context.InstallPath, item.SourceFileName);
            string patch = GameFileBatch.FilePath(staging, item.PatchFileName);
            plans.Add(new(item, source, target, patch, output, size, md5, expected is not null));
        }
        if (plans.Any(plan => outputs.Contains(plan.Patch)))
            throw new InvalidDataException("A patch input is also a patch target.");
        return plans;
    }


    private async Task<bool> StagePatchAsync(PatchPlan plan, CancellationToken token)
    {
        if (File.Exists(plan.Output))
        {
            if (await HashService.CheckFileMD5Async(plan.Output, plan.Size, plan.MD5, token).ConfigureAwait(false)) return true;
            throw new InvalidDataException($"Patch output conflicts with extracted data: {plan.Target}");
        }
        if (await HashService.CheckFileMD5Async(plan.Target, plan.Size, plan.MD5, token).ConfigureAwait(false)) return true;

        string temporary = plan.Output + $".{Guid.NewGuid():N}.tmp";
        try
        {
            var item = plan.Item;
            if (!string.IsNullOrWhiteSpace(item.SourceFileMd5)
                && (plan.Source is null || !await HashService.CheckFileMD5Async(plan.Source, item.SourceFileSize, item.SourceFileMd5, token).ConfigureAwait(false)))
                throw new InvalidDataException("Patch source verification failed.");
            if (!string.IsNullOrWhiteSpace(item.PatchFileMd5)
                && !await HashService.CheckFileMD5Async(plan.Patch, item.PatchFileSize, item.PatchFileMd5, token).ConfigureAwait(false))
                throw new InvalidDataException("Patch input verification failed.");

            Directory.CreateDirectory(Path.GetDirectoryName(plan.Output)!);
            using (var source = plan.Source is null ? null : File.OpenRead(plan.Source))
            using (var diff = File.OpenRead(plan.Patch))
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                await HPatch.HPatch.TryPatchAsync(source, diff, output, token).ConfigureAwait(false);
            }
            if (!await HashService.CheckFileMD5Async(temporary, plan.Size, plan.MD5, token).ConfigureAwait(false))
                throw new FileMD5FailedException(plan.Target, plan.MD5);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, plan.Output);
            return true;
        }
        catch (Exception ex) when (plan.CanRepair && ex is not OperationCanceledException)
        {
            token.ThrowIfCancellationRequested();
            _logger.LogWarning(ex, "Patch failed. Keeping the original for the repair step: {Target}.", plan.Target);
            return false;
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
