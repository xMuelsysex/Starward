// 文件说明：PlayTimeButton XAML 控件的代码后置，负责交互事件和绑定状态。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Core;
using Starward.Features.Database;
using System;
using System.Threading.Tasks;


namespace Starward.Features.PlayTime;

[INotifyPropertyChanged]
public sealed partial class PlayTimeButton : UserControl
{


    public GameBiz CurrentGameBiz { get; set; }


    private readonly ILogger<PlayTimeButton> _logger = AppConfig.GetLogger<PlayTimeButton>();


    private readonly PlayTimeService _playTimeService = AppConfig.GetService<PlayTimeService>();



    public PlayTimeButton()
    {
        this.InitializeComponent();
    }



    public TimeSpan PlayTimeTotal { get; set => SetProperty(ref field, value); }


    public TimeSpan PlayTimeMonth { get; set => SetProperty(ref field, value); }


    public TimeSpan PlayTimeWeek { get; set => SetProperty(ref field, value); }


    public TimeSpan PlayTimeDay { get; set => SetProperty(ref field, value); }


    public TimeSpan PlayTimeLast { get; set => SetProperty(ref field, value); }


    public string LastPlayTimeText { get; set => SetProperty(ref field, value); }


    public int StartUpCount { get; set => SetProperty(ref field, value); }



    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        InitializePlayTime();
    }



    private void InitializePlayTime()
    {
        try
        {
            PlayTimeTotal = DatabaseService.GetValue<TimeSpan>($"playtime_total_{CurrentGameBiz}", out _);
            PlayTimeMonth = DatabaseService.GetValue<TimeSpan>($"playtime_month_{CurrentGameBiz}", out _);
            PlayTimeWeek = DatabaseService.GetValue<TimeSpan>($"playtime_week_{CurrentGameBiz}", out _);
            PlayTimeDay = DatabaseService.GetValue<TimeSpan>($"playtime_day_{CurrentGameBiz}", out _);
            StartUpCount = DatabaseService.GetValue<int>($"startup_count_{CurrentGameBiz}", out _);
            (var time, PlayTimeLast) = _playTimeService.GetLastPlayTime(CurrentGameBiz);
            if (time > DateTimeOffset.MinValue)
            {
                LastPlayTimeText = time.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Initialize play time");
        }
    }



    [RelayCommand]
    private async Task UpdatePlayTimeAsync()
    {
        try
        {
            GameBiz biz = CurrentGameBiz;
            var stats = await _playTimeService.RefreshStatisticsAsync(biz);
            if (CurrentGameBiz != biz) return;
            PlayTimeTotal = stats.Total;
            PlayTimeMonth = stats.Month;
            PlayTimeWeek = stats.Week;
            PlayTimeDay = stats.Day;
            StartUpCount = stats.StartUpCount;
            PlayTimeLast = stats.LastSpan;
            if (stats.LastTime > DateTimeOffset.MinValue)
                LastPlayTimeText = stats.LastTime.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update play time");
        }
    }



    public static string TimeSpanToString(TimeSpan timeSpan)
    {

        return $"{Math.Floor(timeSpan.TotalHours)}h {timeSpan.Minutes}m";
    }


}
