using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.Win32;
using Starward.Core.HoYoPlay;
using Starward.Core.Hypergryph;
using Starward.Features.GameInstall;
using Starward.Features.GameLauncher;
using Starward.GameInstall;
using Starward.GameInstall.Model;
using Starward.GameInstall.Service;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;


namespace Starward.Features.GameSelector;


public sealed partial class FindGamesDialog : ContentDialogBase
{

    private readonly ILogger<FindGamesDialog> _logger = AppConfig.GetLogger<FindGamesDialog>();

    private readonly HoYoPlayService _hoYoPlayService = AppConfig.GetService<HoYoPlayService>();


    public FindGamesDialog() : base()
    {
        InitializeComponent();
    }



    public List<FindGameModel> FindGames { get; set => SetProperty(ref field, value); }


    [RelayCommand]
    private async Task FindFromRegistryAsync()
    {
        try
        {
            Grid_SelectFolder.Visibility = Visibility.Collapsed;
            StackPanel_Searching.Visibility = Visibility.Visible;

            List<LauncherConfigModel> launchers = LauncherConfigModel.GetEnabled();
            List<FindGameModel> models = [];

            foreach (LauncherConfigModel launcher in launchers)
            {
                string? registryKey = launcher.Id switch
                {
                    "jGHBHlcOq1" => @"Software\miHoYo\HYP\1_1",
                    "VYTpXlbWo8" => @"Software\Cognosphere\HYP\1_0",
                    _ => null,
                };
                if (registryKey is null)
                {
                    continue;
                }
                using RegistryKey? launcherKey = Registry.CurrentUser.OpenSubKey(registryKey);
                if (launcherKey is null)
                {
                    continue;
                }
                List<GameInfo> gameInfos = await _hoYoPlayService.GetGameInfosAsync(launcher.ToLauncherConfig(), UnloadCancellationToken);
                string[] gameBizs = launcherKey.GetSubKeyNames();
                foreach (string gameBiz in gameBizs)
                {
                    using var gameKey = launcherKey.OpenSubKey(gameBiz);
                    string? installPath = gameKey?.GetValue("GameInstallPath") as string;
                    if (Directory.Exists(installPath) && gameInfos.FirstOrDefault(x => x.GameBiz == gameBiz) is GameInfo gameInfo)
                    {
                        var candidates = new List<FindGameModel>();
                        foreach (GameId gameId in GetPackageIds(gameInfo))
                        {
                            GameConfig? gameConfig = await _hoYoPlayService.GetGameConfigAsync(gameId, UnloadCancellationToken);
                            if (gameConfig is not null && File.Exists(Path.Join(installPath, gameConfig.ExeFileName)))
                            {
                                candidates.Add(new() { LauncherConfig = launcher, GameInfo = gameInfo, GameConfig = gameConfig });
                            }
                        }
                        if (candidates.Count == 0) continue;
                        var path = new FindGameModelPath
                        {
                            InstallPath = installPath,
                            Version = (await GameConfigService.GetGameConfigIniAsync(installPath, UnloadCancellationToken))?.GameVersion?.ToString(),
                            SizeText = await Task.Run(() => GetFolderSize(installPath, UnloadCancellationToken), UnloadCancellationToken),
                        };
                        foreach (FindGameModel model in candidates)
                        {
                            model.IsSelected = candidates.Count == 1;
                            model.Paths.Add(path);
                            models.Add(model);
                        }
                    }
                }
            }

            if (models.Count is 0)
            {
                Grid_SelectFolder.Visibility = Visibility.Visible;
                TextBlock_NoGameResource.Visibility = Visibility.Visible;
                TextBlock_NoGameResource.Text = Lang.FindGamesDialog_NoGameFilesWereFound;
                return;
            }
            FindGames = models;
        }
        catch (OperationCanceledException)
        {
            Grid_SelectFolder.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            Grid_SelectFolder.Visibility = Visibility.Visible;
            TextBlock_NoGameResource.Visibility = Visibility.Visible;
            TextBlock_NoGameResource.Text = ex.Message;
            _logger.LogError(ex, "Find game resource.");
        }
        finally
        {
            StackPanel_Searching.Visibility = Visibility.Collapsed;
        }
    }



    [RelayCommand]
    private async Task FindFolderAsync()
    {
        try
        {
            string? folder = await FileDialogHelper.PickFolderAsync(XamlRoot);
            if (Directory.Exists(folder))
            {
                await FindByFolderAsync([folder], UnloadCancellationToken);
            }
        }
        catch { }
    }



    [RelayCommand]
    private async Task FindAllDriveAsync()
    {
        try
        {
            DriveInfo[] drives = DriveInfo.GetDrives();
            IEnumerable<string> folders = drives.Where(x => x.DriveType is DriveType.Fixed && !DriveHelper.IsDeviceRemovableOrOnUSB(x.RootDirectory.FullName)).Select(x => x.RootDirectory.FullName);
            await FindByFolderAsync(folders, UnloadCancellationToken);
        }
        catch { }
    }



    private async Task FindByFolderAsync(IEnumerable<string> folders, CancellationToken cancellation)
    {
        try
        {
            Grid_SelectFolder.Visibility = Visibility.Collapsed;
            StackPanel_Searching.Visibility = Visibility.Visible;

            List<FindGameModel> models = await GetFindGameModelsAsync(cancellation);
            HashSet<string> exes = new(StringComparer.OrdinalIgnoreCase);
            foreach (FindGameModel item in models)
            {
                exes.Add(item.GameConfig.ExeFileName);
            }

            List<FindGameModel> result = await GetResultAsync(folders, exes, models, cancellation);
            if (result.Count is 0)
            {
                Grid_SelectFolder.Visibility = Visibility.Visible;
                TextBlock_NoGameResource.Visibility = Visibility.Visible;
                TextBlock_NoGameResource.Text = Lang.FindGamesDialog_NoGameFilesWereFound;
                return;
            }
            result.ForEach(x => x.IsSelected = !x.RequiresServerConfirmation);
            FindGames = result;
        }
        catch (OperationCanceledException)
        {
            Grid_SelectFolder.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            Grid_SelectFolder.Visibility = Visibility.Visible;
            TextBlock_NoGameResource.Visibility = Visibility.Visible;
            TextBlock_NoGameResource.Text = ex.Message;
            _logger.LogError(ex, "Find game resource.");
        }
        finally
        {
            StackPanel_Searching.Visibility = Visibility.Collapsed;
        }
    }



    private async Task<List<FindGameModel>> GetFindGameModelsAsync(CancellationToken cancellation)
    {
        List<LauncherConfigModel> launchers = LauncherConfigModel.GetEnabled();
        List<FindGameModel> models = [];

        foreach (LauncherConfigModel launcher in launchers)
        {
            if (LauncherConfigModel.IsHypergryph(launcher.Id))
            {
                foreach (GameInfo gameInfo in HypergryphGameCatalog.GetGameInfos())
                {
                    if (HypergryphGameRegistry.FromGameBiz(gameInfo.GameBiz)?.LocalIdentity is { } identity)
                    {
                        models.Add(new FindGameModel
                        {
                            LauncherConfig = launcher,
                            GameInfo = gameInfo,
                            GameConfig = new GameConfig
                            {
                                GameId = gameInfo,
                                ExeFileName = identity.ExecutableName,
                                InstallationDir = identity.DefaultInstallFolderName,
                            },
                        });
                    }
                }
                continue;
            }
            var gameInfos = await _hoYoPlayService.GetGameInfosAsync(launcher.ToLauncherConfig(), cancellation);
            foreach (GameInfo gameInfo in gameInfos)
            {
                if (gameInfo.DisplayStatus is GameInfoDisplayStatus.LAUNCHER_GAME_DISPLAY_STATUS_AVAILABLE)
                {
                    foreach (GameId gameId in GetPackageIds(gameInfo))
                    {
                        GameConfig? config = await _hoYoPlayService.GetGameConfigAsync(gameId, cancellation);
                        if (config is not null)
                        {
                            models.Add(new()
                            {
                                LauncherConfig = launcher,
                                GameInfo = gameInfo,
                                GameConfig = config,
                                ScanInfo = await _hoYoPlayService.GetGameScanInfoAsync(gameId, cancellation)
                            });
                        }
                    }
                }
            }
        }

        return models;
    }


    private static IEnumerable<GameId> GetPackageIds(GameInfo info)
    {
        if (info.GameServerConfigs?.Count > 0)
        {
            return info.GameServerConfigs.Select(server => new GameId(server.GameId, info.GameBiz));
        }
        return [info];
    }


    private static List<FindGameModel> GetMatchesModel(List<FindGameModel> models, string name, string? md5)
    {
        List<FindGameModel> list = new();
        foreach (FindGameModel item in models)
        {
            if (string.Equals(item.GameConfig.ExeFileName, name, StringComparison.OrdinalIgnoreCase))
            {
                if (item.ScanInfo is null)
                {
                    list.Add(item);
                }
                else
                {
                    foreach (GameScanInfoExe scan in item.ScanInfo.GameExeList)
                    {
                        if (string.Equals(scan.MD5, md5, StringComparison.OrdinalIgnoreCase))
                        {
                            list.Add(item);
                            break;
                        }
                    }
                }
            }
        }
        return list;
    }


    private static List<FindGameModel> GetFallbackMatches(List<FindGameModel> models, string name, string gameBiz)
    {
        List<FindGameModel> list = new();
        foreach (FindGameModel item in models)
        {
            if (string.Equals(item.GameConfig.ExeFileName, name, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.GameInfo.GameBiz.Value, gameBiz, StringComparison.OrdinalIgnoreCase))
            {
                list.Add(item);
            }
        }
        return list;
    }


    private static string? GetGameVersion(FindGameModel model, string? md5, GameConfigIni? configIni)
    {
        string? version = model.ScanInfo?.GameExeList?.FirstOrDefault(x => string.Equals(x.MD5, md5, StringComparison.OrdinalIgnoreCase))?.Version;
        if (string.IsNullOrWhiteSpace(version))
        {
            return configIni?.GameVersion?.ToString();
        }
        else
        {
            return version;
        }
    }



    private async Task<List<FindGameModel>> GetResultAsync(IEnumerable<string> folders, HashSet<string> exes, List<FindGameModel> models, CancellationToken cancellation)
    {
        EnumerationOptions option = new EnumerationOptions
        {
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline | (FileAttributes)0x440000,
            IgnoreInaccessible = true,
            RecurseSubdirectories = true,
        };

        List<FindGameModel> result = new();

        await Task.Run(async () =>
        {
            foreach (string folder in folders)
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*.exe", option))
                {
                    cancellation.ThrowIfCancellationRequested();
                    string name = Path.GetFileName(file);
                    if (exes.Contains(name))
                    {
                        string? md5 = await HashService.GetFileMD5Async(file, cancellation);
                        string dir = Path.GetDirectoryName(file)!;
                        GameConfigIni? configIni = await GameConfigService.GetGameConfigIniAsync(dir, cancellation);
                        var list = GetMatchesModel(models, name, md5);
                        if (configIni is not null && list.Any(x => x.GameInfo.GameBiz.IsHypergryph())
                            && HypergryphGameRegistry.IsKnown(configIni.GameBiz))
                        {
                            list = list.Where(x => x.GameInfo.GameBiz == configIni.GameBiz).ToList();
                        }
                        if (list.Count == 0 && configIni is not null && !string.IsNullOrWhiteSpace(configIni.GameBiz))
                        {
                            list = GetFallbackMatches(models, name, configIni.GameBiz);
                        }
                        if (list.Count == 0) continue;
                        string? size = GetFolderSize(dir, cancellation);
                        if (list.Count == 1)
                        {
                            FindGameModel item = list[0];
                            item.Paths.Add(new FindGameModelPath
                            {
                                InstallPath = dir,
                                Version = GetGameVersion(item, md5, configIni),
                                SizeText = size,
                            });
                            if (!result.Contains(item))
                            {
                                result.Add(item);
                            }
                        }
                        else
                        {
                            var matches = list.Where(x => configIni is not null && !x.GameInfo.GameBiz.IsHypergryph()
                                && x.LauncherConfig.Channel == configIni.Channel && x.LauncherConfig.SubChannel == configIni.SubChannel).ToList();
                            if (matches.Count == 1 && matches[0] is FindGameModel item)
                            {
                                item.Paths.Add(new FindGameModelPath
                                {
                                    InstallPath = dir,
                                    Version = GetGameVersion(item, md5, configIni),
                                    SizeText = size,
                                });
                                if (!result.Contains(item))
                                {
                                    result.Add(item);
                                }
                            }
                            else
                            {
                                foreach (FindGameModel item1 in matches.Count > 0 ? matches : list)
                                {
                                    item1.RequiresServerConfirmation = true;
                                    item1.Paths.Add(new FindGameModelPath
                                    {
                                        InstallPath = dir,
                                        Version = GetGameVersion(item1, md5, configIni),
                                        SizeText = size,
                                    });
                                    if (!result.Contains(item1))
                                    {
                                        result.Add(item1);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }, cancellation);

        return result;
    }


    private string? GetFolderSize(string folder, CancellationToken cancellation)
    {
        try
        {
            return GameLauncherService.GetGameSize(folder, cancellation);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Read game size for {Folder}.", folder);
            return null;
        }
    }



    [RelayCommand]
    private async Task AddGames()
    {
        bool changed = false;
        try
        {
            if (FindGames is null)
            {
                return;
            }
            var selected = FindGames.Where(x => x.IsSelected)
                .Select(x => (Item: x, Path: Path.GetFullPath(x.Paths[x.SelectIndex].InstallPath))).ToList();
            if (selected.Count == 0) return;
            foreach (var (item, path) in selected)
            {
                string relativePath = GameLauncherService.GetRelativePathIfInRemovableStorage(path, out bool removable);
                GameId gameId = new(item.GameConfig.GameId.Id, item.GameInfo.GameBiz);
                void ValidateExecutable()
                {
                    if (!File.Exists(Path.Join(path, item.GameConfig.ExeFileName)))
                    {
                        throw new FileNotFoundException(Lang.FindGamesDialog_NoGameFilesWereFound);
                    }
                }
                ValidateExecutable();
                await AppConfig.GetService<GameInstallService>().ChangePathAsync(gameId, path,
                    () =>
                    {
                        ValidateExecutable();
                        GameEntryService.SetInstallPath(gameId, item.LauncherConfig.Id, relativePath, removable);
                    });
                changed = true;
                WeakReferenceMessenger.Default.Send(new PinGameIconMessage(item.GameInfo, item.LauncherConfig, true));
            }
            Close();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Find games: add games.");
            InAppToast.MainWindow?.Error(ex);
        }
        finally
        {
            if (changed) WeakReferenceMessenger.Default.Send(new GameInstallPathChangedMessage());
        }
    }
}



public class FindGameModel : ObservableObject
{
    public LauncherConfigModel LauncherConfig { get; set; }

    public GameInfo GameInfo { get; set; }

    public GameConfig GameConfig { get; set; }

    public GameScanInfo? ScanInfo { get; set; }

    public bool IsSelected { get; set; }

    public bool RequiresServerConfirmation { get; set; }

    public string DisplayName => GameInfo.GameServerConfigs?.FirstOrDefault(x => x.GameId == GameConfig.GameId.Id)?.I18nName
        ?? GameInfo.Display.Name;

    public int SelectIndex { get; set; }

    public List<FindGameModelPath> Paths { get; set; } = new();
}


public class FindGameModelPath
{
    public string InstallPath { get; set; }

    public string? Version { get; set; }

    public string? SizeText { get; set; }
}