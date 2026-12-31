using Microsoft.Extensions.Logging;
using Starward.Core;
using Starward.GameInstall;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.GameLauncher;

internal sealed class HypergryphServerSwitchService
{

    private readonly ILogger<HypergryphServerSwitchService> _logger;
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _shutdown = new();
    private readonly HashSet<TaskCompletionSource> _active = [];


    public HypergryphServerSwitchService(ILogger<HypergryphServerSwitchService> logger)
    {
        _logger = logger;
    }


    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLink(string lpFileName, string lpExistingFileName, nint lpSecurityAttributes);


    public static bool IsSupported(GameBiz gameBiz)
    {
        return gameBiz.Value is
            GameBiz.arknights_cn or
            GameBiz.arknights_bilibili or
            GameBiz.endfield_cn or
            GameBiz.endfield_bilibili;
    }


    public LocalServerSwitchPlan? TryCreatePlan(GameBiz gameBiz, string? gameRootPath, string? payloadPath, string? expectedExecutablePath)
    {
        if (string.IsNullOrWhiteSpace(payloadPath))
        {
            return null;
        }
        return CreatePlan(gameBiz, gameRootPath, payloadPath, expectedExecutablePath);
    }


    public LocalServerSwitchPlan CreatePlan(GameBiz gameBiz, string? gameRootPath, string payloadPath, string? expectedExecutablePath)
    {
        if (!IsSupported(gameBiz))
        {
            throw new NotSupportedException($"{gameBiz} server switching is not supported.");
        }
        if (string.IsNullOrWhiteSpace(gameRootPath))
        {
            throw new DirectoryNotFoundException("Game root path is not configured.");
        }
        string gameRoot = GameDirectory.Resolve(gameRootPath);
        string payloadRoot = GameDirectory.Resolve(payloadPath);
        if (!Directory.Exists(gameRoot))
        {
            throw new DirectoryNotFoundException($"Game root path does not exist: {gameRoot}");
        }
        if (!Directory.Exists(payloadRoot))
        {
            throw new DirectoryNotFoundException($"Server switch payload path does not exist: {payloadRoot}");
        }
        if (IsSameOrSubPath(gameRoot, payloadRoot))
        {
            throw new InvalidOperationException("Server switch payload path must not be the game root or inside the game root.");
        }
        if (IsSameOrSubPath(payloadRoot, gameRoot))
        {
            throw new InvalidOperationException("Game root path must not be inside the server switch payload path.");
        }
        string? expectedExe = null;
        if (!string.IsNullOrWhiteSpace(expectedExecutablePath))
        {
            expectedExe = GameFileBatch.FilePath(gameRoot, Path.GetRelativePath(gameRootPath, expectedExecutablePath));
            if (!File.Exists(expectedExe))
                throw new FileNotFoundException("Expected game executable does not exist.", expectedExe);
        }

        List<LocalOverlayFile> files = [];
        foreach (string sourcePath in GameFileBatch.SourceFiles(payloadRoot).Order(StringComparer.OrdinalIgnoreCase))
        {
            string relativePath = Path.GetRelativePath(payloadRoot, sourcePath);
            string targetPath = GameFileBatch.FilePath(gameRoot, relativePath);
            var source = new FileInfo(sourcePath);
            var target = new FileInfo(targetPath);
            files.Add(new LocalOverlayFile
            {
                RelativePath = relativePath,
                SourcePath = sourcePath,
                TargetPath = targetPath,
                Size = source.Length,
                SourceModified = source.LastWriteTimeUtc,
                TargetSize = target.Exists ? target.Length : null,
                TargetModified = target.Exists ? target.LastWriteTimeUtc : null,
            });
        }
        if (files.Count is 0)
        {
            throw new InvalidOperationException("Server switch payload path does not contain any files.");
        }

        return new LocalServerSwitchPlan
        {
            GameBiz = gameBiz,
            GameRootPath = gameRoot,
            PayloadPath = payloadRoot,
            ExpectedExecutablePath = expectedExe,
            Files = files,
            SameVolume = OnSameVolume(gameRoot, payloadRoot),
        };
    }


    public bool IsExpectedGameRunning(LocalServerSwitchPlan plan)
    {
        if (plan.ExpectedExecutablePath is null) return false;
        using Process current = Process.GetCurrentProcess();
        var candidates = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(plan.ExpectedExecutablePath));
        try
        {
            foreach (var process in candidates)
            {
                try
                {
                    if (process.SessionId == current.SessionId && !process.HasExited
                        && GameLauncherService.MatchesInstallDirectory(process, plan.GameRootPath)) return true;
                }
                catch (InvalidOperationException) { } // 枚举后已退出。
            }
            return false;
        }
        finally
        {
            foreach (var process in candidates) process.Dispose();
        }
    }


    private async Task CheckPlanAsync(LocalServerSwitchPlan plan, CancellationToken cancellation)
    {
        var current = CreatePlan(plan.GameBiz, plan.GameRootPath, plan.PayloadPath, plan.ExpectedExecutablePath);
        if (!current.Files.SequenceEqual(plan.Files))
            throw new InvalidOperationException("Server switch files changed. Confirm the new plan before continuing.");
        string? verifiedName = GameLauncherService.GetGameExeName(current.GameBiz);
        bool checkDirectory = string.IsNullOrWhiteSpace(verifiedName)
            || !string.Equals(verifiedName, Path.GetFileName(current.ExpectedExecutablePath), StringComparison.OrdinalIgnoreCase);
        if (IsExpectedGameRunning(current) || (checkDirectory
            && await GameLauncherService.HasBlockingGameProcessCoreAsync(verifiedName, current.GameRootPath, cancellation)))
            throw new InvalidOperationException("Close the game before switching server files.");
    }


    public Task StopAsync()
    {
        _shutdown.Cancel();
        lock (_gate) return Task.WhenAll(_active.Select(item => item.Task));
    }


    public async Task<LocalServerSwitchResult> SwitchAsync(LocalServerSwitchPlan plan, CancellationToken cancellationToken = default,
        Func<bool>? stillSelected = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            _shutdown.Token.ThrowIfCancellationRequested();
            _active.Add(finished);
        }
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdown.Token);
            var result = await SwitchCoreAsync(plan, linked.Token, stillSelected);
            linked.Token.ThrowIfCancellationRequested();
            return result;
        }
        finally
        {
            lock (_gate) _active.Remove(finished);
            finished.TrySetResult();
        }
    }


    private async Task<LocalServerSwitchResult> SwitchCoreAsync(LocalServerSwitchPlan plan, CancellationToken cancellationToken,
        Func<bool>? stillSelected)
    {
        _logger.LogInformation(
            "Start Hypergryph local server switch for {GameBiz}: {FileCount} files, {TotalBytes} bytes, same volume: {SameVolume}",
            plan.GameBiz,
            plan.Files.Count,
            plan.TotalBytes,
            plan.SameVolume);

        using var lease = GameDirectory.BeginWrite(plan.GameRootPath);
        await Task.Run(() => CheckPlanAsync(plan, cancellationToken), cancellationToken);
        await using var batch = new GameFileBatch(plan.GameRootPath, _logger);
        bool usedCopyFallback = false;
        await Task.Run(async () =>
        {
            foreach (LocalOverlayFile file in plan.Files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string staged = GameFileBatch.FilePath(batch.StagingPath, file.RelativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
                if (plan.SameVolume && CreateHardLink(staged, file.SourcePath, 0)) continue;
                File.Copy(file.SourcePath, staged);
                usedCopyFallback |= plan.SameVolume;
            }
            await CheckPlanAsync(plan, cancellationToken);
        }, cancellationToken);
        if (stillSelected?.Invoke() == false)
            throw new InvalidOperationException("The selected game or server switch directory changed.");
        await Task.Run(() => batch.Publish(cancellationToken), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (stillSelected?.Invoke() == false)
            throw new InvalidOperationException("The selected game or server switch directory changed.");
        batch.Commit();

        _logger.LogInformation(
            "Finished Hypergryph local server switch for {GameBiz}: {FileCount} files, copy fallback: {UsedCopyFallback}",
            plan.GameBiz,
            plan.Files.Count,
            usedCopyFallback);
        return new LocalServerSwitchResult
        {
            UsedCopyFallback = usedCopyFallback,
            FileCount = plan.Files.Count,
            TotalBytes = plan.TotalBytes,
        };
    }


    private static bool OnSameVolume(string pathA, string pathB)
    {
        string? rootA = Path.GetPathRoot(Path.GetFullPath(pathA));
        string? rootB = Path.GetPathRoot(Path.GetFullPath(pathB));
        return string.Equals(rootA, rootB, StringComparison.OrdinalIgnoreCase);
    }


    private static bool IsSameOrSubPath(string parentPath, string childPath)
    {
        string parent = Path.GetFullPath(parentPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string child = Path.GetFullPath(childPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return child.Equals(parent.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
            || child.StartsWith(parent, StringComparison.OrdinalIgnoreCase);
    }

}


internal sealed record LocalServerSwitchPlan
{
    public required GameBiz GameBiz { get; init; }
    public required string GameRootPath { get; init; }
    public required string PayloadPath { get; init; }
    public string? ExpectedExecutablePath { get; init; }
    public required IReadOnlyList<LocalOverlayFile> Files { get; init; }
    public required bool SameVolume { get; init; }
    public long TotalBytes => Files.Sum(x => x.Size);
    public int ExistingTargetFileCount => Files.Count(x => x.TargetExists);
}


internal sealed record LocalOverlayFile
{
    public required string RelativePath { get; init; }
    public required string SourcePath { get; init; }
    public required string TargetPath { get; init; }
    public long Size { get; init; }
    public DateTime SourceModified { get; init; }
    public long? TargetSize { get; init; }
    public DateTime? TargetModified { get; init; }
    public bool TargetExists => TargetSize.HasValue;
}


internal sealed record LocalServerSwitchResult
{
    public bool UsedCopyFallback { get; init; }
    public int FileCount { get; init; }
    public long TotalBytes { get; init; }
}
