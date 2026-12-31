using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SharpSevenZip;
using SharpSevenZip.Exceptions;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.GameInstall.Service;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace Starward.GameInstall.Step;

internal class PackageStepBase : StepBase
{

    private static readonly Regex ExternalTempSuffixRegex = new(@"^\.\d+_(?:[0-9a-f]{32}|unknown)\.tmp$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly ILogger<PackageStepBase> _logger;

    public PackageStepBase(GameInstallContext context, IServiceProvider serviceProvider) : base(context, serviceProvider)
    {
        _logger = serviceProvider.GetRequiredService<ILogger<PackageStepBase>>();
    }


    protected string GetPackagePath(string url)
    {
        string name = _context.ExternalPackage is null ? Helper.GetUrlFileName(url) : UrlFileName.GetFromUrlPath(url);
        return Path.Join(_context.InstallPath, name);
    }


    internal static string GetExternalTempPackageFileName(string fileName, long size, string md5)
    {
        string normalizedMd5 = string.IsNullOrWhiteSpace(md5) ? "unknown" : md5.Trim().ToLowerInvariant();
        return $"{fileName}.{size}_{normalizedMd5}.tmp";
    }


    private string GetTempPackagePath(string path, long size, string md5)
    {
        if (_context.ExternalPackage is null)
        {
            return path + ".tmp";
        }
        string fileName = Path.GetFileName(path);
        return Path.Join(_context.InstallPath, GetExternalTempPackageFileName(fileName, size, md5));
    }


    private void CleanupStaleExternalTempFiles(string path, string? keepTempPath)
    {
        string legacyTemp = path + ".tmp";
        if (File.Exists(legacyTemp) && !string.Equals(legacyTemp, keepTempPath, StringComparison.OrdinalIgnoreCase))
        {
            TryDeleteExternalTempFile(legacyTemp);
        }
        string? directory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return;
        }
        string fileName = Path.GetFileName(path);
        string pattern = fileName + ".*.tmp";
        string[] candidates;
        try
        {
            candidates = Directory.GetFiles(directory, pattern, SearchOption.TopDirectoryOnly);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Failed to enumerate stale temporary package files for {file}. Error: {error}", fileName, Helper.FormatSafeExceptionSummary(ex));
            return;
        }
        foreach (string candidate in candidates)
        {
            if (string.Equals(candidate, keepTempPath, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            string candidateName = Path.GetFileName(candidate);
            if (!candidateName.StartsWith(fileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            string suffix = candidateName[fileName.Length..];
            if (ExternalTempSuffixRegex.IsMatch(suffix))
            {
                TryDeleteExternalTempFile(candidate);
            }
        }
    }


    private void TryDeleteExternalTempFile(string tempPath)
    {
        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Failed to delete stale temporary package file {file}. Error: {error}", Path.GetFileName(tempPath), Helper.FormatSafeExceptionSummary(ex));
        }
    }


    protected async Task DownloadFileAndVerifyAsync(string path, string url, long size, string md5, CancellationToken cancellation = default)
    {
        if (_context.ExternalPackage is null)
        {
            if (await HashService.CheckFileMD5Async(path, size, md5, cancellation).ConfigureAwait(false))
            {
                _context.AddNetworkBytes(size);
                _context.AddStorageBytes(size);
                return;
            }
            string path_tmp = path + ".tmp";
            await _downloadService.DownloadToFileAsync(path_tmp, url, size, _context, cancellation).ConfigureAwait(false);
            try
            {
                if (!await HashService.CheckFileMD5Async(path_tmp, size, md5, cancellation).ConfigureAwait(false))
                {
                    File.Delete(path_tmp);
                    throw new FileMD5FailedException(path_tmp, md5);
                }
                File.Move(path_tmp, path, true);
            }
            catch
            {
                _context.AddNetworkBytes(-size);
                _context.AddStorageBytes(-size);
                throw;
            }
            return;
        }

        string fileName = Path.GetFileName(path);
        string tempPath = GetTempPackagePath(path, size, md5);

        if (File.Exists(path))
        {
            if (await HashService.CheckFileMD5Async(path, size, md5, cancellation).ConfigureAwait(false))
            {
                CleanupStaleExternalTempFiles(path, keepTempPath: null);
                _context.AddNetworkBytes(size);
                _context.AddStorageBytes(size);
                return;
            }
            _logger.LogWarning("Existing external package file failed MD5 verification and will be redownloaded, file: {file}, expectedSize: {size}, expectedMd5: {md5}.", fileName, size, md5);
            File.Delete(path);
        }

        CleanupStaleExternalTempFiles(path, keepTempPath: tempPath);

        if (File.Exists(tempPath) && new FileInfo(tempPath).Length >= size)
        {
            if (await HashService.CheckFileMD5Async(tempPath, size, md5, cancellation).ConfigureAwait(false))
            {
                File.Move(tempPath, path, true);
                _context.AddNetworkBytes(size);
                _context.AddStorageBytes(size);
                return;
            }
            _logger.LogWarning("Existing external temporary package file failed MD5 verification and will be deleted, file: {file}, expectedMd5: {md5}.", Path.GetFileName(tempPath), md5);
            File.Delete(tempPath);
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            bool resumed = File.Exists(tempPath) && new FileInfo(tempPath).Length > 0;
            try
            {
                await _downloadService.DownloadToFileAsync(tempPath, url, size, _context, cancellation).ConfigureAwait(false);
            }
            catch (HttpRequestException ex) when (resumed && attempt == 0 && ex.StatusCode is HttpStatusCode.RequestedRangeNotSatisfiable)
            {
                _logger.LogWarning("Resuming external temporary package file returned HTTP 416; deleting temporary file and redownloading, file: {file}.", Path.GetFileName(tempPath));
                File.Delete(tempPath);
                continue;
            }

            if (await HashService.CheckFileMD5Async(tempPath, size, md5, cancellation).ConfigureAwait(false))
            {
                File.Move(tempPath, path, true);
                return;
            }

            _context.AddNetworkBytes(-size);
            _context.AddStorageBytes(-size);
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
            if (resumed && attempt == 0)
            {
                _logger.LogWarning("Resumed external temporary package file failed MD5 verification; deleted and retrying full download, file: {file}, expectedMd5: {md5}.", fileName, md5);
                continue;
            }
            _logger.LogError("File MD5 check failed, file: {file}, md5: {md5}.", fileName, md5);
            throw new FileMD5FailedException(fileName, md5);
        }
    }


    protected async Task ExtractPackagesAsync(List<GamePackageFile> packages, double percentRatio, CancellationToken cancellation = default)
    {
        string[] files = packages.Select(x => GetPackagePath(x.Url)).ToArray();
        using FileCombinedStream fs = new(files);
        using var archive = new SharpSevenZipExtractor(fs, leaveOpen: true);
        _logger.LogInformation("Start decompressing {count} package files.", files.Length);

        double lastPercent = _context.PercentProgress;
        archive.Extracting += (_, e) =>
        {
            _context.PercentProgress = lastPercent + e.PercentDone * percentRatio / 100;
        };
        try
        {
            Task extractTask = Task.Run(() => archive.ExtractArchive(_context.InstallPath), cancellation);
            while (!extractTask.IsCompleted)
            {
                await Task.Delay(50, CancellationToken.None).ConfigureAwait(false);
                if (cancellation.IsCancellationRequested)
                {
                    fs.Dispose();
                }
            }
            await extractTask.ConfigureAwait(false);
        }
        catch (SharpSevenZipException ex) when (ex.HResult is -2146233088)
        {
            // ObjectDisposedException
            _logger.LogWarning(ex, "Decompress operation canceled.");
            throw new OperationCanceledException("Decompress operation canceled.", ex, cancellation);
        }
        _context.PercentProgress = lastPercent + percentRatio;
    }


    protected void DeletePackageFiles(List<GamePackageFile> packages)
    {
        int count = 0;
        foreach (var package in packages)
        {
            string path = GetPackagePath(package.Url);
            if (File.Exists(path))
            {
                File.Delete(path);
                count++;
            }
        }
        if (count > 0)
        {
            _logger.LogInformation("Deleted {count} package files.", count);
        }
    }


    protected void DeleteExternalPackageFilesSafely(List<GamePackageFile> packages)
    {
        int deletedCount = 0;
        int failedCount = 0;
        foreach (var package in packages)
        {
            string path = GetPackagePath(package.Url);
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                    deletedCount++;
                }
            }
            catch (Exception ex)
            {
                failedCount++;
                _logger.LogWarning("Failed to delete external package file after commit, file: {file}. Error: {error}", Path.GetFileName(path), Helper.FormatSafeExceptionSummary(ex));
            }
            CleanupStaleExternalTempFiles(path, keepTempPath: null);
        }
        if (deletedCount > 0)
        {
            _logger.LogInformation("Deleted {count} external package files.", deletedCount);
        }
        if (failedCount > 0)
        {
            _logger.LogWarning("External package cleanup completed with {failedCount} locked/undeleted file(s); committed game version remains valid.", failedCount);
        }
    }


}