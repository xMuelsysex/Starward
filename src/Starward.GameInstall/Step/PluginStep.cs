using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Starward.Core.HoYoPlay;
using Starward.GameInstall.Service;
using System.Diagnostics;
using System.IO.Compression;

namespace Starward.GameInstall.Step;

internal class PluginStep : StepBase
{

    private readonly ILogger<PluginStep> _logger;

    public PluginStep(GameInstallContext context, IServiceProvider serviceProvider) : base(context, serviceProvider)
    {
        _logger = serviceProvider.GetRequiredService<ILogger<PluginStep>>();
    }


    private List<GamePlugin>? _plugins;

    private readonly HashSet<GamePlugin> _completed = new();



    public override async Task PrepareAsync(CancellationToken cancellation = default)
    {
        GamePluginRelease? release = await _hoYoPlayService.GetGamePluginAsync(_context.GameId, cancellation).ConfigureAwait(false);
        if (release is null)
        {
            SkipStep = true;
        }
        else
        {
            List<GamePlugin> plugins = new();
            foreach (var item in release.Plugins)
            {
                if (item.PluginPackage.Url.Contains("DXSETUP", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                plugins.Add(item);
            }
            if (plugins.Count > 0)
            {
                _plugins = plugins;
                _logger.LogInformation("Found {count} plugin(s) to install.", plugins.Count);
            }
            else
            {
                SkipStep = true;
            }
        }
    }




    protected override async Task ExecuteInternalAsync(CancellationToken cancellation = default)
    {
        if (_plugins is null)
        {
            return;
        }
        _context.ClearProgress();
        _context.ProgressDisplay = ProgressDisplay.NetworkSpeed | ProgressDisplay.NetworkBytes;
        _context.NetworkTotalBytes = _plugins.Sum(x => x.PluginPackage.Size);

        foreach (GamePlugin plugin in _plugins)
        {
            cancellation.ThrowIfCancellationRequested();
            long size = plugin.PluginPackage.Size;
            if (_completed.Contains(plugin))
            {
                _context.AddNetworkBytes(size);
                continue;
            }
            string key = $"plugin_{plugin.PluginId}_version";
            try
            {
                _context.Step = RunnerStep.Verifying;
                bool commandInstalled = string.IsNullOrWhiteSpace(plugin.PluginPackage.Command)
                    || _context.ConfigIni.Settings.GetValueOrDefault(key) == plugin.Version;
                if (commandInstalled && await GameResourceService.VerifyPluginAsync(_context.InstallPath, plugin.PluginPackage, cancellation).ConfigureAwait(false))
                {
                    _context.AddNetworkBytes(size);
                    _context.ConfigIni.Settings[key] = plugin.Version;
                    _logger.LogInformation("Plugin {pluginId} verify successfully, skip.", plugin.PluginId);
                    continue;
                }
                _context.Step = RunnerStep.Downloading;
                string path = GameFileBatch.FilePath(_context.InstallPath, Helper.GetUrlFileName(plugin.PluginPackage.Url));
                _logger.LogInformation("Start installing plugin {pluginId}, version {version}, size: {size} bytes.", plugin.PluginId, plugin.Version, size);
                await _polly.ExecuteAsync(async token =>
                {
                    await _downloadService.DownloadVerifiedAsync(path, path, plugin.PluginPackage.Url, size, plugin.PluginPackage.MD5, _context, token).ConfigureAwait(false);
                }, cancellation).ConfigureAwait(false);

                _context.Step = RunnerStep.Decompressing;
                using (var batch = new GameFileBatch(_context.InstallPath, _logger))
                {
                    ZipFile.ExtractToDirectory(path, batch.StagingPath);
                    if (!GameFileBatch.SourceFiles(batch.StagingPath, cancellation).Any())
                        throw new InvalidDataException("Plugin archive contains no files.");
                    if (File.Exists(Path.Join(batch.StagingPath, Path.GetFileName(path))))
                        throw new InvalidDataException("Plugin output conflicts with its downloaded archive.");
                    batch.Publish(cancellation);
                    batch.Commit();
                }

                string command = plugin.PluginPackage.Command;
                if (!string.IsNullOrWhiteSpace(command))
                {
                    string exe, arg;
                    int space = command.IndexOf(' ');
                    if (space > 0)
                    {
                        exe = command.Substring(0, space);
                        arg = command.Substring(space + 1);
                    }
                    else
                    {
                        exe = command;
                        arg = "";
                    }
                    exe = Path.GetFullPath(Path.Join(_context.InstallPath, exe));
                    arg = arg.Trim();
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = exe,
                        Arguments = arg,
                        WorkingDirectory = _context.InstallPath,
                        CreateNoWindow = true,
                    };
                    cancellation.ThrowIfCancellationRequested();
                    using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start plugin {plugin.PluginId}.");
                    // 等安装器退出后才能交还目录，防止恢复任务并发执行同一安装命令。
                    await process.WaitForExitAsync().ConfigureAwait(false);
                    if (process.ExitCode != 0)
                    {
                        throw new InvalidOperationException($"Plugin {plugin.PluginId} exited with code {process.ExitCode}.");
                    }
                }

                _context.ConfigIni.Settings[key] = plugin.Version;
                _completed.Add(plugin);
                File.Delete(path);
                cancellation.ThrowIfCancellationRequested();
                _logger.LogInformation("Plugin {pluginId} installed, version {version}.", plugin.PluginId, plugin.Version);
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or GameFileRollbackException) && _context.Operation != GameInstallOperation.UpdatePlugin)
            {
                _logger.LogError(ex, "Install plugin {pluginId} failed.", plugin.PluginId);
            }
        }
    }


}