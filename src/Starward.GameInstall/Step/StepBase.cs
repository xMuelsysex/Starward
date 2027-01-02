using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using SharpSevenZip;
using SharpSevenZip.Exceptions;
using Starward.Core.HoYoPlay;
using Starward.GameInstall.Model;
using Starward.GameInstall.Service;
using System.Text.Json;

namespace Starward.GameInstall.Step;

internal class StepBase
{

    private bool _completed;

    protected readonly GameInstallContext _context;

    protected readonly HoYoPlayService _hoYoPlayService;

    protected readonly DownloadService _downloadService;

    protected readonly GameConfigService _gameConfigService;

    protected readonly GameResourceService _gameResourceService;

    protected readonly ILogger _stepLogger;

    protected readonly ResiliencePipeline _polly;


    public StepBase(GameInstallContext context, IServiceProvider serviceProvider)
    {
        _context = context;
        _hoYoPlayService = serviceProvider.GetRequiredService<HoYoPlayService>();
        _downloadService = serviceProvider.GetRequiredService<DownloadService>();
        _gameConfigService = serviceProvider.GetRequiredService<GameConfigService>();
        _gameResourceService = serviceProvider.GetRequiredService<GameResourceService>();
        _stepLogger = serviceProvider.GetRequiredService<ILogger<StepBase>>();
        _polly = new ResiliencePipelineBuilder().AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = 2,
            BackoffType = DelayBackoffType.Linear,
            OnRetry = args =>
            {
                if (_context.ExternalProvider is not null)
                {
                    _stepLogger.LogWarning("Operation failed, retry attempt {attempt}. Error: {error}", args.AttemptNumber + 1, Helper.FormatSafeExceptionSummary(args.Outcome.Exception));
                }
                else
                {
                    _stepLogger.LogWarning(args.Outcome.Exception, "Operation failed, retry attempt {attempt}.", args.AttemptNumber + 1);
                }
                return default;
            }
        }).Build();
    }


    protected static void ExtractArchive(SharpSevenZipExtractor archive, string staging, CancellationToken cancellation)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.ArchiveFileData)
        {
            cancellation.ThrowIfCancellationRequested();
            if (entry.IsDirectory && entry.FileName.TrimEnd('/', '\\') is "" or ".") continue;
            string destination = GameFileBatch.Child(staging, entry.FileName);
            if (!entry.IsDirectory && !files.Add(destination))
                throw new InvalidDataException($"Duplicate archive entry: {entry.FileName}");
        }
        if (files.Count == 0) throw new InvalidDataException("The package archive contains no files.");
        archive.FileExtractionStarted += (_, e) => e.Cancel = cancellation.IsCancellationRequested;
        try
        {
            archive.ExtractArchive(staging);
        }
        catch (SharpSevenZipException ex) when (cancellation.IsCancellationRequested)
        {
            throw new OperationCanceledException("Decompression canceled.", ex, cancellation);
        }
        cancellation.ThrowIfCancellationRequested();
        Helper.EnsureUnlinkedTree(staging, cancellation);
        foreach (string path in files)
        {
            cancellation.ThrowIfCancellationRequested();
            if (!File.Exists(path)) throw new InvalidDataException($"Missing extracted file: {path}");
        }
    }


    protected void ExtractComponent(string path, CancellationToken cancellation)
    {
        using var batch = new GameFileBatch(_context.InstallPath, _stepLogger);
        using (var archive = new SharpSevenZipExtractor(path))
        {
            ExtractArchive(archive, batch.StagingPath, cancellation);
        }
        if (File.Exists(Path.Join(batch.StagingPath, Path.GetFileName(path))))
            throw new InvalidDataException("Component output conflicts with its downloaded archive.");
        batch.Publish(cancellation);
        batch.Commit();
        File.Delete(path);
    }


    public bool SkipStep { get; protected set; }



    public async Task ExecuteAsync(CancellationToken cancellation = default)
    {
        if (_completed)
        {
            return;
        }
        string step = GetType().Name;
        using IDisposable? scope = _stepLogger.BeginScope(new Dictionary<string, object?> { ["ExtraContext"] = $"[GameBiz={_context.GameId.GameBiz}, Operation={_context.Operation}, Step={step}]" });
        _stepLogger.LogInformation("Step started.");
        try
        {
            await ExecuteInternalAsync(cancellation).ConfigureAwait(false);
            await PostAsync(cancellation).ConfigureAwait(false);
            _completed = true;
            _stepLogger.LogInformation("Step finished.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (_context.ExternalProvider is not null)
            {
                _stepLogger.LogError("Step failed. Error: {error}", Helper.FormatSafeExceptionSummary(ex));
            }
            else
            {
                _stepLogger.LogError(ex, "Step failed.");
            }
            throw;
        }
    }


    public virtual Task PrepareAsync(CancellationToken cancellation = default)
    {
        return Task.CompletedTask;
    }


    protected virtual Task ExecuteInternalAsync(CancellationToken cancellation = default)
    {
        return Task.CompletedTask;
    }


    protected virtual Task PostAsync(CancellationToken cancellation = default)
    {
        return Task.CompletedTask;
    }



    protected static void CreateDirectoryForFile(string path)
    {
        string? folder = Path.GetDirectoryName(path);
        if (folder is not null)
        {
            Directory.CreateDirectory(folder);
        }
    }


    protected virtual async Task MoveCachedResourceAsync(CancellationToken cancellation = default)
    {
        GameConfig config = _context.GameConfig;

        if (!string.IsNullOrWhiteSpace(config.AudioPackageResDir) && !string.IsNullOrWhiteSpace(config.AudioPackageCacheDir))
        {
            cancellation.ThrowIfCancellationRequested();
            string cacheDir = Path.Join(_context.InstallPath, config.AudioPackageCacheDir);
            if (Directory.Exists(cacheDir))
            {
                string resDir = Path.Join(_context.InstallPath, config.AudioPackageResDir);
                int count = MoveAllFiles(cacheDir, resDir, cancellation);
                if (count > 0)
                {
                    _stepLogger.LogInformation("Moved {count} audio package cache files from {cacheDir} to {resDir}.", count, cacheDir, resDir);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(config.LocalResDir) && !string.IsNullOrWhiteSpace(config.LocalResCacheDir) && !string.IsNullOrWhiteSpace(config.GameResCutDir))
        {
            cancellation.ThrowIfCancellationRequested();
            string resCut = Path.Join(_context.InstallPath, config.GameResCutDir);
            if (File.Exists(resCut))
            {
                int count = 0;
                using var fs = File.OpenRead(resCut);
                var items = JsonSerializer.DeserializeAsyncEnumerable<BlacklistItem>(fs, true, cancellationToken: cancellation);
                await foreach (BlacklistItem? item in items)
                {
                    if (!string.IsNullOrWhiteSpace(item?.FileName))
                    {
                        string target = Path.Join(_context.InstallPath, item.FileName);
                        string source = Path.Join(_context.InstallPath, item.FileName.Replace(config.LocalResDir, config.LocalResCacheDir));
                        if (File.Exists(source) && !File.Exists(target))
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                            File.Move(source, target, true);
                            count++;
                        }
                    }
                }
                if (count > 0)
                {
                    _stepLogger.LogInformation("Moved {count} local resource cache files from {cacheDir} to {resDir}.", count, config.LocalResCacheDir, config.LocalResDir);
                }
            }
        }
    }


    private static int MoveAllFiles(string sourceDir, string targetDir, CancellationToken cancellation = default)
    {
        int count = 0;
        Helper.EnsureUnlinkedTree(sourceDir, cancellation);
        foreach (string source in Directory.GetFiles(sourceDir, "*", Helper.InstallFiles))
        {
            cancellation.ThrowIfCancellationRequested();
            string relative = Path.GetRelativePath(sourceDir, source);
            string target = Path.GetFullPath(Path.Combine(targetDir, relative));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(source, target, true);
            count++;
        }
        return count;
    }


}
