// 文件说明：ScreenshotFolderManageDialog 对话框的代码后置，负责弹窗数据绑定、确认/取消和校验逻辑。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.System;


namespace Starward.Features.Screenshot;

[INotifyPropertyChanged]
public sealed partial class ScreenshotFolderManageDialog : ContentDialog
{


    private ILogger<ScreenshotFolderManageDialog> _logger = AppConfig.GetLogger<ScreenshotFolderManageDialog>();


    public GameId? CurrentGameId { get; set; }


    public GameBiz CurrentGameBiz { get; set; }


    public List<ScreenshotFolder> Folders { get; set; }





    public ScreenshotFolderManageDialog()
    {
        InitializeComponent();
        Loaded += ScreenshotFolderManageDialog_Loaded;
        Unloaded += ScreenshotFolderManageDialog_Unloaded;
    }




    public ObservableCollection<ScreenshotFolder> ScreenshotFolders { get; set; } = new();


    public bool FolderChanged { get; set; }


    public bool CanSave { get; set => SetProperty(ref field, value); }


    public bool CanManageFolders { get; private set => SetProperty(ref field, value); } = true;



    private void ScreenshotFolderManageDialog_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (Folders is not null)
            {
                foreach (var item in Folders)
                {
                    ScreenshotFolders.Add(item);
                }
            }
        }
        catch { }
    }



    private void ScreenshotFolderManageDialog_Unloaded(object sender, RoutedEventArgs e)
    {
        try
        {
            ScreenshotFolders.Clear();
            ScreenshotFolders = null!;
        }
        catch { }
    }




    [RelayCommand]
    private async Task AddFolderAsync()
    {
        try
        {
            string? folder = await FileDialogHelper.PickFolderAsync(this.XamlRoot);
            if (Directory.Exists(folder))
            {
                if (ScreenshotFolders.FirstOrDefault(x => x.Folder == folder) is null)
                {
                    ScreenshotFolders.Add(new ScreenshotFolder(folder));
                    CanSave = true;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add screenshot folder.");
        }
    }




    private async void Button_OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement { DataContext: ScreenshotFolder folder })
            {
                if (Directory.Exists(folder.Folder))
                {
                    await Launcher.LaunchFolderPathAsync(folder.Folder);
                }
            }
        }
        catch { }
    }



    private void Button_RemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement { DataContext: ScreenshotFolder folder })
            {
                ScreenshotFolders.Remove(folder);
                CanSave = true;
            }
        }
        catch { }
    }



    private async void Button_BackupFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ScreenshotFolder folder })
        {
            await BackupFoldersAsync([folder]);
        }
    }


    [RelayCommand]
    private async Task BackupAllFoldersAsync()
    {
        await BackupFoldersAsync(ScreenshotFolders.ToArray());
    }


    private async Task BackupFoldersAsync(IEnumerable<ScreenshotFolder> folders)
    {
        CanManageFolders = false;
        TextBlock_BackupResult.Visibility = Visibility.Collapsed;
        StackPanel_BackingUp.Visibility = Visibility.Visible;
        try
        {
            ScreenshotFolder destination = ScreenshotFolders.FirstOrDefault(x => x.Default)
                ?? throw new InvalidOperationException("Default screenshot folder is unavailable.");
            string backupFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination.Folder));
            string[] sources = folders.Select(x => Path.TrimEndingDirectorySeparator(Path.GetFullPath(x.Folder)))
                .Where(x => !x.Equals(backupFolder, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            int count = await Task.Run(() => CopyScreenshots(sources, backupFolder));
            TextBlock_BackupResult.Text = string.Format(Lang.ScreenshotPage_BackedUpNewScreenshots, count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to backup screenshots. Game: {GameBiz}", CurrentGameId?.GameBiz ?? CurrentGameBiz);
            TextBlock_BackupResult.Text = Lang.ScreenshotFolderManageDialog_FailedToBackupScreenshots;
        }
        finally
        {
            StackPanel_BackingUp.Visibility = Visibility.Collapsed;
            TextBlock_BackupResult.Visibility = Visibility.Visible;
            CanManageFolders = true;
        }
    }


    private static int CopyScreenshots(IEnumerable<string> sources, string backupFolder)
    {
        Directory.CreateDirectory(backupFolder);
        int count = 0;
        foreach (string folder in sources)
        {
            foreach (string file in Directory.EnumerateFiles(folder).Where(ScreenshotHelper.IsSupportedExtension))
            {
                string target = Path.Combine(backupFolder, Path.GetFileName(file));
                if (File.Exists(target)) continue;
                File.Copy(file, target, overwrite: false);
                count++;
            }
        }
        return count;
    }




    [RelayCommand]
    private void Save()
    {
        try
        {
            FolderChanged = true;
            Folders ??= new();
            Folders.Clear();
            Folders.AddRange(ScreenshotFolders.Where(x => x.CanRemove));
            this.Hide();
        }
        catch
        {
            this.Hide();
        }
    }



    [RelayCommand]
    private void Cancel()
    {
        this.Hide();
    }


}
