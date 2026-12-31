using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Starward.Features.Database;
using Starward.Features.Shade;
using Starward.GameInstall;
using Starward.Helpers;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.System;


namespace Starward.Features.ViewHost;

[ObservableObject]
public sealed partial class WelcomeWindow : WindowBase
{


    private readonly ILogger<WelcomeWindow> _logger = AppConfig.GetLogger<WelcomeWindow>();
    private TaskCompletionSource<bool> _taskCompletionSource;
    private CancellationTokenSource? _networkProbe;

    public ShadeDohEndpoint[] DohProviders => ShadeSettings.Current.DohProviders;
    public ShadeEndpoint[] DownloadSources => ShadeSettings.Current.DownloadSources;
    public ShadeDohEndpoint? SelectedDoh
    {
        get; set
        {
            if (SetProperty(ref field, value) && value is not null)
            {
                DohEndpoint = value.Url;
                DohBootstrapDns = value.BootstrapDns;
            }
        }
    }
    public ShadeEndpoint? SelectedSource
    {
        get; set
        {
            if (SetProperty(ref field, value) && value is not null) DownloadSource = value.Url;
        }
    }
    public bool ConfigureShadeNetwork { get; set => SetProperty(ref field, value); }
    public string? ProxyAddress { get; set => SetProperty(ref field, value); }
    public string? DohEndpoint { get; set => SetProperty(ref field, value); }
    public string? DohBootstrapDns { get; set => SetProperty(ref field, value); }
    public string? CurlPath { get; set => SetProperty(ref field, value); }
    public string DownloadSource { get; set => SetProperty(ref field, value); } = "";
    public bool EnableEch { get; set => SetProperty(ref field, value); }
    public bool OpenShadeSetup { get; set => SetProperty(ref field, value); } = true;
    public string? NetworkProbeStatus { get; set => SetProperty(ref field, value); }
    public bool IsProbing { get; set { if (SetProperty(ref field, value)) NotifyStartStateChanged(); } }
    public bool IsStarting { get; set { if (SetProperty(ref field, value)) NotifyStartStateChanged(); } }
    public bool CanConfigure => !IsProbing && !IsStarting;
    public bool CanCompleteStart => CanStartStarward && CanConfigure;

    private void NotifyStartStateChanged()
    {
        OnPropertyChanged(nameof(CanConfigure));
        OnPropertyChanged(nameof(CanCompleteStart));
    }



    public WelcomeWindow()
    {
        InitializeComponent();
        InitializeWindow();
        _taskCompletionSource = new();
    }



    private void InitializeWindow()
    {
        this.Closed += NoPermissionWindow_Closed;
        ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        CenterInScreen(1200, 676);
        AdaptTitleBarButtonColorToActuallTheme();
        SetDragRectangles(new RectInt32(0, 0, 100000, (int)(48 * UIScale)));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsMaximizable = false;
            presenter.IsResizable = true;
        }
    }




    private void NoPermissionWindow_Closed(object sender, WindowEventArgs args)
    {
        _networkProbe?.Cancel();
        _taskCompletionSource.TrySetResult(false);
    }



    public async Task<bool> WaitAsync()
    {
        this.Activate();
        return await _taskCompletionSource.Task;
    }



    public string? UserDataFolder { get; set => SetProperty(ref field, value); }


    public string? UserDataFolderErrorMessage { get; set => SetProperty(ref field, value); }


    public string? WebView2Version { get; set => SetProperty(ref field, value); }


    public bool WebpDecoderSupport { get; set => SetProperty(ref field, value); }


    public bool CanStartStarward
    {
        get; set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(CanCompleteStart)); }
    }


    public bool IsWin11 { get; set => SetProperty(ref field, value); }



    private async void Grid_Loaded(object sender, RoutedEventArgs e)
    {
        IsWin11 = Environment.OSVersion.Version >= new Version(10, 0, 22000);
        InitializeLanguageSelector();
        InitializeDefaultUserDataFolder();
        CheckWritePermission();
        CheckWebView2Support();
        await CheckWebpDecoderSupportAsync();
    }





    private void InitializeLanguageSelector()
    {
        ComboBox_Language.Items.Add(new ComboBoxItem { Content = Lang.SettingPage_FollowSystem, Tag = "" });
        ComboBox_Language.SelectedIndex = 0;
        foreach (var (title, code) in Localization.LanguageList)
        {
            var item = new ComboBoxItem { Content = title, Tag = code };
            ComboBox_Language.Items.Add(item);
            if (code == AppConfig.Language) ComboBox_Language.SelectedItem = item;
        }
        ComboBox_Language.SelectionChanged += (_, _) =>
        {
            var selected = (ComboBoxItem)ComboBox_Language.SelectedItem;
            AppConfig.SetLanguage((string)selected.Tag);
            ((ComboBoxItem)ComboBox_Language.Items[0]).Content = Lang.SettingPage_FollowSystem;
            Bindings.Update();
        };
    }

    private ShadeNetworkOptions GetNetworkDraft() => new()
    {
        DownloadSource = DownloadSource.Trim(),
        ProxyUrl = string.IsNullOrWhiteSpace(ProxyAddress) ? null : ProxyAddress.Trim(),
        DohUrl = string.IsNullOrWhiteSpace(DohEndpoint) ? null : DohEndpoint.Trim(),
        DohBootstrapDns = string.IsNullOrWhiteSpace(DohBootstrapDns) ? null : DohBootstrapDns.Trim(),
        EnableEch = EnableEch,
        CurlPath = string.IsNullOrWhiteSpace(CurlPath) ? null : CurlPath.Trim(),
    };

    [RelayCommand]
    private async Task ProbeNetworkAsync() => await RunNetworkProbeAsync(sources: false);

    [RelayCommand]
    private async Task ProbeSourcesAsync() => await RunNetworkProbeAsync(sources: true);

    [RelayCommand]
    private void CancelNetworkProbe() => _networkProbe?.Cancel();

    private async Task RunNetworkProbeAsync(bool sources)
    {
        using var cancellation = new CancellationTokenSource();
        _networkProbe = cancellation;
        IsProbing = true;
        try
        {
            NetworkProbeStatus = Lang.WelcomeView_NetworkProbeRunning;
            var options = GetNetworkDraft();
            var service = AppConfig.GetService<ShadeNetworkService>();
            NetworkProbeStatus = sources ? await service.ProbeSourcesAsync(options, cancellation.Token)
                : await service.ProbeAsync(options, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            NetworkProbeStatus = Lang.Common_Cancel;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Probe welcome network draft");
            NetworkProbeStatus = ex.Message;
        }
        finally
        {
            _networkProbe = null;
            IsProbing = false;
        }
    }

    private void InitializeDefaultUserDataFolder()
    {
        try
        {
            string? parentFolder = new DirectoryInfo(AppContext.BaseDirectory).Parent?.FullName;
            if (AppConfig.IsPortable)
            {
                UserDataFolder = parentFolder;
            }
            else if (AppConfig.IsAppInRemovableStorage)
            {
                UserDataFolder = Path.Combine(Path.GetPathRoot(AppContext.BaseDirectory)!, ".StarwardData");
            }
            else
            {
#if DEBUG
                UserDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Starward");
#else
                UserDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Starward");
#endif
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }



    private void CheckWritePermission()
    {
        try
        {
            UserDataFolderErrorMessage = null;
            CanStartStarward = false;
            if (string.IsNullOrWhiteSpace(UserDataFolder) || !Path.IsPathFullyQualified(UserDataFolder))
            {
                UserDataFolderErrorMessage = Lang.DownloadGamePage_TheFolderDoesNotExist;
                return;
            }
            string folder = Path.GetFullPath(UserDataFolder);
            Directory.CreateDirectory(folder);
            if (folder == Path.GetPathRoot(folder))
            {
                UserDataFolderErrorMessage = Lang.LauncherPage_PleaseDoNotSelectTheRootDirectoryOfADrive;
                return;
            }
            string normalizedFolder = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string normalizedBaseDir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (normalizedFolder.StartsWith(normalizedBaseDir, StringComparison.OrdinalIgnoreCase))
            {
                UserDataFolderErrorMessage = Lang.SelectDirectoryPage_AutoDeleteAfterUpdate;
                return;
            }
            var file = Path.Combine(folder, Guid.CreateVersion7().ToString());
            File.WriteAllBytes(file, "Write permission test."u8);
            File.Delete(file);
            CanStartStarward = true;
        }
        catch (UnauthorizedAccessException ex)
        {
            // 没有写入权限
            UserDataFolderErrorMessage = Lang.SelectDirectoryPage_NoWritePermission;
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            UserDataFolderErrorMessage = ex.Message;
            Debug.WriteLine(ex);
        }

    }



    [RelayCommand]
    private async Task ChangeUserDataFolderAsync()
    {
        try
        {
            string? folder = await FileDialogHelper.PickFolderAsync(Content.XamlRoot);
            if (Directory.Exists(folder))
            {
                UserDataFolder = folder;
                CheckWritePermission();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }




    private void CheckWebView2Support()
    {
        try
        {
            WebView2Version = CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }




    private async Task CheckWebpDecoderSupportAsync()
    {
        try
        {
            // 一个webp图片
            byte[] bytes = Convert.FromBase64String("UklGRiQAAABXRUJQVlA4IBgAAAAwAQCdASoBAAEAAgA0JaQAA3AA/vv9UAA=");
            using MemoryStream ms = new MemoryStream(bytes);
            BitmapDecoder decoder = await BitmapDecoder.CreateAsync(BitmapDecoder.WebpDecoderId, ms.AsRandomAccessStream());
            WebpDecoderSupport = true;
        }
        catch (Exception ex)
        {
            // 0x88982F8B
            Debug.WriteLine(ex);
        }
    }



    private async void Hyperlink_Click(Microsoft.UI.Xaml.Documents.Hyperlink sender, Microsoft.UI.Xaml.Documents.HyperlinkClickEventArgs args)
    {
        try
        {
            if (sender.NavigateUri.Scheme is "http" or "https")
            {
                return;
            }
            await Launcher.LaunchUriAsync(sender.NavigateUri);
        }
        catch { }
    }



    [RelayCommand]
    private void Start()
    {
        try
        {
            IsStarting = true;
            ShadeNetworkOptions? draft = ConfigureShadeNetwork ? GetNetworkDraft() : null;
            if (draft is not null) ShadeNetworkService.ValidateOptions(draft);
            if (!Directory.Exists(UserDataFolder))
            {
                UserDataFolderErrorMessage = Lang.DownloadGamePage_TheFolderDoesNotExist;
                CanStartStarward = false;
                return;
            }
            AppConfig.UserDataFolder = UserDataFolder;
            DatabaseService.SetDatabase(UserDataFolder);
            GameFileDatabase.SetDatabase(UserDataFolder);
            if (draft is not null)
            {
                var network = AppConfig.GetService<ShadeNetworkService>();
                var options = network.ReadOptionsForEditing();
                options.DownloadSource = draft.DownloadSource;
                options.ProxyUrl = draft.ProxyUrl;
                options.DohUrl = draft.DohUrl;
                options.DohBootstrapDns = draft.DohBootstrapDns;
                options.EnableEch = draft.EnableEch;
                options.CurlPath = draft.CurlPath;
                network.SaveOptions(options);
            }
            AppConfig.SaveConfiguration();
            MainView.ShadeSetupRequested = OpenShadeSetup;
            _taskCompletionSource.SetResult(true);
            this.Close();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Complete welcome setup");
            UserDataFolderErrorMessage = ex.Message;
        }
        finally { IsStarting = false; }
    }



}
