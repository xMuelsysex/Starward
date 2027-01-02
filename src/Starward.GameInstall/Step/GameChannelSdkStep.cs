using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Starward.Core.HoYoPlay;
using Starward.GameInstall.Model;
using Starward.GameInstall.Service;
using System.Text.Json;

namespace Starward.GameInstall.Step;

internal class GameChannelSdkStep : StepBase
{

    private readonly ILogger<GameChannelSdkStep> _logger;

    public GameChannelSdkStep(GameInstallContext context, IServiceProvider serviceProvider)
        : base(context, serviceProvider)
    {
        _logger = serviceProvider.GetRequiredService<ILogger<GameChannelSdkStep>>();
    }



    private GameChannelSDK? _sdk;



    public override async Task PrepareAsync(CancellationToken cancellation)
    {
        _sdk ??= await _hoYoPlayService.GetGameChannelSDKAsync(_context.GameId, cancellation).ConfigureAwait(false);
        if (_sdk is null)
        {
            _logger.LogInformation("SDK resource is null, skip.");
            SkipStep = true;
            return;
        }
        if (_sdk.Version == _context.ConfigIni.SdkVersion)
        {
            if (!string.IsNullOrWhiteSpace(_sdk.PkgVersionFileName))
            {
                string pkg_version = GameFileBatch.FilePath(_context.InstallPath, _sdk.PkgVersionFileName);
                if (File.Exists(pkg_version))
                {
                    try
                    {
                        using FileStream fs = File.OpenRead(pkg_version);
                        bool verified = false;
                        await foreach (var item in JsonSerializer.DeserializeAsyncEnumerable<PkgVersionItem>(fs, true, cancellationToken: cancellation).ConfigureAwait(false))
                        {
                            if (item is null || string.IsNullOrWhiteSpace(item.RemoteName) || string.IsNullOrWhiteSpace(item.MD5))
                                throw new InvalidDataException("Incomplete SDK manifest entry.");
                            string file = GameFileBatch.FilePath(_context.InstallPath, item.RemoteName);
                            if (!await HashService.CheckFileMD5Async(file, item.FileSize, item.MD5, cancellation).ConfigureAwait(false))
                            {
                                _logger.LogInformation("SDK file verification failed, path: {file}.", file);
                                return;
                            }
                            verified = true;
                        }
                        if (!verified) throw new InvalidDataException("Empty SDK manifest.");
                        _logger.LogInformation("SDK is up to date ({version}), skip.", _sdk.Version);
                        SkipStep = true;
                    }
                    catch (Exception ex) when (ex is JsonException or InvalidDataException)
                    {
                        _logger.LogWarning(ex, "Invalid local SDK manifest. Reinstalling the SDK.");
                    }
                }
                else
                {
                    _logger.LogInformation("SDK package version file not found: {file}.", pkg_version);
                }
            }
        }
    }


    protected override async Task ExecuteInternalAsync(CancellationToken cancellation = default)
    {
        if (_sdk is not null)
        {
            long size = _sdk.ChannelSDKPackage.Size;
            string url = _sdk.ChannelSDKPackage.Url;
            string md5 = _sdk.ChannelSDKPackage.MD5;
            _context.ClearProgress();
            _context.NetworkTotalBytes = size;
            _context.StorageTotalBytes = size;
            _context.Step = RunnerStep.Downloading;
            _context.ProgressDisplay = ProgressDisplay.NetworkSpeed | ProgressDisplay.NetworkBytes;
            _logger.LogInformation("Start downloading GameChannelSDK {version}, size: {size} bytes.", _sdk.Version, size);

            string path = GameFileBatch.FilePath(_context.InstallPath, Helper.GetUrlFileName(url));
            await _polly.ExecuteAsync(async token =>
            {
                await _downloadService.DownloadVerifiedAsync(path, path, url, size, md5, _context, token).ConfigureAwait(false);
            }, cancellation).ConfigureAwait(false);

            _context.Step = RunnerStep.Decompressing;
            _logger.LogInformation("Extracting GameChannelSDK.");
            ExtractComponent(path, cancellation);

            _context.ConfigIni.SdkVersion = _sdk.Version;
            _logger.LogInformation("Updated GameChannelSDK to version {version}.", _sdk.Version);
        }
    }

}
