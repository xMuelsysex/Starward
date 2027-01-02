using SharpCompress.Archives;
using SharpCompress.Archives.SevenZip;
using SharpCompress.Common;
using SharpCompress.Readers;
using Starward.Setup.Core;
using System.Reflection;

namespace Starward.Setup.Services;

public class InstallService : DownloadService
{


    public bool FullPackage { get; private set; }

    public long TotalSize { get; private set; }

    public int TotalCount { get; private set; }

    public string AppVersion { get; set; }




    public ReleaseInfoDetail ReleaseInfo { get; protected set; }

    public ReleaseManifest ReleaseManifest { get; protected set; }




    public async Task PrepareManifestAsync(CancellationToken cancellation = default)
    {
        using Stream? stream = typeof(InstallService).Assembly.GetManifestResourceStream("Starward.Setup.Assets.Starward.7z");
        if (stream is not null)
        {
            using var archive = SevenZipArchive.OpenArchive(stream);
            TotalSize = archive.TotalUncompressedSize;
            TotalCount = archive.Entries.Count(x => !x.IsDirectory);
            FullPackage = true;
            AppVersion = typeof(InstallService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        }
        else if (ReleaseInfo is null || ReleaseManifest is null)
        {
            ReleaseInfo = await GetReleaseInfoAsync(false, cancellation).ConfigureAwait(false);
            ReleaseManifest = await GetReleaseManifestAsync(ReleaseInfo.ManifestUrl, cancellation).ConfigureAwait(false);
            TotalSize = ReleaseManifest.Size + new FileInfo(Environment.ProcessPath!).Length;
            AppVersion = ReleaseManifest.Version;
        }
    }




    public async Task InstallAsync(string installFolder, IProgress<ProgressReport>? progress = null, CancellationToken cancellation = default)
    {
        installFolder = SetupApplicationService.NormalizeInstallFolder(installFolder);
        await PrepareManifestAsync(cancellation);
        if (FullPackage)
            await ExtractAsync(installFolder, progress, cancellation);
        else
            await DownloadAsync(installFolder, cancellation);
        cancellation.ThrowIfCancellationRequested();
        CopySetupFile(installFolder);
        RegistryHelper.WriteUninstallInfo(installFolder, AppVersion, TotalSize);
        RegistryHelper.WriteUrlProtocol(installFolder);
        await SetupApplicationService.CompleteInstallAsync(installFolder, cancellation);
        await PackageService.RegisterAsync(installFolder, cancellation);
    }

    private async Task DownloadAsync(string installFolder, CancellationToken cancellation)
    {
        RecreateHttpClient();
        TotalBytes = ReleaseManifest.Size;
        DownloadBytes = 0;

        Directory.CreateDirectory(installFolder);
        foreach (string file in Directory.GetFiles(installFolder, "*", SetupApplicationService.InstallFiles))
            File.SetAttributes(file, FileAttributes.Normal);

        await Parallel.ForEachAsync(ReleaseManifest.Files, cancellation, async (releaseFile, token) =>
        {
            await RetryHelper.ExecuteAsync(async (ct) => await DownloadManifestFileAsync(installFolder, releaseFile, ct).ConfigureAwait(false), token).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }




    private async Task DownloadManifestFileAsync(string installFolder, ReleaseFile releaseFile, CancellationToken cancellation = default)
    {
        string filePath = Path.Combine(installFolder, releaseFile.Path);
        if (await CheckFileHashAsync(filePath, releaseFile.Hash, releaseFile.Size, cancellation).ConfigureAwait(false))
        {
            Interlocked.Add(ref _downloadBytes, releaseFile.Size);
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            string path_tmp = filePath + ".tmp";
            string url = ReleaseManifest.UrlPrefix + releaseFile.Id + (releaseFile.UrlSuffix ?? ReleaseManifest.UrlSuffix);
            await DownloadZstdFileAsync(url, path_tmp, releaseFile.Size, cancellation).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            if (await CheckFileHashAsync(path_tmp, releaseFile.Hash, releaseFile.Size, cancellation).ConfigureAwait(false))
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
                File.Move(path_tmp, filePath);
            }
            else
            {
                File.Delete(path_tmp);
                Interlocked.Add(ref _downloadBytes, -releaseFile.Size);
                throw new Exception($"Checksum failed: {filePath}");
            }
        }
    }



    private async Task ExtractAsync(string installFolder, IProgress<ProgressReport>? progress, CancellationToken cancellation)
    {
        using Stream? stream = typeof(InstallService).Assembly.GetManifestResourceStream("Starward.Setup.Assets.Starward.7z");
        if (stream is null)
        {
            throw new NotSupportedException("Extracting is only supported for the full package.");
        }

        Directory.CreateDirectory(installFolder);
        string[] files = Directory.GetFiles(installFolder, "*", SetupApplicationService.InstallFiles);
        foreach (string file in files)
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        using var archive = SevenZipArchive.OpenArchive(stream, new ReaderOptions { Progress = progress });
        await Task.Run(() => archive.WriteToDirectory(installFolder), cancellation).ConfigureAwait(false);

        RegistryHelper.WriteUninstallInfo(installFolder, AppVersion, TotalSize);
        RegistryHelper.WriteUrlProtocol(installFolder);
    }



}
