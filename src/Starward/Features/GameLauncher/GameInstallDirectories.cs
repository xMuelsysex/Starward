using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Starward.Features.GameLauncher;

internal sealed record GameInstallDirectory(string Path, bool Removable);

internal sealed record GameInstallDirectories(List<GameInstallDirectory> Directories, string? SelectedPath);

[JsonSerializable(typeof(GameInstallDirectories))]
internal partial class GameInstallDirectoriesJsonContext : JsonSerializerContext { }
