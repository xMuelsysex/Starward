using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.GameInstall.Model;
using Starward.GameInstall.Service;
using System.Text.Json;

namespace Starward.GameInstall.Step;

internal class PackageRepairStep : PackageStepBase
{

    private readonly ILogger<PackageRepairStep> _logger;

    public PackageRepairStep(GameInstallContext context, IServiceProvider serviceProvider) : base(context, serviceProvider)
    {
        _logger = serviceProvider.GetRequiredService<ILogger<PackageRepairStep>>();
    }



    private GamePackage _package;

    private string _urlPrefix;

    private List<PkgVersionItem> _pkgItems;

    private List<PkgVersionItem> _repairPkgItems;



    public override async Task PrepareAsync(CancellationToken cancellation = default)
    {
        if (_context.GameConfig.DefaultDownloadMode is not DownloadMode.DOWNLOAD_MODE_FILE)
        {
            _logger.LogWarning("Not support download mode DOWNLOAD_MODE_FILE.");
            throw new NotSupportedException($"Game ({_context.GameId.Id}, {_context.GameId.GameBiz}) not support download mode DOWNLOAD_MODE_FILE.");
        }
        _package ??= (await _hoYoPlayService.GetGamePackageAsync(_context.GameId, cancellation).ConfigureAwait(false)).EnsureNotNull(_context.GameId);
        if (string.IsNullOrWhiteSpace(_package.Main.Major?.ResListUrl))
        {
            _logger.LogWarning("ResListUrl is null or empty.");
            throw new NotSupportedException($"ResListUrl of game ({_context.GameId.Id}, {_context.GameId.GameBiz}) is null or empty.");
        }
        _urlPrefix = _package.Main.Major.ResListUrl;
        var items = await DownloadAndParsePkgVersionAsync(_context.AudioLanguage, cancellation).ConfigureAwait(false);
        var manifest = new Dictionary<string, PkgVersionItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            cancellation.ThrowIfCancellationRequested();
            string target = GameFileBatch.Child(_context.InstallPath, item.RemoteName);
            if (!manifest.TryAdd(target, item) && (manifest[target].FileSize != item.FileSize
                || !string.Equals(manifest[target].MD5, item.MD5, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"Conflicting package records for {item.RemoteName}.");
        }
        _context.PackageManifest = manifest;
        _pkgItems = [.. manifest.Values];
    }



    private async Task<List<PkgVersionItem>> DownloadAndParsePkgVersionAsync(AudioLanguage audio, CancellationToken cancellationToken = default)
    {
        List<string> pkgs = ["pkg_version"];
        if (audio.HasFlag(AudioLanguage.Chinese))
        {
            pkgs.Add("Audio_Chinese_pkg_version");
        }
        if (audio.HasFlag(AudioLanguage.English))
        {
            pkgs.Add("Audio_English(US)_pkg_version");
        }
        if (audio.HasFlag(AudioLanguage.Japanese))
        {
            pkgs.Add("Audio_Japanese_pkg_version");
        }
        if (audio.HasFlag(AudioLanguage.Korean))
        {
            pkgs.Add("Audio_Korean_pkg_version");
        }

        List<PkgVersionItem> list = new();
        var snapshots = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        _logger.LogInformation("Start downloading {count} package version files.", pkgs.Count);
        await _polly.ForEachAsync(pkgs, cancellationToken, async (item, token) =>
        {
            string url = $"{_urlPrefix}/{item}";
            using var stream = new MemoryStream();
            await _downloadService.DownloadToStreamAsync(url, stream, null, token).ConfigureAwait(false);
            stream.Position = 0;
            var records = await JsonSerializer.DeserializeAsyncEnumerable<PkgVersionItem>(stream, true, null, token)
                .ToListAsync(token).ConfigureAwait(false);
            if (records.Count == 0 || records.Any(x => x is null || string.IsNullOrWhiteSpace(x.RemoteName)
                || string.IsNullOrWhiteSpace(x.MD5) || x.FileSize < 0))
                throw new InvalidDataException($"Invalid or empty package manifest: {item}");
            lock (list)
            {
                list.AddRange(records.OfType<PkgVersionItem>());
                snapshots.Add(item, stream.ToArray());
            }
        }).ConfigureAwait(false);
        _context.PackageManifestFiles = snapshots;
        return list;
    }



    protected override async Task ExecuteInternalAsync(CancellationToken cancellation = default)
    {
        await MoveCachedResourceAsync(cancellation).ConfigureAwait(false);

        if (_repairPkgItems is null)
        {
            _context.ClearProgress();
            _context.Step = RunnerStep.Verifying;
            _context.ProgressDisplay = ProgressDisplay.StorageBytes;
            _context.StorageTotalBytes = _pkgItems.Sum(x => x.FileSize);
            _logger.LogInformation("Start verifying {count} package files.", _pkgItems.Count);

            await _polly.ForEachAsync(_pkgItems, _context.DownloadParallelism, cancellation, async (item, token) =>
            {
                if (!item.IsFinished)
                {
                    string path = GameFileBatch.FilePath(_context.InstallPath, item.RemoteName);
                    item.IsFinished = await HashService.CheckFileMD5Async(path, item.FileSize, item.MD5, token).ConfigureAwait(false);
                }
                _context.AddStorageBytes(item.FileSize);
            }).ConfigureAwait(false);
            _repairPkgItems = _pkgItems;
            _logger.LogInformation("{repairCount} of {total} files need repair.", _repairPkgItems.Count(x => !x.IsFinished), _pkgItems.Count);
        }

        _context.ClearProgress();
        _context.Step = RunnerStep.Downloading;
        _context.ProgressDisplay = ProgressDisplay.NetworkSpeed | ProgressDisplay.NetworkBytes | ProgressDisplay.StorageBytes;
        _context.NetworkTotalBytes = _repairPkgItems.Sum(x => x.FileSize);
        _context.StorageTotalBytes = _repairPkgItems.Sum(x => x.FileSize);
        _logger.LogInformation("Start downloading {count} repair files, total: {totalSize} bytes.", _repairPkgItems.Count, _context.NetworkTotalBytes);
        await _polly.ForEachAsync(_repairPkgItems, _context.DownloadParallelism, cancellation, async (item, token) =>
        {
            if (item.IsFinished)
            {
                _context.AddNetworkBytes(item.FileSize);
                _context.AddStorageBytes(item.FileSize);
                return;
            }
            string path = GameFileBatch.FilePath(_context.InstallPath, item.RemoteName);
            string url = $"{_urlPrefix}/{item.RemoteName}";
            await DownloadFileAndVerifyAsync(path, url, item.FileSize, item.MD5, token).ConfigureAwait(false);
            item.IsFinished = true;
        }).ConfigureAwait(false);
    }



    protected override async Task PostAsync(CancellationToken cancellation = default)
    {
        using var batch = new GameFileBatch(_context.InstallPath, _logger);
        foreach (var (name, bytes) in _context.PackageManifestFiles!)
        {
            await File.WriteAllBytesAsync(Path.Join(batch.StagingPath, name), bytes, cancellation).ConfigureAwait(false);
        }
        batch.Publish(cancellation);
        batch.Commit();
        _context.PackageManifestFiles = null;
        _context.PackageManifest = null;
        if (_package.Main.Major is not null && Version.TryParse(_package.Main.Major.Version, out Version? version))
        {
            _context.ConfigIni.GameVersion = version;
            _logger.LogInformation("Set game version to {version}.", version);
        }
    }

}
