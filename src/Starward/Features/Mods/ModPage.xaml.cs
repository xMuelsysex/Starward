using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Controls;
using Starward.Core;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Mods;

public sealed partial class ModPage : PageBase
{
    private readonly ILogger<ModPage> _logger = AppConfig.GetLogger<ModPage>();
    private readonly ModMarketService _market = AppConfig.GetService<ModMarketService>();
    public IReadOnlyList<ModHistoryItem> History { get; set => SetProperty(ref field, value); } = [];
    public ModHistoryItem? SelectedHistory { get; set => SetProperty(ref field, value); }
    public string PackageText { get; set => SetProperty(ref field, value); } = "";
    private ModManagementService? _service;
    private ModInstallation? _installation;
    private CancellationTokenSource? _operation;

    public bool IsBusy { get; set => SetProperty(ref field, value); }
    public bool IsIdle => !IsBusy && _installation is not null;
    public bool HasEnvironment { get; set => SetProperty(ref field, value); }
    public bool CanManage => IsIdle && HasEnvironment;
    public bool CanToggleSelection => CanManage && SelectedMod is { CanToggle: true };
    public bool HasStatus => StatusText.Length > 0;
    public string StatusText { get; set => SetProperty(ref field, value); } = "";
    public InfoBarSeverity StatusSeverity { get; set => SetProperty(ref field, value); } = InfoBarSeverity.Informational;
    public string InstallationText { get; set => SetProperty(ref field, value); } = "尚未选择游戏安装目录。";
    public string AdapterNote { get; set => SetProperty(ref field, value); } = "";
    public string EnvironmentText { get; set => SetProperty(ref field, value); } = "请绑定 Importer 目录或完整 XXMI 环境。";
    public string ProgressText { get; set => SetProperty(ref field, value); } = "";
    public string PresetName { get; set => SetProperty(ref field, value); } = "";
    public IReadOnlyList<ModEntry> Mods { get; set => SetProperty(ref field, value); } = [];
    public ModEntry? SelectedMod
    {
        get;
        set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(CanToggleSelection)); }
    }
    public IReadOnlyList<ModPreset> Presets { get; set => SetProperty(ref field, value); } = [];
    public ModPreset? SelectedPreset { get; set => SetProperty(ref field, value); }

    public ModPage() => InitializeComponent();

    public Task<bool> InitializeAsync(ModManagementService service, GameBiz biz, string installPath)
    {
        if (IsBusy) throw new InvalidOperationException("请等待当前 Mod 操作完成后切换安装目录。");
        return RunAsync(async token =>
        {
            _installation = null;
            History = [];
            SelectedHistory = null;
            PackageText = "";
            _service = service;
            HasEnvironment = false;
            Mods = [];
            Presets = [];
            SelectedMod = null;
            SelectedPreset = null;
            InstallationText = "正在读取：" + installPath;
            EnvironmentText = "尚未读取加载环境。";
            AdapterNote = "";
            _installation = await Task.Run(() => service.GetInstallation(biz, installPath), token);
            CurrentGameBiz = biz;
            InstallationText = biz.ToGameName() + " · " + biz.Value + "\n" + _installation.InstallPath;
            var adapter = service.Settings.GetAdapter(biz);
            AdapterNote = adapter.Note;
            PackageText = $"GitHub：{adapter.Package.Repository} + {service.Settings.Libraries.Repository}\n缓存：{_market.PackageCache}";
            await ReloadAsync(token);
        }, "已读取当前安装目录的 Mod 配置。");
    }

    private ModManagementService Service => _service ?? throw new InvalidOperationException("Mod 页面尚未初始化。");
    private ModInstallation Installation => _installation ?? throw new InvalidOperationException("请先指定游戏安装目录。");
    private IProgress<string> Progress => new Progress<string>(text => ProgressText = text);

    private async Task ReloadAsync(CancellationToken token)
    {
        var service = Service;
        var installation = Installation;
        var snapshot = await Task.Run(() => service.GetProfile(installation), token);
        History = snapshot.History;
        SelectedHistory = null;
        var (profile, mods, description) = await Task.Run(() =>
        {
            if (snapshot.Environment is not { } env)
                return (snapshot, Array.Empty<ModEntry>(), "尚未绑定。可直接选择 Importer 目录管理 Mod，或绑定已配置的 XXMI。");
            var entries = service.GetMods(installation, snapshot, out var version);
            string importer = service.Settings.GetAdapter(installation.GameBiz).Importer;
            string source = env.LauncherPath is null
                ? $"{importer} {version} · 仅管理，不支持独立启动"
                : $"XXMI：{env.LauncherPath}";
            return (snapshot, entries, $"{source}\nImporter：{env.ImporterPath}\n直接管理：{env.ModsPath}");
        }, token);
        token.ThrowIfCancellationRequested();
        HasEnvironment = profile.Environment is not null;
        EnvironmentText = description;
        Presets = profile.Presets;
        SelectedPreset = null;
        Mods = mods;
        SelectedMod = null;
        OnPropertyChanged(nameof(CanManage));
    }

    private async Task<bool> RunAsync(Func<CancellationToken, Task> action, string success)
    {
        if (IsBusy) throw new InvalidOperationException("当前 Mod 操作尚未结束。");
        IsBusy = true;
        NotifyAvailability();
        _operation = new();
        ProgressText = "";
        try
        {
            await action(_operation.Token);
            StatusSeverity = InfoBarSeverity.Success;
            StatusText = success;
            return true;
        }
        catch (OperationCanceledException)
        {
            ClearSnapshot();
            StatusSeverity = InfoBarSeverity.Warning;
            StatusText = "操作已取消；已创建的目录保留。" + RecoveryText();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Manage mods for {Installation}", _installation);
            ClearSnapshot();
            StatusSeverity = InfoBarSeverity.Error;
            StatusText = ex.Message + RecoveryText();
        }
        finally
        {
            _operation.Dispose();
            _operation = null;
            IsBusy = false;
            NotifyAvailability();
            OnPropertyChanged(nameof(HasStatus));
        }
        return false;
    }

    private void NotifyAvailability()
    {
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(CanManage));
        OnPropertyChanged(nameof(CanToggleSelection));
    }

    private void ClearSnapshot()
    {
        HasEnvironment = false;
        EnvironmentText = "请刷新或重新绑定以核对当前目录。";
        Mods = [];
        Presets = [];
        SelectedMod = null;
        SelectedPreset = null;
    }

    private string RecoveryText() => (_installation is null
        ? "\n请由游戏入口重新选择有效安装目录。"
        : "\n请刷新读取当前磁盘状态，或重新绑定加载环境。")
        + (ProgressText.Length > 0 ? "导入保留位置见进度信息。" : "");

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(ReloadAsync, "已从磁盘刷新目录状态；子目录及 INI 内部开关保持原样。");

    [RelayCommand]
    private Task CachePackagesAsync() => RunAsync(async token =>
    {
        var adapter = Service.Settings.GetAdapter(Installation.GameBiz);
        ProgressText = "正在缓存 " + adapter.Importer;
        string importer = await _market.CachePackageAsync(adapter.Package, token);
        ProgressText = importer + "\n正在缓存公共组件";
        string libraries = await _market.CachePackageAsync(Service.Settings.Libraries, token);
        ProgressText = importer + "\n" + libraries;
    }, "已缓存两个 ZIP，没有切换当前环境。请核实来源后离线安装。");

    [RelayCommand]
    private Task OpenCacheAsync() => RunAsync(_ =>
    {
        System.IO.Directory.CreateDirectory(_market.PackageCache);
        Process.Start(new ProcessStartInfo(_market.PackageCache) { UseShellExecute = true });
        return Task.CompletedTask;
    }, "已打开组件缓存目录。");

    [RelayCommand]
    private async Task InstallPackagesAsync()
    {
        var target = Installation;
        string name = Service.Settings.GetAdapter(target.GameBiz).Importer;
        var importer = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ($"1. {name} 适配包", ".zip"));
        if (importer is null || target != _installation) return;
        var libraries = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("2. XXMI 公共组件包", ".zip"));
        if (libraries is null || target != _installation) return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"为 {name} 创建独立管理副本？",
            Content = $"游戏：{target.InstallPath}\n适配包：{importer}\n公共组件：{libraries}\n\n仅使用可信 ZIP。未验证上游签名，不运行包内程序。新副本不会继承当前 Mods，可从历史切回。",
            PrimaryButtonText = "创建并切换",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || target != _installation) return;
        await RunAsync(async token =>
        {
            await Service.InstallPackagesAsync(target, importer, libraries, Progress, token);
            await ReloadAsync(token);
        }, "已切换到新管理副本。原环境和 Mod 保持原样。");
    }

    [RelayCommand]
    private Task RestoreEnvironmentAsync() => RunAsync(async token =>
    {
        var item = SelectedHistory ?? throw new InvalidOperationException("请选择需要恢复的绑定。");
        await Service.RestoreEnvironmentAsync(Installation, item.Environment, token);
        await ReloadAsync(token);
    }, "已切换到历史目录，请核对当前目录中的实际版本与 Mod。");

    [RelayCommand]
    private async Task BindImporterAsync()
    {
        var target = Installation;
        string? path = await FileDialogHelper.PickFolderAsync(XamlRoot);
        if (path is null || target != _installation) return;
        await RunAsync(async token =>
        {
            await Service.BindImporterAsync(target, path, token);
            await ReloadAsync(token);
        }, "已绑定本地 Importer。仅管理 Mods，不执行目录中的程序。");
    }

    [RelayCommand]
    private async Task BindEnvironmentAsync()
    {
        string? path = await FileDialogHelper.PickSingleFileAsync(XamlRoot, ("XXMI Launcher", ".exe"));
        if (path is null) return;
        await RunAsync(async token => { await Service.BindEnvironmentAsync(Installation, path, token); await ReloadAsync(token); }, "当前安装目录已绑定独立环境。");
    }

    [RelayCommand]
    private async Task ImportEnvironmentFolderAsync()
    {
        string? path = await FileDialogHelper.PickFolderAsync(XamlRoot);
        if (path is null) return;
        await ImportEnvironmentAsync(path);
    }

    [RelayCommand]
    private async Task ImportEnvironmentArchiveAsync()
    {
        string? path = await PickArchiveAsync();
        if (path is null) return;
        await ImportEnvironmentAsync(path);
    }

    private Task ImportEnvironmentAsync(string path) => RunAsync(async token =>
    {
        await Service.ImportEnvironmentAsync(Installation, path, Progress, token);
        await ReloadAsync(token);
    }, "完整离线环境已复制并绑定；原来源保持原样。XXMI 自身的更新行为仍由上游配置决定。");

    [RelayCommand]
    private async Task ImportModFolderAsync()
    {
        string? path = await FileDialogHelper.PickFolderAsync(XamlRoot);
        if (path is null) return;
        await ImportModAsync(path);
    }

    [RelayCommand]
    private async Task ImportModArchiveAsync()
    {
        string? path = await PickArchiveAsync();
        if (path is null) return;
        await ImportModAsync(path);
    }

    private Task<string?> PickArchiveAsync() => FileDialogHelper.PickSingleFileAsync(XamlRoot,
        Service.Settings.ArchiveExtensions.Select(extension => (extension.TrimStart('.').ToUpperInvariant(), extension)).ToArray());

    private Task ImportModAsync(string path) => RunAsync(async token =>
    {
        await Service.ImportModAsync(Installation, path, Progress, token);
        await ReloadAsync(token);
    }, "Mod 已导入当前绑定目录；原始来源保持原样。请通过对应游戏的加载器核对实际效果。");

    [RelayCommand]
    private Task EnableAsync() => SetEnabledAsync(true);
    [RelayCommand]
    private Task DisableAsync() => SetEnabledAsync(false);
    private Task SetEnabledAsync(bool enabled) => RunAsync(async token =>
    {
        var mod = SelectedMod ?? throw new InvalidOperationException("请选择一个 Mod 目录。");
        await Service.SetEnabledAsync(Installation, mod.Id, enabled, token);
        await ReloadAsync(token);
    }, "目录级启停已应用。");

    [RelayCommand]
    private Task SavePresetAsync() => RunAsync(async token =>
    {
        await Service.SavePresetAsync(Installation, PresetName, token);
        await ReloadAsync(token);
    }, "当前启用的可管理目录已保存为新组合；目录内部开关由 Mod 自身控制。");

    [RelayCommand]
    private async Task ApplyPresetAsync()
    {
        var preset = SelectedPreset;
        if (preset is null) return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "应用 Mod 组合预设",
            Content = $"将按“{preset.Name}”启停当前绑定目录中的可管理 Mod。请退出游戏；根目录 INI、链接目录与内部开关保持原样。",
            PrimaryButtonText = "应用",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        await RunAsync(async token => { await Service.ApplyPresetAsync(Installation, preset.Name, token); await ReloadAsync(token); }, "组合预设已应用；请核对当前磁盘列表。");
    }

    [RelayCommand]
    private Task OpenModsFolderAsync() => RunAsync(async token =>
    {
        var environment = await Task.Run(() => Service.GetBoundEnvironment(Installation), token);
        token.ThrowIfCancellationRequested();
        Process.Start(new ProcessStartInfo(environment.ModsPath) { UseShellExecute = true });
    }, "已打开当前绑定的 Mods 目录。");

    [RelayCommand]
    private Task OpenDownloadAsync() => RunAsync(_ =>
    {
        Process.Start(new ProcessStartInfo(Service.Settings.OfficialDownloadUrl) { UseShellExecute = true });
        return Task.CompletedTask;
    }, "已请求浏览器打开 XXMI 官方发布页；完成配置后绑定本地环境。");

    [RelayCommand]
    internal void Cancel() => _operation?.Cancel();

    protected override void OnUnloaded() => Cancel();
}
