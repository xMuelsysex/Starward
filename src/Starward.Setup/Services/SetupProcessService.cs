using System.Diagnostics;

namespace Starward.Setup.Services;

internal static class SetupProcessService
{
    public static Process[] GetRunningProcesses(string installFolder)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installFolder)) + Path.DirectorySeparatorChar;
        var processes = Process.GetProcessesByName("Starward")
            .Concat(Process.GetProcessesByName("Starward.RPC")).ToArray();
        var matching = new List<Process>();
        try
        {
            foreach (var process in processes)
            {
                if (process.Id == Environment.ProcessId || process.HasExited) continue;
                string path = process.MainModule?.FileName
                    ?? throw new InvalidOperationException($"Cannot locate Starward process {process.Id}.");
                if (Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase)) matching.Add(process);
            }
        }
        catch
        {
            foreach (var process in processes) process.Dispose();
            throw;
        }
        foreach (var process in processes.Except(matching)) process.Dispose();
        return matching.ToArray();
    }

    public static async Task StopAsync(IEnumerable<Process> processes)
    {
        foreach (var process in processes)
        {
            if (process.HasExited) continue;
            process.Kill();
            await process.WaitForExitAsync();
        }
    }

    public static void RequireStopped(string installFolder)
    {
        var processes = GetRunningProcesses(installFolder);
        try
        {
            if (processes.Length > 0)
                throw new InvalidOperationException($"Starward is running in the target installation: {string.Join(",", processes.Select(p => p.Id))}.");
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }
}
