using Starward.Setup.Core;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Starward.Features.Update;

public sealed class LauncherUpdateSettings
{
    private static readonly Lazy<LauncherUpdateSettings> _current = new(() =>
    {
        var settings = JsonSerializer.Deserialize(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "launcher.config.json")), LauncherUpdateJsonContext.Default.LauncherUpdateSettings)
            ?? throw new InvalidDataException("Launcher update settings are empty.");
        if (settings.SourceProbeTimeoutSeconds <= 0 || settings.DownloadSources.Length == 0)
            throw new InvalidDataException("Launcher update settings require a probe timeout and download sources.");
        foreach (var source in settings.DownloadSources)
            ReleaseDownloadSource.ResolvePrefix("", source.Prefix);
        return settings;
    });

    public static LauncherUpdateSettings Current => _current.Value;
    public int SourceProbeTimeoutSeconds { get; set; }
    public LauncherDownloadSource[] DownloadSources { get; set; } = [];
}

public sealed record LauncherDownloadSource(string Name, string Prefix);
internal sealed record LauncherUpdateCheckResult(string Version, bool Preview, DateTimeOffset CheckedAt);

[JsonSerializable(typeof(LauncherUpdateSettings))]
[JsonSerializable(typeof(LauncherUpdateCheckResult))]
internal partial class LauncherUpdateJsonContext : JsonSerializerContext { }
