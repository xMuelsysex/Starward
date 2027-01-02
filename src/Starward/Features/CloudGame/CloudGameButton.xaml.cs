// 文件说明：CloudGameButton XAML 控件的代码后置，负责交互事件和绑定状态。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Controls;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features;
using Starward.Features.GameLauncher;
using Starward.Features.Overlay;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Windows.System;


namespace Starward.Features.CloudGame;

[INotifyPropertyChanged]
public sealed partial class CloudGameButton : UserControl
{



    private readonly ILogger<CloudGameButton> _logger = AppConfig.GetLogger<CloudGameButton>();



    public CloudGameButton()
    {
        this.InitializeComponent();
    }



    public GameId? CurrentGameId
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                ClearCloudGameState();
            }
        }
    }


    private bool IsCloudGameSupported => CurrentGameId is not null
        && GameId.IsSupportedHoYoPlayGameId(CurrentGameId)
        && GameFeatureConfig.FromGameId(CurrentGameId).SupportCloudGame;



    public string? ExePath { get; set => SetProperty(ref field, value); }


    public string? RunningProcessInfo { get; set => SetProperty(ref field, value); }


    private void ClearCloudGameState()
    {
        ExePath = null;
        RunningProcessInfo = null;
    }



    private void Flyout_Opened(object sender, object e)
    {
        try
        {
            ClearCloudGameState();
            if (!IsCloudGameSupported)
            {
                return;
            }
            if (CurrentGameId is not { } gameId) return;
            string? path = CloudGameService.GetExecutablePath(gameId.GameBiz);
            if (!File.Exists(path)) return;
            ExePath = path;
            using Process? process = CloudGameService.GetCloudGameProcess(gameId);
            if (process is not null)
            {
                RunningProcessInfo = $"{Lang.LauncherPage_GameIsRunning}\n{Path.GetFileName(path)} ({process.Id})";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get cloud game state {GameBiz}", CurrentGameId?.GameBiz);
        }
    }










    [RelayCommand]
    private async Task StartGameAsync()
    {
        try
        {
            if (!IsCloudGameSupported)
            {
                ClearCloudGameState();
                return;
            }
            if (CurrentGameId is { } gameId && File.Exists(ExePath))
            {
                Process? p = Process.Start(new ProcessStartInfo
                {
                    FileName = ExePath,
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(ExePath),
                });
                if (p is not null)
                {
                    RunningGameService.AddRuninngGame(gameId.GameBiz, p);
                    WeakReferenceMessenger.Default.Send(new GameStartedMessage());
                    await Task.Delay(3000);
                    if (!p.HasExited)
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = AppConfig.StarwardExecutePath,
                            Arguments = $"playtime --biz {gameId.GameBiz} --pid {p.Id}",
                            CreateNoWindow = true,
                        });
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Start cloud game {GameBiz}", CurrentGameId?.GameBiz);
        }
    }



    [RelayCommand]
    private async Task InstallGameAsync()
    {
        try
        {
            if (!IsCloudGameSupported)
            {
                ClearCloudGameState();
                return;
            }
            string url = "";
            if (CurrentGameId?.GameBiz == GameBiz.hk4e_cn)
            {
                url = "https://ys.mihoyo.com/cloud/#/download";
            }
            else if (CurrentGameId?.GameBiz == GameBiz.hk4e_global)
            {
                url = "https://cloudgenshin.hoyoverse.com/";
            }
            else if (CurrentGameId?.GameBiz == GameBiz.nap_cn)
            {
                url = "https://zzz.mihoyo.com/cloud-feat/";
            }
            if (!string.IsNullOrWhiteSpace(url))
            {
                await Launcher.LaunchUriAsync(new Uri(url));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Install cloud game {GameBiz}", CurrentGameId?.GameBiz);
        }
    }


}
