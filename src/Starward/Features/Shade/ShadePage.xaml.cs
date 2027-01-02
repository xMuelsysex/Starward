using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Features;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;

namespace Starward.Features.Shade;

public sealed partial class ShadePage : PageBase
{
    private readonly ShadeService _service = AppConfig.GetService<ShadeService>();
    private readonly ShadeInstallService _installer = AppConfig.GetService<ShadeInstallService>();
    private readonly ShadeNetworkService _network = AppConfig.GetService<ShadeNetworkService>();
    private readonly ShadeToolService _tools = AppConfig.GetService<ShadeToolService>();
    private readonly ILogger<ShadePage> _logger = AppConfig.GetLogger<ShadePage>();
    private CancellationTokenSource? _operation;
    private CancellationTokenSource? _automaticTime;
    private DispatcherTimer? _timeDisplay;
    private readonly Stopwatch _timeSampleElapsed = new();
    private ShadeTimeResult? _timeSample;
    private ShadeProfile _profile = new();
    private CancellationTokenSource? _packageReadCancellation;
    private Task _packageRead = Task.CompletedTask;

    public bool IsBusy { get; set => SetProperty(ref field, value); }
    public bool IsIdle => !IsBusy;
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusText);
    public string StatusText { get; set => SetProperty(ref field, value); } = "";
    public InfoBarSeverity StatusSeverity { get; set => SetProperty(ref field, value); }
    public double ProgressValue { get; set => SetProperty(ref field, value); }
    public bool IsProgressIndeterminate { get; set => SetProperty(ref field, value); } = true;
    public string ProgressText { get; set => SetProperty(ref field, value); } = "";
    public string DownloadTaskStatus { get; set => SetProperty(ref field, value); } = "";
    public IReadOnlyList<ShadeDownloadTask> DownloadTasks { get; set => SetProperty(ref field, value); } = [];
    public ShadeDownloadTask? SelectedDownloadTask { get; set => SetProperty(ref field, value); }
    public bool IsFirstSetup { get; set => SetProperty(ref field, value); }
    public string ImportVersion { get; set => SetProperty(ref field, value); } = "";
    public bool ShowPreview { get; set => SetProperty(ref field, value); }
    public IReadOnlyList<ShadeFramework> Frameworks => ShadeSettings.Current.Frameworks;
    public ShadeFramework? SelectedFramework
    {
        get;
        set
        {
            if (SetProperty(ref field, value)) { Releases = []; SelectedRelease = null; }
        }
    }
    public bool InstallToBothFrameworks { get; set => SetProperty(ref field, value); }
    public bool InitializeBothFrameworks { get; set => SetProperty(ref field, value); }
    public IReadOnlyList<ShadeSpaceEntry> SpaceEntries { get; set => SetProperty(ref field, value); } = [];
    public ShadeSpaceEntry? SelectedSpaceEntry
    {
        get; set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(CanCleanSelectedSpace)); }
    }
    public bool CanCleanSelectedSpace => SelectedSpaceEntry?.CanClean == true;
    public string SpaceStatus { get; set => SetProperty(ref field, value); } = "点击统计读取实际目录占用。";
    public IReadOnlyList<ShadeRelease> Releases { get; set => SetProperty(ref field, value); } = [];
    public ShadeRelease? SelectedRelease { get; set => SetProperty(ref field, value); }
    public IReadOnlyList<ShadePackage> Packages { get; set => SetProperty(ref field, value); } = [];
    public IReadOnlyList<ShadePreset> Presets { get; set => SetProperty(ref field, value); } = [];
    public IReadOnlyList<ShadeCatalogItem> Catalog { get; set => SetProperty(ref field, value); } = [];
    public IReadOnlyList<ShadeGameBackup> GameBackups { get; set => SetProperty(ref field, value); } = [];
    public ShadePreset? SelectedPreset { get; set => SetProperty(ref field, value); }
    public ShadeGameBackup? SelectedBackup { get; set => SetProperty(ref field, value); }
    public string PackageStatus { get; set => SetProperty(ref field, value); } = "尚未安装框架。";
    public string? ReShadeDll { get; set => SetProperty(ref field, value); }
    public IReadOnlyList<string> ReShadeVersions { get; set => SetProperty(ref field, value); } = [];
    public string ReShadeVersion { get; set => SetProperty(ref field, value); } = "";
    public bool ReShadeAddon { get; set => SetProperty(ref field, value); } = true;
    public bool EnableForGame { get; set => SetProperty(ref field, value); }
    public string StoragePath => _service.Root;
    public bool BackupPresets { get; set => SetProperty(ref field, value); } = true;
    public bool BackupConfiguration { get; set => SetProperty(ref field, value); } = true;
    public bool BackupShaders { get; set => SetProperty(ref field, value); }
    public bool BackupScreenshots { get; set => SetProperty(ref field, value); }
    public ShadeBackupPreview? ContentBackupPreview
    {
        get;
        set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(ContentBackupDescription)); }
    }
    public string ContentBackupDescription => ContentBackupPreview?.Description ?? "请选择 ZIP 或 7z 查看清单；预览保持文件原样。";
    public IReadOnlyList<ShadeBackupConflictOption> BackupConflictOptions { get; } =
    [
        new(ShadeBackupConflict.SeparateFolder, "预设放入独立目录"),
        new(ShadeBackupConflict.SkipExisting, "保留同名预设，补充缺失项"),
        new(ShadeBackupConflict.Overwrite, "覆盖同名预设"),
    ];
    public ShadeBackupConflictOption? SelectedBackupConflict { get; set => SetProperty(ref field, value); }
    public IReadOnlyList<ShadeLaunchOption> LaunchOptions { get; } = [new(ShadeLaunchMode.Game, "着色器 + 游戏"), new(ShadeLaunchMode.InjectorOnly, "仅启动注入器"), new(ShadeLaunchMode.CustomProcess, "自定义目标进程"), new(ShadeLaunchMode.Photography, "着色器 + 摄影插件"), new(ShadeLaunchMode.PhotographyOnly, "仅摄影插件"), new(ShadeLaunchMode.ExternalStarward, "着色器 + 外部 Starward")];
    public IReadOnlyList<ShadePolicyOption> PresetPolicies { get; } = [new(ShadePresetPolicy.Versioned, "按版本保留"), new(ShadePresetPolicy.Keep, "保留旧预设"), new(ShadePresetPolicy.Replace, "更新覆盖同名预设")];
    public ShadeLaunchOption? SelectedLaunch { get; set => SetProperty(ref field, value); }
    public ShadePolicyOption? SelectedPolicy { get; set => SetProperty(ref field, value); }
    public string? PluginDirectory { get; set => SetProperty(ref field, value); }
    public string? CustomProcess { get; set => SetProperty(ref field, value); }
    public string? ExternalStarward { get; set => SetProperty(ref field, value); }
    public bool PopupWindow { get; set => SetProperty(ref field, value); }
    public bool DirectX12 { get; set => SetProperty(ref field, value); }
    public bool IncludeSavedPluginBindings { get; set => SetProperty(ref field, value); }
    public string PluginRepairStatus { get; set => SetProperty(ref field, value); } = "按当前目录修复；可选包含其他已保存区服绑定，同目录只处理一次。";
    public bool UseNtp { get; set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(UseHttpTime)); } } = true;
    public bool UseHttpTime => !UseNtp;
    public IReadOnlyList<string> NtpHosts => ShadeSettings.Current.NtpHosts;
    public IReadOnlyList<string> HttpTimeUrls => ShadeSettings.Current.HttpTimeUrls;
    public string? SelectedNtpHost { get; set => SetProperty(ref field, value); } = ShadeSettings.Current.NtpHosts[0];
    public string? SelectedHttpTimeUrl { get; set => SetProperty(ref field, value); } = ShadeSettings.Current.HttpTimeUrls[0];
    public double TimeSyncIntervalSeconds { get; set => SetProperty(ref field, value); } = ShadeSettings.Current.TimeSyncIntervalSeconds;
    public double TimeSyncMinIntervalSeconds => ShadeSettings.Current.TimeSyncMinIntervalSeconds;
    public double TimeSyncMaxIntervalSeconds => ShadeSettings.Current.TimeSyncMaxIntervalSeconds;
    public string ClockStatus { get; set => SetProperty(ref field, value); } = "点击查询获取网络时间样本，显示刷新保持系统时间原样。";
    public bool AutomaticTime
    {
        get;
        set
        {
            if (SetProperty(ref field, value)) OnPropertyChanged(nameof(CanStartAutomaticTime));
        }
    }
    public bool CanStartAutomaticTime => !AutomaticTime;
    public string TimeStatus { get; set => SetProperty(ref field, value); } = "校时需要系统权限，只在本页面开启期间按授权运行。";
    public string Report { get; set => SetProperty(ref field, value); } = "";
    public string BandwidthStatus { get; set => SetProperty(ref field, value); } = "单次下载测量，沿用已保存的模块网络配置。";
    public IReadOnlyList<ShadeEndpoint> Sources => ShadeSettings.Current.DownloadSources;
    public IReadOnlyList<ShadeDohEndpoint> DohProviders => ShadeSettings.Current.DohProviders;
    public ShadeEndpoint? SelectedSource { get; set => SetProperty(ref field, value); }
    public ShadeDohEndpoint? SelectedDoh { get; set => SetProperty(ref field, value); }
    public string DownloadSource { get; set => SetProperty(ref field, value); } = "";
    public string? ProxyUrl { get; set => SetProperty(ref field, value); }
    public string? DohUrl { get; set => SetProperty(ref field, value); }
    public string? DohBootstrapDns { get; set => SetProperty(ref field, value); }
    public bool EnableEch { get; set => SetProperty(ref field, value); }
    public string? CurlPath { get; set => SetProperty(ref field, value); }
    public bool CheckUpdatesOnOpen { get; set => SetProperty(ref field, value); }
    public bool CheckHoYoShadeUpdates { get; set => SetProperty(ref field, value); } = true;
    public bool CheckOpenHoYoShadeUpdates { get; set => SetProperty(ref field, value); } = true;
    public string NetworkStatus { get; set => SetProperty(ref field, value); } = "";
    public ShadePackage? SelectedPackage
    {
        get;
        set
        {
            if (!SetProperty(ref field, value)) return;
            if (value is not null) SelectedFramework = Frameworks.Single(framework => framework.Name == value.Framework);
            _packageRead = ReadSelectedPackageAsync(_profile.Preset);
            ObservePackageReadAsync(_packageRead);
        }
    }

    public ShadePage() { InitializeComponent(); SelectedFramework = Frameworks[0]; SelectedPolicy = PresetPolicies[0]; SelectedBackupConflict = BackupConflictOptions[0]; }
    protected override void OnLoaded()
    {
        _network.DownloadTasksChanged += OnDownloadTasksChanged;
        _timeDisplay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ShadeSettings.Current.TimeDisplayIntervalMilliseconds) };
        _timeDisplay.Tick += OnTimeDisplayTick;
        _timeDisplay.Start();
        _ = RunAsync(async token =>
        {
            Reload();
            RefreshDownloadTasks();
            if (CheckUpdatesOnOpen) { Releases = await _installer.GetReleasesAsync(ShowPreview, token, SelectedFramework); SelectedRelease = Releases.FirstOrDefault(); }
        }, "配置已读取。运行时兼容性以实际运行日志为准。");
    }
    protected override void OnUnloaded()
    {
        _network.DownloadTasksChanged -= OnDownloadTasksChanged;
        _operation?.Cancel(); _automaticTime?.Cancel(); AutomaticTime = false;
        _packageReadCancellation?.Cancel();
        if (_timeDisplay is not null) { _timeDisplay.Stop(); _timeDisplay.Tick -= OnTimeDisplayTick; _timeDisplay = null; }
    }
    private void OnDownloadTasksChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(() =>
    {
        if (IsLoaded) RefreshDownloadTasks();
    });

    private void Reload()
    {
        _profile = _service.GetProfile(CurrentGameBiz);
        ReloadPackages(_profile.PackageId);
        EnableForGame = _profile.Enabled; ReShadeDll = _profile.ReShadeDll;
        SelectedLaunch = LaunchOptions.Single(item => item.Mode == _profile.LaunchMode);
        PluginDirectory = _profile.PluginDirectory; CustomProcess = _profile.CustomProcess; ExternalStarward = _profile.ExternalStarward;
        PopupWindow = _profile.PopupWindow; DirectX12 = _profile.DirectX12;
        GameBackups = _service.GetGameBackups(CurrentGameBiz); SelectedBackup = GameBackups.FirstOrDefault();
        var network = _network.ReadOptionsForEditing(); DownloadSource = network.DownloadSource; ProxyUrl = network.ProxyUrl; DohUrl = network.DohUrl;
        DohBootstrapDns = network.DohBootstrapDns;
        EnableEch = network.EnableEch; CurlPath = network.CurlPath; CheckUpdatesOnOpen = network.CheckUpdatesOnOpen;
        ShowPreview = network.IncludePreviewUpdates; CheckHoYoShadeUpdates = network.CheckHoYoShadeUpdates;
        CheckOpenHoYoShadeUpdates = network.CheckOpenHoYoShadeUpdates;
    }
    private void ReloadPackages(string? id)
    {
        Packages = _service.GetPackages(); IsFirstSetup = Packages.Count == 0;
        SelectedPackage = Packages.FirstOrDefault(package => package.Id == id);
    }
    private async Task ReadSelectedPackageAsync(string? preset)
    {
        _packageReadCancellation?.Cancel();
        _packageReadCancellation?.Dispose();
        _packageReadCancellation = new();
        var token = _packageReadCancellation.Token;
        var package = SelectedPackage;
        var biz = CurrentGameBiz;
        Presets = []; SelectedPreset = null;
        PackageStatus = package is null ? "尚未安装框架。" : "正在读取框架与预设…";
        if (package is null) return;
        var snapshot = await Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            var presets = _service.GetPresets(biz, package);
            token.ThrowIfCancellationRequested();
            string status = _service.GetPackageStatus(package);
            token.ThrowIfCancellationRequested();
            return (Presets: presets, Status: status);
        }, token);
        token.ThrowIfCancellationRequested();
        if (!IsLoaded || !ReferenceEquals(package, SelectedPackage) || biz != CurrentGameBiz) return;
        Presets = snapshot.Presets;
        SelectedPreset = Presets.FirstOrDefault(item => item.RelativePath == preset);
        PackageStatus = snapshot.Status;
    }
    private async void ObservePackageReadAsync(Task read)
    {
        try { await read; }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Read Shade package");
            if (IsLoaded && ReferenceEquals(read, _packageRead))
            {
                PackageStatus = ex.Message;
                StatusSeverity = InfoBarSeverity.Error; StatusText = ex.Message; OnPropertyChanged(nameof(HasStatus));
            }
        }
    }
    private async Task AwaitPackageReadAsync()
    {
        Task read;
        do
        {
            read = _packageRead;
            try { await read; }
            catch (OperationCanceledException) when (!ReferenceEquals(read, _packageRead)) { }
        } while (!ReferenceEquals(read, _packageRead));
    }
    private async Task RefreshPresetSelectionAsync(string? preset)
    {
        _packageRead = ReadSelectedPackageAsync(preset);
        await AwaitPackageReadAsync();
    }
    private ShadePackage Package => SelectedPackage ?? throw new InvalidOperationException("请先选择已安装框架。");
    private IProgress<ShadeProgress> Progress => new Progress<ShadeProgress>(value => { ProgressValue = value.Percent; IsProgressIndeterminate = value.Total is null && value.CompletionPercent is null; ProgressText = value.Message + " · " + value.Detail; });
    private async Task RunAsync(Func<CancellationToken, Task> action, string success, bool awaitPresets = false)
    {
        if (IsBusy) return;
        IsBusy = true; OnPropertyChanged(nameof(IsIdle)); _operation = new();
        ProgressText = "正在处理"; IsProgressIndeterminate = true;
        try
        {
            Task previousRead = _packageRead;
            if (awaitPresets) await AwaitPackageReadAsync().WaitAsync(_operation.Token);
            _operation.Token.ThrowIfCancellationRequested();
            await action(_operation.Token);
            if (!ReferenceEquals(previousRead, _packageRead)) await AwaitPackageReadAsync().WaitAsync(_operation.Token);
            _operation.Token.ThrowIfCancellationRequested();
            StatusSeverity = InfoBarSeverity.Success; StatusText = success;
        }
        catch (ShadeDownloadInterruptedException ex) { StatusSeverity = InfoBarSeverity.Informational; StatusText = ex.Message; }
        catch (OperationCanceledException) when (_operation.IsCancellationRequested) { StatusSeverity = InfoBarSeverity.Informational; StatusText = "操作已取消，已有版本和已下载文件保留。"; }
        catch (OperationCanceledException ex) { _logger.LogError(ex, "Shade network timeout {GameBiz}", CurrentGameBiz); StatusSeverity = InfoBarSeverity.Error; StatusText = "网络请求超时，已完成的版本和下载部分文件已保留。"; }
        catch (Exception ex) { _logger.LogError(ex, "Shade operation {GameBiz}", CurrentGameBiz); StatusSeverity = InfoBarSeverity.Error; StatusText = ex.Message; }
        finally { _operation.Dispose(); _operation = null; IsBusy = false; OnPropertyChanged(nameof(IsIdle)); RefreshDownloadTasks(); OnPropertyChanged(nameof(HasStatus)); }
    }
    [RelayCommand] private void Cancel() => _operation?.Cancel();
    [RelayCommand] private void RefreshDownloadTasks()
    {
        try
        {
            string? selected = SelectedDownloadTask?.Name;
            DownloadTasks = _network.GetDownloadTasks();
            SelectedDownloadTask = DownloadTasks.FirstOrDefault(task => task.Name == selected) ?? DownloadTasks.FirstOrDefault();
            DownloadTaskStatus = DownloadTasks.Any(task => task.Received is null) ? "部分任务读取失败，原因见对应条目；可在分类空间中检查原文件。" : "";
        }
        catch (Exception ex) { _logger.LogError(ex, "Read Shade download tasks"); DownloadTaskStatus = "读取任务失败：" + ex.Message; }
    }
    [RelayCommand] private void PauseDownload()
    {
        try
        {
            var task = SelectedDownloadTask ?? throw new InvalidOperationException("请选择下载任务。");
            _network.PauseDownload(task.Name);
            StatusSeverity = InfoBarSeverity.Informational; StatusText = "已请求暂停，正在等待传输释放文件；部分下载保留。";
        }
        catch (Exception ex) { _logger.LogError(ex, "Pause Shade download"); StatusSeverity = InfoBarSeverity.Error; StatusText = ex.Message; }
        OnPropertyChanged(nameof(HasStatus));
    }
    [RelayCommand] private Task ResumeDownloadAsync() => RunAsync(async token =>
    {
        var task = SelectedDownloadTask ?? throw new InvalidOperationException("请选择下载任务。");
        await _network.ResumeDownloadAsync(task.Name, Progress, token);
    }, "下载文件已完成；通过原安装或 DLL 提取入口应用，将复用该文件。");
    [RelayCommand] private async Task StopDownloadAsync()
    {
        var task = SelectedDownloadTask;
        if (task is null) return;
        if (!await ConfirmAsync("停止并清理下载任务", $"停止 {task.Name} 并清理该任务的部分文件、请求头和记录。已完成的下载和已发布版本保留。继续？")) return;
        try
        {
            await _network.StopDownloadAsync(task.Name);
            StatusSeverity = InfoBarSeverity.Success; StatusText = "任务已停止，对应部分文件及记录已清理。";
        }
        catch (Exception ex) { _logger.LogError(ex, "Stop Shade download"); StatusSeverity = InfoBarSeverity.Error; StatusText = ex.Message; }
        finally
        {
            SpaceEntries = []; SelectedSpaceEntry = null;
            SpaceStatus = "下载缓存已变化，请重新统计分类空间。";
        }
        OnPropertyChanged(nameof(HasStatus));
        RefreshDownloadTasks();
    }
    [RelayCommand] private Task RefreshReleasesAsync() => RunAsync(async token => { Releases = await _installer.GetReleasesAsync(ShowPreview, token, SelectedFramework); SelectedRelease = Releases.FirstOrDefault(); }, "版本列表已更新。");
    [RelayCommand] private Task QuickSetupAsync() => RunAsync(async token =>
    {
        var framework = SelectedFramework ?? throw new InvalidOperationException("请选择框架。");
        var targets = InitializeBothFrameworks ? Frameworks.ToArray() : [framework];
        var releases = await _installer.GetReleasesAsync(false, token);
        var plan = new List<(ShadeFramework Framework, ShadeRelease Release)>();
        foreach (var target in targets)
        {
            var release = releases.FirstOrDefault(item => item.Assets.Any(asset => ShadeInstallService.MatchesFramework(asset, target)))
                ?? throw new InvalidOperationException(target.Name + " 没有稳定版本。");
            plan.Add((target, release));
        }
        Catalog = await _installer.GetCatalogAsync(token);
        var items = Catalog.Where(item => item.IncludeInFullInstall).ToArray();
        await ConfirmInstallationAsync(string.Join(Environment.NewLine,
            plan.Select(item => _service.GetInstallationIntent(item.Framework.Name, item.Release.Tag)))
            + $"\n每个目标安装 {items.Length} 项全量组件。按顺序发布，失败或取消保留已完成版本；区服绑定保持原样。", token);
        var policy = SelectedPolicy!.Policy;
        foreach (var target in plan)
        {
            token.ThrowIfCancellationRequested();
            var package = await _installer.InstallFrameworkAsync(target.Framework, target.Release, policy, Progress, token);
            ReloadPackages(package.Id);
            if (items.Length > 0) package = await _installer.InstallComponentsAsync(package, items, Progress, token);
            ReloadPackages(package.Id);
        }
    }, "初始化完成：稳定框架、全部可下载效果包与已启用 Addon 已安装。请选择预设并保存区服配置。");
    [RelayCommand] private Task InstallReleaseAsync() => RunAsync(async token =>
    {
        var framework = SelectedFramework ?? throw new InvalidOperationException("请选择框架。");
        var release = SelectedRelease ?? throw new InvalidOperationException("请选择版本。");
        await ConfirmInstallationAsync(_service.GetInstallationIntent(framework.Name, release.Tag)
            + "\n所选版本发布为新目录，旧版本与区服绑定保留。", token);
        var package = await _installer.InstallFrameworkAsync(framework, release, SelectedPolicy!.Policy, Progress, token);
        ReloadPackages(package.Id);
    }, "框架已安装，旧版保留。请确认预设并保存游戏配置。");
    [RelayCommand] private async Task ImportPackageAsync()
    {
        string? path = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("Framework ZIP", ".zip")); if (path is null) return;
        await RunAsync(async token =>
        {
            var framework = SelectedFramework ?? throw new InvalidOperationException("请选择框架。");
            string version = ImportVersion.Trim();
            await ConfirmInstallationAsync(_service.GetInstallationIntent(framework.Name, version)
                + "\n来源：" + Path.GetFileName(path) + "\n导入发布为新目录，原版本与区服绑定保留。", token);
            var package = await _service.ImportPackageAsync(path, version, framework.Name, SelectedPolicy!.Policy, token);
            ReloadPackages(package.Id);
        }, "本地框架已导入。");
    }
    [RelayCommand] private Task LoadCatalogAsync() => RunAsync(async token => Catalog = await _installer.GetCatalogAsync(token), "效果和Addon清单已更新。");
    [RelayCommand] private void SelectAllComponents() { foreach (var item in Catalog) item.Selected = item.IncludeInFullInstall; }
    [RelayCommand] private void SelectBasicComponents() { foreach (var item in Catalog) item.Selected = item.Basic; }
    [RelayCommand] private Task InstallComponentsAsync() => RunAsync(async token =>
    {
        var primary = Package;
        var targets = InstallToBothFrameworks
            ? Frameworks.Select(framework => framework.Name == primary.Framework ? primary
                : Packages.FirstOrDefault(package => package.Framework == framework.Name)
                  ?? throw new InvalidOperationException($"请先安装 {framework.Name} 框架。")).ToArray()
            : [primary];
        var items = Catalog.Where(item => item.Selected).ToArray();
        string selectedId = primary.Id;
        foreach (var target in targets)
        {
            var package = await _installer.InstallComponentsAsync(target, items, Progress, token);
            if (target.Id == primary.Id) selectedId = package.Id;
            ReloadPackages(selectedId);
        }
    }, "组件已发布为新版本，旧版保留；请重新确认并保存游戏绑定。");
    private async void Button_SelectEffects_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ShadeCatalogItem item }) await SelectEffectsAsync(item);
    }

    [RelayCommand] private async Task SelectEffectsAsync(ShadeCatalogItem? item)
    {
        if (item is null || item.EffectFiles.Length == 0) return;
        var list = new ListView { ItemsSource = item.EffectFiles, SelectionMode = ListViewSelectionMode.Multiple, MaxHeight = 400 };
        foreach (string effect in item.SelectedEffects) list.SelectedItems.Add(effect);
        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = item.Name + " · 效果文件", Content = list, PrimaryButtonText = "保存选择", CloseButtonText = "取消" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) item.SelectedEffects = list.SelectedItems.Cast<string>().ToArray();
    }
    [RelayCommand] private async Task ImportEffectsAsync()
    {
        string? file = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("Effects ZIP", ".zip")); if (file is null) return;
        await RunAsync(async token => { var package = await _service.ImportLocalEffectsAsync(Package, file, true, token); ReloadPackages(package.Id); }, "本地资源已安装为新组件版本。");
    }
    [RelayCommand] private async Task ImportEffectFolderAsync()
    {
        string? folder = await FileDialogHelper.PickFolderAsync(XamlRoot); if (folder is null) return;
        await RunAsync(async token => { var package = await _service.ImportLocalEffectsAsync(Package, folder, false, token); ReloadPackages(package.Id); }, "资源目录已导入。");
    }
    [RelayCommand] private async Task RemovePackageAsync()
    {
        var package = SelectedPackage; if (package is null || !await ConfirmAsync("卸载框架版本", $"将永久删除 {package.DisplayName} 的组件目录；用户预设和其他版本保留。继续？")) return;
        await RunAsync(async _ => { await _service.RemovePackageAsync(package); ReloadPackages(null); }, "版本已卸载。");
    }
    [RelayCommand] private async Task RemoveEffectsAsync()
    {
        if (!await ConfirmAsync("清除着色器组件", "创建移除所有效果/纹理/Addon的新版本，原版本保留。继续？")) return;
        await RunAsync(async token => { var package = await _service.RemoveEffectsAsync(Package, token); ReloadPackages(package.Id); }, "已创建不含效果包的新版本。");
    }
    [RelayCommand] private async Task ResetRuntimeAsync()
    {
        if (!await ConfirmAsync("重置运行副本配置", "将删除当前区服所有会话副本根目录的 ReShade.ini。游戏配置和预设保留；请先关闭游戏和运行时。继续？")) return;
        await RunAsync(_ => _service.ResetRuntimeConfigAsync(CurrentGameBiz), "运行副本配置已重置，下次启动重新生成。");
    }
    [RelayCommand] private async Task ImportPresetAsync()
    {
        string? path = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("Preset", ".ini")); if (path is null) return;
        await RunAsync(async _ => { var package = Package; var preset = await _service.ImportPresetAsync(CurrentGameBiz, path); await RefreshPresetSelectionAsync(preset.RelativePath); }, "用户预设已导入。");
    }
    [RelayCommand] private Task RefreshPresetsAsync() => RunAsync(_ => RefreshPresetSelectionAsync(_profile.Preset), "已重新读取用户预设与历史会话文件。");
    [RelayCommand] private Task ImportCurrentPresetAsync() => RunAsync(async _ =>
    {
        var preset = await _service.ImportCurrentPresetAsync(CurrentGameBiz);
        await RefreshPresetSelectionAsync(preset.RelativePath);
    }, "最近会话当前选中的预设已导入为用户副本，请保存区服配置。");
    [RelayCommand] private Task EditPresetAsync() => RunAsync(async _ =>
    {
        var package = Package; var preset = await _service.CreateEditablePresetAsync(CurrentGameBiz, package, SelectedPreset ?? throw new InvalidOperationException("请选择预设。"));
        await RefreshPresetSelectionAsync(preset.RelativePath);
        Process.Start(new ProcessStartInfo("notepad.exe") { ArgumentList = { _service.GetPresetPath(CurrentGameBiz, package, preset) }, UseShellExecute = false });
    }, "已打开用户预设副本，编辑后保存并重新启动生效。", awaitPresets: true);
    [RelayCommand] private Task GetReShadeVersionsAsync() => RunAsync(async token => { ReShadeVersions = await _service.GetReShadeVersionsAsync(_network, token); ReShadeVersion = ReShadeVersions.FirstOrDefault() ?? ""; }, "ReShade版本已读取。");
    [RelayCommand] private Task DownloadReShadeAsync() => RunAsync(async token => ReShadeDll = await _service.DownloadReShadeAsync(_network, ReShadeVersion, ReShadeAddon, Progress, token), "ReShade DLL已提取到管理目录，保存配置后生效。");
    [RelayCommand] private async Task SelectReShadeAsync()
    {
        string? path = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("ReShade64", ".dll")); if (path is not null) await RunAsync(async _ => ReShadeDll = await _service.ImportReShadeAsync(path), "DLL已纳管。");
    }
    [RelayCommand] private void UsePackagedReShade() => ReShadeDll = null;
    [RelayCommand] private Task SaveAsync() => RunAsync(_ =>
    {
        var profile = new ShadeProfile { Revision = _profile.Revision, Enabled = EnableForGame, PackageId = SelectedPackage?.Id, Preset = SelectedPreset?.RelativePath, ReShadeDll = ReShadeDll,
            LaunchMode = SelectedLaunch!.Mode, PluginDirectory = PluginDirectory, CustomProcess = CustomProcess, ExternalStarward = ExternalStarward, PopupWindow = PopupWindow, DirectX12 = DirectX12 };
        _profile = _service.SaveProfile(CurrentGameBiz, profile); return Task.CompletedTask;
    }, "当前区服配置已保存；启用后的运行副作用仍需逐次确认。", awaitPresets: true);
    [RelayCommand] private Task ReloadProfileAsync() => RunAsync(_ => { Reload(); return Task.CompletedTask; }, "已载入磁盘配置，页面未保存的编辑已放弃。");
    [RelayCommand] private Task CopyInjectionCommandAsync() => RunAsync(_ =>
    {
        CopyText(_service.GetInjectionCommand(CurrentGameBiz, Package, SelectedLaunch!.Mode, CustomProcess));
        return Task.CompletedTask;
    }, "注入命令已复制，外部执行使用所选组件目录；原生会话配置保持原样。");
    [RelayCommand] private Task CopyReShadeDllPathAsync() => RunAsync(_ =>
    {
        CopyText(_service.GetReShadeDllPath(Package, ReShadeDll));
        return Task.CompletedTask;
    }, "ReShade DLL 路径已复制。");
    private static void CopyText(string text)
    {
        var data = new DataPackage(); data.SetText(text); Clipboard.SetContent(data);
    }
    [RelayCommand] private async Task BindPluginAsync()
    {
        string? folder = await FileDialogHelper.PickFolderAsync(XamlRoot); if (folder is null) return;
        await RunAsync(token => { _tools.GetPluginExecutable(CurrentGameBiz, folder); PluginDirectory = folder; return Task.CompletedTask; }, "插件目录已校验，保存配置后生效。");
    }
    [RelayCommand] private void UnbindPlugin() => PluginDirectory = null;
    [RelayCommand] private Task OpenPluginAsync() => RunAsync(token => { string path = PluginDirectory ?? throw new InvalidOperationException("未绑定插件。"); _tools.GetPluginExecutable(CurrentGameBiz, path); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); return Task.CompletedTask; }, "已打开插件目录。");
    [RelayCommand] private async Task SelectExternalAsync()
    {
        string? path = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("Starward", ".exe")); if (path is not null) ExternalStarward = path;
    }
    [RelayCommand] private Task RepairPluginAsync(string? file) => RunAsync(async token =>
    {
        ArgumentNullException.ThrowIfNull(file);
        var targets = _tools.GetPluginRepairTargets(CurrentGameBiz, PluginDirectory, file, IncludeSavedPluginBindings);
        string plan = string.Join('\n', targets.Select(target => $"{target.GameBiz} · {target.Path}"));
        if (!await ConfirmAsync("清理摄影插件文件", $"{plan}\n删除 config 会重置配置；删除 cookies.json 可能丢失登录状态。目录保持原样。确认永久删除所列文件？"))
        { _operation!.Cancel(); token.ThrowIfCancellationRequested(); }
        token.ThrowIfCancellationRequested();
        var results = await _tools.ResetPluginsAsync(targets);
        PluginRepairStatus = $"已删除 {results.Count(item => item.State == ShadePluginRepairState.Deleted)} · 缺失 {results.Count(item => item.State == ShadePluginRepairState.Missing)} · 失败 {results.Count(item => item.State == ShadePluginRepairState.Failed)}\n"
            + string.Join('\n', results.Select(item => $"{item.Target.GameBiz} · {item.Target.Path}\n{item.Detail}"));
        if (results.Any(item => item.State == ShadePluginRepairState.Failed)) throw new IOException("部分插件文件修复失败，逐项结果见修复面板；已完成操作保留。");
    }, "插件文件修复完成，逐项结果见修复面板。");
    private (bool Ntp, string Source) SelectedTimeSource => (UseNtp, (UseNtp ? SelectedNtpHost : SelectedHttpTimeUrl)
        ?? throw new InvalidOperationException("请选择时间源。"));
    private void SetTimeSample(ShadeTimeResult sample)
    {
        _timeSample = sample;
        _timeSampleElapsed.Restart();
        UpdateClockDisplay();
    }
    private void OnTimeDisplayTick(object? sender, object e) => UpdateClockDisplay();
    private void UpdateClockDisplay()
    {
        DateTimeOffset local = DateTimeOffset.Now;
        ClockStatus = $"本地时间：{local:yyyy-MM-dd HH:mm:ss}";
        if (_timeSample is { } sample)
        {
            DateTimeOffset estimate = sample.NetworkTime + _timeSampleElapsed.Elapsed;
            ClockStatus += $"\n网络估计：{estimate.LocalDateTime:yyyy-MM-dd HH:mm:ss} · {sample.Source}\n样本年龄：{_timeSampleElapsed.Elapsed.TotalSeconds:F0} 秒 · 估计偏差：{(estimate - local).TotalMilliseconds:F0} ms";
        }
        else ClockStatus += "\n点击查询获取网络时间样本。";
    }
    [RelayCommand] private Task QueryTimeAsync() => RunAsync(async token =>
    {
        var source = SelectedTimeSource;
        var result = await _tools.GetTimeAsync(source.Ntp, source.Source, token);
        SetTimeSample(result);
        TimeStatus = $"网络时间样本：{result.NetworkTime.LocalDateTime:O}\n偏差：{result.Offset.TotalMilliseconds:F0} ms · {result.Source}";
    }, "时间查询完成，系统时间保持原样。");
    [RelayCommand] private Task SyncTimeAsync() => RunAsync(async token =>
    {
        var source = SelectedTimeSource;
        if (!await ConfirmAsync("修改系统时间", $"将通过 {(source.Ntp ? "NTP" : "HTTP")}：{source.Source} 获取时间并修改系统 UTC 时间；需要相应权限。继续？"))
        { _operation!.Cancel(); token.ThrowIfCancellationRequested(); }
        var result = await _tools.SyncTimeAsync(source.Ntp, source.Source, token);
        SetTimeSample(result);
        TimeStatus = $"已校时：{result.NetworkTime.LocalDateTime:O} · {result.Source}";
    }, "系统时间已同步。");
    [RelayCommand] private void StopAutomaticTime() => _automaticTime?.Cancel();
    [RelayCommand] private async Task StartAutomaticTimeAsync()
    {
        if (_automaticTime is not null) return;
        try
        {
            var source = SelectedTimeSource;
            double seconds = TimeSyncIntervalSeconds;
            if (!double.IsFinite(seconds) || seconds < TimeSyncMinIntervalSeconds || seconds > TimeSyncMaxIntervalSeconds || seconds != Math.Truncate(seconds))
                throw new InvalidOperationException($"校时间隔需为 {TimeSyncMinIntervalSeconds}–{TimeSyncMaxIntervalSeconds} 范围内的整数秒。");
            if (!await ConfirmAsync("页面内定时校时", $"时间源：{source.Source}\n立即校时并每 {seconds} 秒修改系统时间；本次任务固定此来源与间隔，离页自动停止。继续？") || !IsLoaded) return;
            using var cancellation = new CancellationTokenSource();
            _automaticTime = cancellation; AutomaticTime = true;
            try
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
                do
                {
                    var result = await _tools.SyncTimeAsync(source.Ntp, source.Source, cancellation.Token);
                    SetTimeSample(result);
                    TimeStatus = $"定时校时：{result.NetworkTime.LocalDateTime:O} · {source.Source} · 间隔 {seconds} 秒";
                } while (await timer.WaitForNextTickAsync(cancellation.Token));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { TimeStatus = "定时校时已停止。"; }
            finally { _automaticTime = null; AutomaticTime = false; }
        }
        catch (OperationCanceledException) { TimeStatus = "校时停止：时间源请求超时。"; }
        catch (Exception ex) { _logger.LogError(ex, "Automatic time sync"); TimeStatus = "校时停止：" + ex.Message; }
    }
    [RelayCommand] private Task BuildReportAsync() => RunAsync(async token => Report = await _tools.BuildReportAsync(CurrentGameBiz, false, token), "本地诊断已生成，分享前检查路径及日志私有内容。");
    [RelayCommand] private async Task BuildNetworkReportAsync()
    {
        if (!await ConfirmAsync("网络诊断", "将访问根参数中的出口元数据、IPv6 与地址信息服务及 trace 地址。服务会获得当前出口 IP；报告包含 IP、地区、ASN 和代理／DoH 配置。带宽测量通过独立按钮执行。继续？")) return;
        await RunAsync(async token => Report = await _tools.BuildReportAsync(CurrentGameBiz, true, token), "网络诊断完成，分享前检查隐私内容。");
    }
    [RelayCommand] private async Task MeasureBandwidthAsync()
    {
        var settings = ShadeSettings.Current;
        if (!await ConfirmAsync("单次带宽测量", $"将从 {settings.BandwidthUrlTemplate} 请求 {settings.BandwidthBytes:N0} 字节并丢弃响应，统计含连接耗时的单次速率。沿用已保存的模块网络配置；服务会获得当前出口 IP。继续？")) return;
        await RunAsync(async token => BandwidthStatus = (await _network.MeasureBandwidthAsync(token)).Description,
            "单次带宽测量完成；小样本与连接开销可能影响结果。");
    }
    [RelayCommand] private Task OpenLogFolderAsync() => RunAsync(async _ =>
    {
        string directory = Path.GetDirectoryName(AppConfig.LogFile)!;
        if (!Directory.Exists(directory)) throw new DirectoryNotFoundException("日志目录尚未创建：" + directory);
        var options = new Windows.System.FolderLauncherOptions();
        if (File.Exists(AppConfig.LogFile)) options.ItemsToSelect.Add(await Windows.Storage.StorageFile.GetFileFromPathAsync(AppConfig.LogFile));
        if (!await Windows.System.Launcher.LaunchFolderPathAsync(directory, options)) throw new IOException("系统未能打开日志目录。");
    }, "已打开日志目录，当前日志保持原样。");
    [RelayCommand] private void CopyReport() => CopyText(ShadeToolService.Sanitize(Report));
    [RelayCommand] private async Task ExportReportAsync()
    {
        if (!await ConfirmAsync("导出诊断与日志", "ZIP将包含经脱敏处理的报告与完整日志；已处理已知用户路径、登录凭据和URL认证。IP、自定义路径及其他私有内容仍需分享前检查。继续？")) return;
        string? path = await FileDialogHelper.OpenSaveFileDialogAsync(XamlRoot, "Starward-Shade-Diagnostic.zip", ("ZIP", ".zip")); if (path is not null) await RunAsync(_ => _tools.ExportReportAsync(path, Report), "诊断ZIP已导出。");
    }
    [RelayCommand] private void ApplySource() { if (SelectedSource is not null) DownloadSource = SelectedSource.Url; }
    [RelayCommand] private void ApplyDoh()
    {
        if (SelectedDoh is null) return;
        DohUrl = SelectedDoh.Url; DohBootstrapDns = SelectedDoh.BootstrapDns;
    }
    [RelayCommand] private async Task SelectCurlAsync() { string? path = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("curl", ".exe")); if (path is not null) CurlPath = path; }
    [RelayCommand] private Task SaveNetworkAsync() => RunAsync(_ => { _network.SaveOptions(new() { DownloadSource = DownloadSource, ProxyUrl = EmptyToNull(ProxyUrl), DohUrl = EmptyToNull(DohUrl), DohBootstrapDns = EmptyToNull(DohBootstrapDns), EnableEch = EnableEch, CurlPath = CurlPath, CheckUpdatesOnOpen = CheckUpdatesOnOpen, IncludePreviewUpdates = ShowPreview, CheckHoYoShadeUpdates = CheckHoYoShadeUpdates, CheckOpenHoYoShadeUpdates = CheckOpenHoYoShadeUpdates }); return Task.CompletedTask; }, "网络选项已保存，仅作用于着色器模块；系统代理和DNS保持原样。");
    [RelayCommand] private Task ProbeNetworkAsync() => RunAsync(async token => NetworkStatus = await _network.ProbeAsync(token), "网络请求完成。");
    [RelayCommand] private Task ProbeSourcesAsync() => RunAsync(async token => NetworkStatus = await _network.ProbeSourcesAsync(token), "下载源延迟检查完成。");
    [RelayCommand] private async Task ExportContentBackupAsync()
    {
        string? path = await FileDialogHelper.OpenSaveFileDialogAsync(XamlRoot, "Starward-Shade-Content", ("ZIP", ".zip"), ("7z", ".7z"));
        if (path is null) return;
        await RunAsync(token => _service.ExportContentBackupAsync(CurrentGameBiz, Package, path,
            new(BackupPresets, BackupConfiguration, BackupShaders, BackupScreenshots), Progress, token), "内容备份已导出，分享前检查内容。");
    }
    [RelayCommand] private async Task InspectContentBackupAsync()
    {
        string? path = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("ZIP", ".zip"), ("7z", ".7z"));
        if (path is null) return;
        ContentBackupPreview = null;
        await RunAsync(async token => ContentBackupPreview = await _service.InspectContentBackupAsync(path, token), "内容清单已读取，文件保持原样。");
    }
    [RelayCommand] private async Task RestoreContentBackupAsync()
    {
        if (ContentBackupPreview is not { } preview) { StatusSeverity = InfoBarSeverity.Warning; StatusText = "请先选择并预览内容归档。"; OnPropertyChanged(nameof(HasStatus)); return; }
        var target = SelectedPackage;
        if (target is null) { StatusSeverity = InfoBarSeverity.Warning; StatusText = "请先选择用于恢复的已安装组件。"; OnPropertyChanged(nameof(HasStatus)); return; }
        var conflict = SelectedBackupConflict ?? throw new InvalidOperationException("请选择预设冲突策略。");
        if (!await ConfirmAsync("合并内容到新组件版本", $"来源：{preview.Description}\n目标：{target.DisplayName}\n{conflict.Name}。资源和截图同路径覆盖，配置写入新组件模板。原组件和游戏文件保留；完成后选择预设并保存当前游戏配置。继续？")) return;
        await RunAsync(async token =>
        {
            var restored = await _service.RestoreContentBackupAsync(target, preview, conflict.Conflict, Progress, token);
            ReloadPackages(restored.Id);
        }, "内容已合并到新组件，原版本保留；选择预设并保存后生效。");
    }
    [RelayCommand] private async Task ExportBackupAsync() { string? path = await FileDialogHelper.OpenSaveFileDialogAsync(XamlRoot, "Starward-Shade-Backup.zip", ("ZIP", ".zip")); if (path is not null) await RunAsync(_ => _service.ExportBackupAsync(path), "管理备份已导出。"); }
    [RelayCommand] private async Task RestoreBackupAsync()
    {
        string? path = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("ZIP", ".zip")); if (path is null || !await ConfirmAsync("恢复管理目录", "当前目录将改名保留；备份成为新目录，所有联动关闭。继续？")) return;
        await RunAsync(async _ => { await _service.RestoreBackupAsync(path); Reload(); }, "备份已恢复，原目录副本保留。");
    }
    [RelayCommand] private async Task RestoreGameConfigAsync()
    {
        if (SelectedBackup is not ShadeGameBackup backup || !await ConfirmAsync("恢复游戏 ReShade.ini", $"目标：{backup.Target}\n当前文件先备份；原本不存在的备份会移除当前文件。继续？")) return;
        await RunAsync(async _ => { await _service.RestoreGameConfigAsync(CurrentGameBiz, backup); GameBackups = _service.GetGameBackups(CurrentGameBiz); SelectedBackup = GameBackups.FirstOrDefault(); }, "游戏INI已恢复。");
    }
    [RelayCommand] private Task OpenFolderAsync() => RunAsync(_ => { Directory.CreateDirectory(StoragePath); Process.Start(new ProcessStartInfo(StoragePath) { UseShellExecute = true }); return Task.CompletedTask; }, "已打开管理目录。");
    [RelayCommand] private Task RefreshSpaceAsync() => RunAsync(ReadSpaceAsync, "目录占用已读取；错误项保留原因。");
    private async Task ReadSpaceAsync(CancellationToken token)
    {
        string? selected = SelectedSpaceEntry?.Path;
        var entries = (await _service.GetSpaceUsageAsync(token))
            .Concat(await Task.Run(() => _network.GetDownloadSpace(token), token)).ToArray();
        SpaceEntries = entries;
        SelectedSpaceEntry = entries.FirstOrDefault(item => item.Path == selected) ?? entries.FirstOrDefault();
        SpaceStatus = $"{entries.Length} 项 · 已读取 {entries.Sum(item => item.Bytes ?? 0) / 1048576d:F1} MB · {entries.Count(item => item.Bytes is null)} 项读取失败";
    }
    [RelayCommand] private Task OpenSpaceEntryAsync() => RunAsync(_ =>
    {
        var entry = SelectedSpaceEntry ?? throw new InvalidOperationException("请选择空间条目。");
        string path = Directory.Exists(entry.Path) ? entry.Path : Path.GetDirectoryName(entry.Path)!;
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        return Task.CompletedTask;
    }, "已打开所选条目目录。");
    [RelayCommand] private async Task CleanDownloadCacheAsync()
    {
        var entry = SelectedSpaceEntry;
        if (entry is null || !entry.CanClean) return;
        if (!await ConfirmAsync("永久清理所选下载缓存", $"{entry.Name}\n{entry.Path}\n将删除此项的缓存与续传记录；下次安装需要重新下载。组件、会话及游戏文件保留。继续？")) return;
        await RunAsync(async token =>
        {
            await _network.CleanDownloadCacheAsync(entry, token);
            await ReadSpaceAsync(token);
        }, "所选下载缓存已清理。");
    }
    private async Task ConfirmInstallationAsync(string description, CancellationToken token)
    {
        if (!await ConfirmAsync("确认框架安装计划", description)) _operation!.Cancel();
        token.ThrowIfCancellationRequested();
    }
    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private async Task<bool> ConfirmAsync(string title, string content) => await new ContentDialog { XamlRoot = XamlRoot, Title = title, Content = content, PrimaryButtonText = "继续", CloseButtonText = "取消", DefaultButton = ContentDialogButton.Close }.ShowAsync() == ContentDialogResult.Primary;
}
