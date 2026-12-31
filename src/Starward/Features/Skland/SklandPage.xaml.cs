using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Starward.Core;
using Starward.Core.Skland;
using Starward.Features.GameLauncher;
using Starward.Features.ViewHost;
using Starward.Features;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Skland;

public sealed partial class SklandPage : PageBase
{
    private readonly ILogger<SklandPage> _logger = AppConfig.GetLogger<SklandPage>();

    private readonly SklandService _sklandService = AppConfig.GetService<SklandService>();

    private CancellationTokenSource? _loginCts;

    private CancellationTokenSource? _refreshCts;

    private bool _isUnloaded;

    private SklandLoginResult? _currentResult;

    private const string EndfieldModuleOverview = "Overview";

    private const string EndfieldModuleCharacters = "Characters";

    private const string EndfieldModuleRealtime = "Realtime";

    private const string EndfieldModuleBuilding = "Building";

    private const string EndfieldModuleGloryRoad = "GloryRoad";

    private const string EndfieldModuleExploration = "Exploration";

    private const string EndfieldModuleMonument = "Monument";

    private const string EndfieldModuleShip = "Ship";


    public SklandPage()
    {
        this.InitializeComponent();
        DataContext = this;
        ApplyVisualFoundation();
        ProfessionOptions = ["全部职业", "先锋", "近卫", "狙击", "重装", "医疗", "辅助", "术师", "特种"];
        RarityOptions = ["全部星级", "6 星", "5 星", "4 星", "3 星", "2 星", "1 星"];
        SortOptions = ["练度排序", "星级排序", "名称排序"];
        SelectedProfession = ProfessionOptions[0];
        SelectedRarity = RarityOptions[0];
        SelectedSort = SortOptions[0];
        OverviewItems = [];
        CollectionStats = [];
        RealtimeStats = [];
        EndfieldRealtimeStatusStats = [];
        BuildingStats = [];
        GameDataSections = [];
        DisplayedGameDataSections = [];
        EndfieldGloryRoadRecords = [];
        EndfieldBuildingRecords = [];
        EndfieldExplorationRecords = [];
        EndfieldMonumentRecords = [];
        DisplayedEndfieldMonumentRecords = [];
        EndfieldMonumentCategories = [];
        EndfieldShipRecords = [];
        FilteredCharacters = [];
    }


    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _isUnloaded = false;
        bool isSupported = IsSklandSupported(CurrentGameBiz);
        ApplyVisualFoundation();
        IsUnsupportedVisible = isSupported ? Visibility.Collapsed : Visibility.Visible;
        IsContentVisible = isSupported ? Visibility.Visible : Visibility.Collapsed;
        if (!isSupported)
        {
            WeakReferenceMessenger.Default.Send(new MainViewNavigateMessage(typeof(GameLauncherPage)));
        }
    }


    protected override void OnUnloaded()
    {
        _isUnloaded = true;
        CancelAndClearCts(ref _loginCts);
        CancelAndClearCts(ref _refreshCts);
        _currentResult = null;
        FilteredCharacters.Clear();
        OverviewItems.Clear();
        CollectionStats.Clear();
        RealtimeStats.Clear();
        EndfieldRealtimeStatusStats.Clear();
        BuildingStats.Clear();
        GameDataSections.Clear();
        DisplayedGameDataSections.Clear();
        EndfieldGloryRoadRecords.Clear();
        EndfieldBuildingRecords.Clear();
        EndfieldExplorationRecords.Clear();
        EndfieldMonumentRecords.Clear();
        DisplayedEndfieldMonumentRecords.Clear();
        EndfieldMonumentCategories.Clear();
        EndfieldShipRecords.Clear();
    }


    public Visibility IsUnsupportedVisible { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility IsContentVisible { get; set => SetProperty(ref field, value); } = Visibility.Visible;

    public Visibility IsDataSectionVisible { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public bool IsDataLoaded { get; set => SetProperty(ref field, value); }

    public bool IsEndfieldMode { get; set => SetProperty(ref field, value); }

    public Visibility OverviewVisibility { get; set => SetProperty(ref field, value); } = Visibility.Visible;

    public Visibility CollectionSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility DefaultRealtimeSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility EndfieldRealtimeSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility DefaultBuildingSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility EndfieldBuildingSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility DefaultGameDataSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility EndfieldGloryRoadSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility EndfieldExplorationSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility EndfieldMonumentSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility EndfieldShipSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility CharacterSectionVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public Visibility CharacterGridVisibility { get; set => SetProperty(ref field, value); } = Visibility.Visible;

    public Visibility CharacterEmptyVisibility { get; set => SetProperty(ref field, value); } = Visibility.Collapsed;

    public string FilteredCharacterCountText { get; set => SetProperty(ref field, value); } = "0";

    public string SelectedEndfieldModule { get; set => SetProperty(ref field, value); } = EndfieldModuleOverview;

    public string OverviewName { get; set => SetProperty(ref field, value); } = "未登录";

    public string OverviewLevel { get; set => SetProperty(ref field, value); } = "";

    public string RegisterDateText { get; set => SetProperty(ref field, value); } = "-";

    public string RegisterDateLabel { get; set => SetProperty(ref field, value); } = "入职日";

    public string OverviewSubtitle { get; set => SetProperty(ref field, value); } = "使用森空岛 App 扫码登录，凭据仅在本次页面会话中使用。";

    public string CollectionSectionTitle { get; set => SetProperty(ref field, value); } = "我的收藏进度";

    public string RealtimeSectionTitle { get; set => SetProperty(ref field, value); } = "实时数据";

    public string BuildingSectionTitle { get; set => SetProperty(ref field, value); } = "基建数据";

    public string GameDataSectionTitle { get; set => SetProperty(ref field, value); } = "游戏数据";

    public string CharacterSectionTitle { get; set => SetProperty(ref field, value); } = "我的干员";

    public string SearchPlaceholder { get; set => SetProperty(ref field, value); } = "搜索干员";

    public string RealtimeUpdatedText { get; set => SetProperty(ref field, value); } = "等待同步";

    public string EndfieldStaminaTitle { get; set => SetProperty(ref field, value); } = "体力";

    public string EndfieldStaminaValue { get; set => SetProperty(ref field, value); } = "-";

    public string EndfieldStaminaSubtitle { get; set => SetProperty(ref field, value); } = "等待实时数据";

    public string EndfieldStaminaStateText { get; set => SetProperty(ref field, value); } = "未知";

    public double EndfieldStaminaProgressValue { get; set => SetProperty(ref field, value); }

    public double EndfieldStaminaProgressMaximum { get; set => SetProperty(ref field, value); } = 1;

    public string EndfieldGloryRoadTotalText { get; set => SetProperty(ref field, value); } = "-";

    public ObservableCollection<string> OverviewItems { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandStatItem> CollectionStats { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandStatItem> RealtimeStats { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandStatItem> EndfieldRealtimeStatusStats { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandStatItem> BuildingStats { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandGameDataSection> GameDataSections { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandGameDataSection> DisplayedGameDataSections { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandGameDataRecord> EndfieldGloryRoadRecords { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandGameDataRecord> EndfieldBuildingRecords { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandGameDataRecord> EndfieldExplorationRecords { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandGameDataRecord> EndfieldMonumentRecords { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandGameDataRecord> DisplayedEndfieldMonumentRecords { get; set => SetProperty(ref field, value); }

    public ObservableCollection<string> EndfieldMonumentCategories { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandGameDataRecord> EndfieldShipRecords { get; set => SetProperty(ref field, value); }

    public ObservableCollection<SklandCharacterView> FilteredCharacters { get; set => SetProperty(ref field, value); }

    public ObservableCollection<string> ProfessionOptions { get; }

    public ObservableCollection<string> RarityOptions { get; }

    public ObservableCollection<string> SortOptions { get; }

    [ObservableProperty]
    public partial string SelectedProfession { get; set; }
    partial void OnSelectedProfessionChanged(string value) => ApplyFilters();

    [ObservableProperty]
    public partial string SelectedRarity { get; set; }
    partial void OnSelectedRarityChanged(string value) => ApplyFilters();

    [ObservableProperty]
    public partial string SelectedSort { get; set; }
    partial void OnSelectedSortChanged(string value) => ApplyFilters();

    [ObservableProperty]
    public partial string? SearchText { get; set; }
    partial void OnSearchTextChanged(string? value) => ApplyFilters();

    public string SelectedEndfieldMonumentCategory
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                RefreshDisplayedEndfieldMonumentRecords();
            }
        }
    } = "全部";


    private static void CancelAndClearCts(ref CancellationTokenSource? field)
    {
        CancellationTokenSource? cts = Interlocked.Exchange(ref field, null);
        if (cts is null)
        {
            return;
        }
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException) { }
    }


    [RelayCommand]
    private async Task LoginAsync()
    {
        if (_isUnloaded || !IsSklandSupported(CurrentGameBiz))
        {
            return;
        }
        CancelAndClearCts(ref _loginCts);
        CancelAndClearCts(ref _refreshCts);
        using var cts = new CancellationTokenSource();
        _loginCts = cts;
        try
        {
            OverviewName = "等待登录";
            OverviewLevel = "";
            OverviewSubtitle = "正在生成森空岛扫码登录二维码...";
            string scanUrl = await _sklandService.CreateLoginScanUrlAsync(cts.Token);
            if (_isUnloaded || cts.IsCancellationRequested || XamlRoot is null)
            {
                return;
            }
            ContentDialog dialog = CreateLoginDialog(scanUrl, cts);
            var progress = new Progress<string>(message =>
            {
                if (!_isUnloaded && ReferenceEquals(_loginCts, cts) && !cts.IsCancellationRequested)
                {
                    OverviewSubtitle = message;
                }
            });
            Task<SklandLoginResult> loginTask = _sklandService.CompleteLoginAsync(CurrentGameBiz, scanUrl, progress, cts.Token);
            Task<ContentDialogResult> dialogTask = dialog.ShowAsync().AsTask();
            Task completed = await Task.WhenAny(loginTask, dialogTask);
            if (completed == loginTask)
            {
                try
                {
                    SklandLoginResult result = await loginTask;
                    if (!_isUnloaded && ReferenceEquals(_loginCts, cts) && !cts.IsCancellationRequested)
                    {
                        ApplyResult(result);
                    }
                }
                finally
                {
                    dialog.Hide();
                }
            }
            else
            {
                try { cts.Cancel(); } catch (ObjectDisposedException) { }
                if (!_isUnloaded && ReferenceEquals(_loginCts, cts))
                {
                    RestoreCurrentOrLoginState();
                }
            }
        }
        catch (OperationCanceledException)
        {
            if (!_isUnloaded && ReferenceEquals(_loginCts, cts))
            {
                RestoreCurrentOrLoginState();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Skland login failed.");
            if (!_isUnloaded && ReferenceEquals(_loginCts, cts))
            {
                RestoreCurrentOrLoginState(GetUserMessage(ex));
            }
        }
        finally
        {
            Interlocked.CompareExchange(ref _loginCts, null, cts);
        }
    }


    private static bool IsSklandSupported(GameBiz gameBiz)
    {
        return gameBiz.Value is GameBiz.arknights_cn or GameBiz.arknights_bilibili or GameBiz.endfield_cn or GameBiz.endfield_bilibili;
    }


    private static bool IsEndfieldSkland(GameBiz gameBiz)
    {
        return gameBiz.Value is GameBiz.endfield_cn or GameBiz.endfield_bilibili;
    }


    private void ApplyVisualFoundation()
    {
        bool isEndfield = IsEndfieldSkland(CurrentGameBiz);
        IsEndfieldMode = isEndfield;
        if (!isEndfield)
        {
            SelectedEndfieldModule = EndfieldModuleOverview;
        }
        UpdateSelectedModule();
        ApplySectionVisibility();
    }


    private void NavigationView_Skland_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer?.Tag is string module)
        {
            SelectEndfieldModule(module);
        }
    }


    private void UpdateSelectedModule()
    {
        NavigationView_Skland.SelectedItem = NavigationView_Skland.MenuItems
            .OfType<NavigationViewItem>()
            .First(x => x.Tag is string module && module == SelectedEndfieldModule);
    }


    private string LoginActionText(bool isDataLoaded) => isDataLoaded ? "重新登录" : "扫码登录";


    private static string SectionTitle(string title) => title.Trim('▪', '[', ']', ' ');


    private void SelectEndfieldModule(string? module)
    {
        if (!IsEndfieldSkland(CurrentGameBiz) || string.IsNullOrWhiteSpace(module))
        {
            return;
        }
        SelectedEndfieldModule = module;
        UpdateSelectedModule();
        RefreshEndfieldModuleRecords();
        ApplySectionVisibility();
    }


    private void ApplySectionVisibility()
    {
        bool isEndfield = IsEndfieldSkland(CurrentGameBiz);
        bool hasData = IsDataSectionVisible == Visibility.Visible;

        OverviewVisibility = ToVisibility(!isEndfield || SelectedEndfieldModule == EndfieldModuleOverview);
        CollectionSectionVisibility = ToVisibility(hasData && (!isEndfield || SelectedEndfieldModule == EndfieldModuleOverview));
        DefaultRealtimeSectionVisibility = isEndfield ? Visibility.Collapsed : IsDataSectionVisible;
        EndfieldRealtimeSectionVisibility = isEndfield ? ToVisibility(hasData && SelectedEndfieldModule == EndfieldModuleRealtime) : Visibility.Collapsed;
        DefaultBuildingSectionVisibility = isEndfield ? Visibility.Collapsed : IsDataSectionVisible;
        EndfieldBuildingSectionVisibility = isEndfield ? ToVisibility(hasData && SelectedEndfieldModule == EndfieldModuleBuilding) : Visibility.Collapsed;
        DefaultGameDataSectionVisibility = isEndfield ? Visibility.Collapsed : IsDataSectionVisible;
        EndfieldGloryRoadSectionVisibility = isEndfield ? ToVisibility(hasData && SelectedEndfieldModule == EndfieldModuleGloryRoad) : Visibility.Collapsed;
        EndfieldExplorationSectionVisibility = isEndfield ? ToVisibility(hasData && SelectedEndfieldModule == EndfieldModuleExploration) : Visibility.Collapsed;
        EndfieldMonumentSectionVisibility = isEndfield ? ToVisibility(hasData && SelectedEndfieldModule == EndfieldModuleMonument) : Visibility.Collapsed;
        EndfieldShipSectionVisibility = isEndfield ? ToVisibility(hasData && SelectedEndfieldModule == EndfieldModuleShip) : Visibility.Collapsed;
        CharacterSectionVisibility = ToVisibility(hasData && (!isEndfield || SelectedEndfieldModule == EndfieldModuleCharacters));
    }


    private void RefreshDisplayedGameDataSections()
    {
        if (!IsEndfieldSkland(CurrentGameBiz))
        {
            ReplaceItems(DisplayedGameDataSections, GameDataSections);
            return;
        }

        string? title = SelectedEndfieldModule switch
        {
            EndfieldModuleGloryRoad => "光荣之路",
            EndfieldModuleExploration => "地区探索",
            EndfieldModuleMonument => "影拓丰碑",
            EndfieldModuleShip => "帝江号",
            _ => null,
        };
        IEnumerable<SklandGameDataSection> sections = string.IsNullOrWhiteSpace(title)
            ? []
            : GameDataSections.Where(x => string.Equals(x.Title, title, StringComparison.CurrentCulture));
        ReplaceItems(DisplayedGameDataSections, sections);
    }


    private void RefreshEndfieldModuleRecords()
    {
        RefreshDisplayedGameDataSections();
        ReplaceItems(EndfieldGloryRoadRecords, GetEndfieldGameDataRecords("光荣之路"));
        ReplaceItems(EndfieldBuildingRecords, _currentResult?.EndfieldBuildingRecords ?? []);
        ReplaceItems(EndfieldExplorationRecords, GetEndfieldGameDataRecords("地区探索"));
        ReplaceItems(EndfieldMonumentRecords, GetEndfieldGameDataRecords("影拓丰碑"));
        ReplaceItems(EndfieldShipRecords, GetEndfieldGameDataRecords("帝江号"));
        RefreshEndfieldMonumentCategories();
        EndfieldGloryRoadTotalText = CollectionStats.FirstOrDefault(x => string.Equals(x.Title, "光荣之路", StringComparison.CurrentCulture))?.Value
            ?? EndfieldGloryRoadRecords.Count.ToString();
    }


    private void RefreshEndfieldMonumentCategories()
    {
        var categories = EndfieldMonumentRecords
            .Select(x => string.IsNullOrWhiteSpace(x.Subtitle) ? "影拓丰碑" : x.Subtitle)
            .Distinct(StringComparer.CurrentCulture)
            .OrderBy(x => x, StringComparer.CurrentCulture)
            .ToList();
        if (categories.Count == 0)
        {
            categories.Add("影拓丰碑");
        }
        ReplaceItems(EndfieldMonumentCategories, ["全部", .. categories]);
        if (!EndfieldMonumentCategories.Contains(SelectedEndfieldMonumentCategory))
        {
            SelectedEndfieldMonumentCategory = EndfieldMonumentCategories[0];
        }
        RefreshDisplayedEndfieldMonumentRecords();
    }


    private void RefreshDisplayedEndfieldMonumentRecords()
    {
        IEnumerable<SklandGameDataRecord> records = EndfieldMonumentRecords;
        if (!string.Equals(SelectedEndfieldMonumentCategory, "全部", StringComparison.CurrentCulture))
        {
            records = records.Where(x => string.Equals(x.Subtitle, SelectedEndfieldMonumentCategory, StringComparison.CurrentCulture));
        }
        ReplaceItems(DisplayedEndfieldMonumentRecords, records);
    }


    private IEnumerable<SklandGameDataRecord> GetEndfieldGameDataRecords(string title)
    {
        return GameDataSections.FirstOrDefault(x => string.Equals(x.Title, title, StringComparison.CurrentCulture))?.Records ?? [];
    }


    private void RefreshEndfieldRealtimeStats()
    {
        EndfieldRealtimeStatusStats.Clear();
        if (!IsEndfieldSkland(CurrentGameBiz) || RealtimeStats.Count == 0)
        {
            EndfieldStaminaTitle = "体力";
            EndfieldStaminaValue = "-";
            EndfieldStaminaSubtitle = "等待实时数据";
            EndfieldStaminaStateText = "未知";
            EndfieldStaminaProgressValue = 0;
            EndfieldStaminaProgressMaximum = 1;
            return;
        }

        SklandStatItem stamina = RealtimeStats.FirstOrDefault(x => string.Equals(x.Title, "体力", StringComparison.CurrentCulture)) ?? RealtimeStats[0];
        EndfieldStaminaTitle = stamina.Title;
        EndfieldStaminaValue = string.IsNullOrWhiteSpace(stamina.Value) ? "-" : stamina.Value;
        EndfieldStaminaSubtitle = string.IsNullOrWhiteSpace(stamina.Subtitle) ? "恢复状态未知" : stamina.Subtitle!;
        EndfieldStaminaStateText = CreateStaminaStateText(stamina.Value);
        EndfieldStaminaProgressMaximum = stamina.ProgressMaximum;
        EndfieldStaminaProgressValue = stamina.ProgressValue;
        ReplaceItems(EndfieldRealtimeStatusStats, RealtimeStats.Where(x => !ReferenceEquals(x, stamina)));
    }


    private static string CreateStaminaStateText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value == "-")
        {
            return "未知";
        }
        string[] parts = value.Split('/', 2, StringSplitOptions.TrimEntries);
        if (parts.Length == 2 && int.TryParse(parts[0], out int current) && int.TryParse(parts[1], out int max))
        {
            return current >= max ? "已满" : "恢复中";
        }
        return "同步中";
    }


    private static Visibility ToVisibility(bool visible)
    {
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }


    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (_isUnloaded || _loginCts is not null || _currentResult is null)
        {
            return;
        }
        SklandLoginResult current = _currentResult;
        CancelAndClearCts(ref _refreshCts);
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        _refreshCts = cts;
        try
        {
            OverviewSubtitle = current.IsEndfield ? "正在刷新终末地角色资料..." : "正在刷新森空岛角色练度...";
            SklandLoginResult result = await _sklandService.RefreshPlayerInfoAsync(current, cts.Token);
            if (!_isUnloaded && !cts.IsCancellationRequested && ReferenceEquals(_refreshCts, cts) && ReferenceEquals(current, _currentResult))
            {
                ApplyResult(result);
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            if (!_isUnloaded && ReferenceEquals(_refreshCts, cts) && ReferenceEquals(current, _currentResult))
            {
                ApplyResult(current);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Refresh Skland player info failed for uid {Uid}.", RedactUid(current.Uid));
            if (!_isUnloaded && ReferenceEquals(_refreshCts, cts) && ReferenceEquals(current, _currentResult))
            {
                OverviewSubtitle = "刷新失败，请重新登录森空岛。";
            }
        }
        finally
        {
            Interlocked.CompareExchange(ref _refreshCts, null, cts);
            cts.Dispose();
        }
    }


    private ContentDialog CreateLoginDialog(string scanUrl, CancellationTokenSource cts)
    {
        var qrImage = new Image
        {
            Width = 220,
            Height = 220,
            Source = SklandQrCode.CreateBitmap(scanUrl),
        };
        var textBlock = new TextBlock
        {
            Text = "请使用森空岛 App 扫码登录。二维码仅用于本次登录，请勿分享给他人。",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 320,
        };
        var panel = new StackPanel
        {
            Spacing = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                textBlock,
                qrImage,
            },
        };
        var dialog = new ContentDialog
        {
            Title = "扫码登录森空岛",
            Content = panel,
            CloseButtonText = "取消",
            XamlRoot = XamlRoot,
        };
        dialog.Closed += (_, _) =>
        {
            try { cts.Cancel(); }
            catch (ObjectDisposedException) { }
        };
        return dialog;
    }


    private void ApplyResult(SklandLoginResult result)
    {
        _currentResult = result;
        IsDataLoaded = true;
        IsDataSectionVisible = Visibility.Visible;
        OverviewName = result.Overview.Name;
        OverviewLevel = result.Overview.Level > 0 ? $"Lv.{result.Overview.Level}" : "";
        RegisterDateLabel = result.RegisterDateLabel;
        RegisterDateText = result.RegisterDateText;
        OverviewSubtitle = $"{(result.IsEndfield ? "角色" : "UID")} {RedactUid(result.Overview.Uid)} · 最后更新 {result.Overview.UpdatedAt:HH:mm}";
        CollectionSectionTitle = SectionTitle(result.CollectionSectionTitle);
        RealtimeSectionTitle = SectionTitle(result.RealtimeSectionTitle);
        BuildingSectionTitle = SectionTitle(result.BuildingSectionTitle);
        GameDataSectionTitle = SectionTitle(result.GameDataSectionTitle);
        CharacterSectionTitle = result.IsEndfield ? "协议者" : "我的干员";
        SearchPlaceholder = result.IsEndfield ? "搜索协议者" : result.SearchPlaceholder;
        RealtimeUpdatedText = $"更新时间 {result.Overview.UpdatedAt:HH:mm}";
        ReplaceItems(OverviewItems, result.OverviewItems);
        UpdateFilterOptions(result);
        ReplaceItems(CollectionStats, result.CollectionStats);
        ReplaceItems(RealtimeStats, result.RealtimeStats);
        RefreshEndfieldRealtimeStats();
        ReplaceItems(BuildingStats, result.BuildingStats);
        ReplaceItems(GameDataSections, result.GameDataSections);
        RefreshEndfieldModuleRecords();
        ApplyFilters();
        ApplySectionVisibility();
    }


    private void RestoreCurrentOrLoginState(string? message = null)
    {
        if (_currentResult is null)
        {
            ResetToLoginState(message);
            return;
        }
        ApplyResult(_currentResult);
        if (!string.IsNullOrWhiteSpace(message))
        {
            OverviewSubtitle = message;
        }
    }


    private void ResetToLoginState(string? message = null)
    {
        IsDataLoaded = false;
        IsDataSectionVisible = Visibility.Collapsed;
        OverviewName = "未登录";
        OverviewLevel = "";
        RegisterDateText = "-";
        RegisterDateLabel = "入职日";
        bool isEndfield = IsEndfieldSkland(CurrentGameBiz);
        CollectionSectionTitle = isEndfield ? "账号收藏" : "我的收藏进度";
        RealtimeSectionTitle = "实时数据";
        BuildingSectionTitle = isEndfield ? "地区建设" : "基建数据";
        GameDataSectionTitle = isEndfield ? "终末地森空岛" : "游戏数据";
        CharacterSectionTitle = isEndfield ? "协议者" : "我的干员";
        SearchPlaceholder = isEndfield ? "搜索协议者" : "搜索干员";
        if (isEndfield)
        {
            SelectedEndfieldModule = EndfieldModuleOverview;
            UpdateSelectedModule();
        }
        OverviewSubtitle = message ?? "使用森空岛 App 扫码登录，凭据仅在本次页面会话中使用。";
        RealtimeUpdatedText = "等待同步";
        EndfieldStaminaTitle = "体力";
        EndfieldStaminaValue = "-";
        EndfieldStaminaSubtitle = "等待实时数据";
        EndfieldStaminaStateText = "未知";
        EndfieldStaminaProgressValue = 0;
        EndfieldStaminaProgressMaximum = 1;
        EndfieldGloryRoadTotalText = "-";
        OverviewItems.Clear();
        CollectionStats.Clear();
        RealtimeStats.Clear();
        EndfieldRealtimeStatusStats.Clear();
        BuildingStats.Clear();
        GameDataSections.Clear();
        DisplayedGameDataSections.Clear();
        EndfieldGloryRoadRecords.Clear();
        EndfieldBuildingRecords.Clear();
        EndfieldExplorationRecords.Clear();
        EndfieldMonumentRecords.Clear();
        DisplayedEndfieldMonumentRecords.Clear();
        EndfieldMonumentCategories.Clear();
        EndfieldShipRecords.Clear();
        FilteredCharacters.Clear();
        FilteredCharacterCountText = "0";
        CharacterGridVisibility = Visibility.Collapsed;
        CharacterEmptyVisibility = Visibility.Collapsed;
        UpdateFilterOptions(null);
        ApplySectionVisibility();
    }


    private static void ReplaceItems<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source)
        {
            target.Add(item);
        }
    }


    private void UpdateFilterOptions(SklandLoginResult? result)
    {
        string selectedProfession = SelectedProfession;
        string selectedRarity = SelectedRarity;
        string selectedSort = SelectedSort;
        if (result?.IsEndfield is true)
        {
            ReplaceItems(ProfessionOptions, ["全部职业", .. result.Characters.Select(x => x.ProfessionText).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x, StringComparer.CurrentCulture)]);
            ReplaceItems(RarityOptions, ["全部星级", .. result.Characters.Select(x => x.Rarity + 1).Where(x => x > 0).Distinct().OrderByDescending(x => x).Select(x => $"{x} 星")]);
            ReplaceItems(SortOptions, ["练度排序", "星级排序", "名称排序"]);
        }
        else
        {
            ReplaceItems(ProfessionOptions, ["全部职业", "先锋", "近卫", "狙击", "重装", "医疗", "辅助", "术师", "特种"]);
            ReplaceItems(RarityOptions, ["全部星级", "6 星", "5 星", "4 星", "3 星", "2 星", "1 星"]);
            ReplaceItems(SortOptions, ["练度排序", "星级排序", "名称排序"]);
        }
        SelectedProfession = ProfessionOptions.Contains(selectedProfession) ? selectedProfession : ProfessionOptions[0];
        SelectedRarity = RarityOptions.Contains(selectedRarity) ? selectedRarity : RarityOptions[0];
        SelectedSort = SortOptions.Contains(selectedSort) ? selectedSort : SortOptions[0];
    }


    private void ApplyFilters()
    {
        if (_currentResult is null)
        {
            FilteredCharacterCountText = "0";
            CharacterGridVisibility = Visibility.Collapsed;
            CharacterEmptyVisibility = Visibility.Collapsed;
            return;
        }
        IEnumerable<SklandCharacterView> query = _currentResult.Characters;
        if (!string.IsNullOrWhiteSpace(SelectedProfession) && SelectedProfession != "全部职业")
        {
            query = query.Where(x => x.ProfessionText == SelectedProfession);
        }
        if (!string.IsNullOrWhiteSpace(SelectedRarity) && SelectedRarity != "全部星级" && int.TryParse(SelectedRarity.Split(' ')[0], out int rarity))
        {
            query = query.Where(x => x.Rarity + 1 == rarity);
        }
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            query = query.Where(x => x.Name.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase)
                                  || x.ProfessionText.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase)
                                  || x.PropertyText.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase));
        }
        query = SelectedSort switch
        {
            "星级排序" => query.OrderByDescending(x => x.Rarity).ThenBy(x => x.Name, StringComparer.CurrentCulture),
            "名称排序" => query.OrderBy(x => x.Name, StringComparer.CurrentCulture),
            _ => query.OrderByDescending(x => x.EvolvePhase)
                      .ThenByDescending(x => x.Level)
                      .ThenByDescending(x => x.Rarity)
                      .ThenByDescending(x => x.SpecializeTotal)
                      .ThenByDescending(x => x.MainSkillLevel)
                      .ThenByDescending(x => x.PotentialRank)
                      .ThenByDescending(x => x.FavorPercent)
                      .ThenBy(x => x.Name, StringComparer.CurrentCulture),
        };
        FilteredCharacters.Clear();
        foreach (var item in query)
        {
            FilteredCharacters.Add(item);
        }
        FilteredCharacterCountText = FilteredCharacters.Count.ToString();
        CharacterGridVisibility = ToVisibility(FilteredCharacters.Count > 0);
        CharacterEmptyVisibility = ToVisibility(FilteredCharacters.Count == 0);
    }


    private async void GridView_Characters_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not SklandCharacterView character)
        {
            return;
        }
        var dialog = new ContentDialog
        {
            Title = character.Name,
            Content = new TextBlock
            {
                Text = character.DetailText,
                TextWrapping = TextWrapping.Wrap,
                MinWidth = 320,
            },
            CloseButtonText = "关闭",
            XamlRoot = XamlRoot,
        };
        await dialog.ShowAsync();
    }


    private static string GetUserMessage(Exception exception)
    {
        return exception.Message switch
        {
            "森空岛账号未绑定终末地角色。" => exception.Message,
            "终末地角色信息不完整，请在森空岛 App 中确认绑定后重试。" => exception.Message,
            _ => "森空岛登录失败，请稍后重试。",
        };
    }


    private static string RedactUid(string? uid)
    {
        if (string.IsNullOrWhiteSpace(uid))
        {
            return "-";
        }
        return uid.Length <= 4 ? "****" : $"{uid[..2]}***{uid[^2..]}";
    }
}
