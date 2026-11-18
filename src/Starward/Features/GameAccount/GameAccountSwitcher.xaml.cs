// 文件说明：GameAccountSwitcher XAML 控件的代码后置，负责交互事件和绑定状态。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Starward.Core;
using Starward.Features;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;


namespace Starward.Features.GameAccount;

[INotifyPropertyChanged]
public sealed partial class GameAccountSwitcher : UserControl
{

    private readonly ILogger<GameAccountService> _logger = AppConfig.GetLogger<GameAccountService>();


    private readonly GameAccountService _gameAccountService = AppConfig.GetService<GameAccountService>();


    public GameAccountSwitcher()
    {
        this.InitializeComponent();
        this.Loaded += GameAccountSwitcher_Loaded;
        this.Unloaded += GameAccountSwitcher_Unloaded;
    }



    private void GameAccountSwitcher_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateGameAccount();
    }


    private void GameAccountSwitcher_Unloaded(object sender, RoutedEventArgs e)
    {
        ClearGameAccountState();
    }



    public GameBiz CurrentGameBiz
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                ClearGameAccountState();
                if (IsLoaded) UpdateGameAccount();
            }
        }
    }


    private bool IsGameAccountSwitcherSupported => GameFeatureConfig.FromGameBiz(CurrentGameBiz).SupportGameAccountSwitcher;



    public List<GameAccount> GameAccountList { get; set => SetProperty(ref field, value); }


    public GameAccount? SelectGameAccount
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                CanChangeGameAccount = value is not null && value.SHA256 != _currentAccountHash;
            }
        }
    }


    public bool CanChangeGameAccount { get; set => SetProperty(ref field, value); }

    private string? _currentAccountHash;

    public string? CurrentAccountText { get; set => SetProperty(ref field, value); }

    private void RefreshCurrentAccount()
    {
        GameAccount? current = _gameAccountService.GetGameAccountFromRegistry(CurrentGameBiz);
        _currentAccountHash = current?.SHA256;
        if (current is null)
        {
            CurrentAccountText = Lang.GameAccountSwitcher_NoCurrentAccount;
        }
        else
        {
            GameAccount account = GameAccountList.FirstOrDefault(x => x.SHA256 == current.SHA256) ?? current;
            string uid = current.Uid > 0 ? current.Uid.ToString() : "—";
            string maskedUid = uid.Length > 4 ? $"{uid[..2]}***{uid[^2..]}" : "—";
            CurrentAccountText = string.Format(Lang.GameAccountSwitcher_NextLaunchAccount, account.Name, maskedUid);
        }
        CanChangeGameAccount = SelectGameAccount is not null && SelectGameAccount.SHA256 != _currentAccountHash;
    }


    private void ClearGameAccountState()
    {
        _currentAccountHash = null;
        CurrentAccountText = null;
        SelectGameAccount = null;
        GameAccountList = null!;
        CanChangeGameAccount = false;
        ClearGameAccountSuggestions();
    }


    private void ClearGameAccountSuggestions()
    {
        suggestionUids = null!;
        AutoSuggestBox_Uid.ItemsSource = null;
        AutoSuggestBox_Uid.IsSuggestionListOpen = false;
    }


    public void UpdateGameAccount()
    {
        try
        {
            if (!IsGameAccountSwitcherSupported)
            {
                ClearGameAccountState();
                return;
            }
            GameAccountList = _gameAccountService.GetGameAccounts(CurrentGameBiz);
            RefreshCurrentAccount();
            SelectGameAccount = GameAccountList.FirstOrDefault(x => x.SHA256 == _currentAccountHash);
            CanChangeGameAccount = false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cannot get game account ({biz})", CurrentGameBiz);
            MarkCurrentAccountUnknown();
            InAppToast.MainWindow?.Error(ex, Lang.LauncherPage_AccountInformation);
        }
    }


    [RelayCommand]
    private void ChangeGameAccount()
    {
        try
        {
            if (!IsGameAccountSwitcherSupported)
            {
                ClearGameAccountState();
                return;
            }
            if (SelectGameAccount is GameAccount selected)
            {
                _gameAccountService.ChangeGameAccount(selected);
                RefreshCurrentAccount();
                if (_currentAccountHash == selected.SHA256)
                {
                    InAppToast.MainWindow?.Success(Lang.GameAccountSwitcher_AccountChanged, CurrentAccountText);
                }
                else
                {
                    InAppToast.MainWindow?.Warning(Lang.GameAccountSwitcher_ChangeFailed, CurrentAccountText);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cannot change game {biz} account to {name}", CurrentGameBiz, SelectGameAccount?.Name);
            MarkCurrentAccountUnknown();
            InAppToast.MainWindow?.Error(ex, Lang.GameAccountSwitcher_ChangeFailed);
        }
    }


    private void MarkCurrentAccountUnknown()
    {
        _currentAccountHash = null;
        CurrentAccountText = Lang.GameAccountSwitcher_CurrentAccountUnknown;
        CanChangeGameAccount = SelectGameAccount is not null;
    }


    [RelayCommand]
    private async Task SaveGameAccountAsync()
    {
        try
        {
            if (!IsGameAccountSwitcherSupported)
            {
                ClearGameAccountState();
                return;
            }
            if (SelectGameAccount is not null)
            {
                var acc = SelectGameAccount;
                if (GameAccountList.FirstOrDefault(x => x.SHA256 != acc.SHA256 && x.Uid == acc.Uid) is GameAccount lacc)
                {
                    var dialog = new ContentDialog
                    {
                        Title = Lang.Common_Attention,
                        Content = string.Format(Lang.LauncherPage_AccountSaveNew, acc.Uid),
                        PrimaryButtonText = Lang.LauncherPage_Replace,
                        SecondaryButtonText = Lang.LauncherPage_SaveNew,
                        DefaultButton = ContentDialogButton.Primary,
                        XamlRoot = this.XamlRoot,
                    };
                    if (await dialog.ShowAsync() is ContentDialogResult.Primary)
                    {
                        GameAccountList.Remove(lacc);
                        _gameAccountService.DeleteGameAccount(lacc);
                    }
                }
                SelectGameAccount.Time = DateTime.Now;
                _gameAccountService.SaveGameAccount(SelectGameAccount);
                RefreshCurrentAccount();
                FontIcon_SaveGameAccount.Glyph = "\uE8FB";
                await Task.Delay(3000);
                FontIcon_SaveGameAccount.Glyph = "\uE74E";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Save game account");
            InAppToast.MainWindow?.Error(ex, Lang.Common_Save);
        }
    }


    [RelayCommand]
    private void DeleteGameAccount()
    {
        try
        {
            if (!IsGameAccountSwitcherSupported)
            {
                ClearGameAccountState();
                return;
            }
            if (SelectGameAccount is not null)
            {
                _gameAccountService.DeleteGameAccount(SelectGameAccount);
                UpdateGameAccount();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Delete game account");
            InAppToast.MainWindow?.Error(ex, Lang.Common_Delete);
        }
    }



    private TextBox TextBox_AccountUid;


    private List<string> suggestionUids;


    private void AutoSuggestBox_Uid_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (TextBox_AccountUid is null)
            {
                var ele1 = VisualTreeHelper.GetChild(AutoSuggestBox_Uid, 0);
                var ele = VisualTreeHelper.GetChild(ele1, 0);
                if (ele is TextBox textBox)
                {
                    TextBox_AccountUid = textBox;
                    TextBox_AccountUid.InputScope = new InputScope { Names = { new InputScopeName { NameValue = InputScopeNameValue.Number } } };
                    TextBox_AccountUid.BeforeTextChanging += TextBox_AccountUid_BeforeTextChanging;
                }
            }
        }
        catch { }
    }


    private void AutoSuggestBox_Uid_GotFocus(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!IsGameAccountSwitcherSupported)
            {
                ClearGameAccountSuggestions();
                return;
            }
            suggestionUids = _gameAccountService.GetSuggestionUids(CurrentGameBiz).Select(x => x.ToString()).ToList();
            UpdateSuggestionUids(AutoSuggestBox_Uid.Text);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get suggestion uids");
        }
    }


    private void AutoSuggestBox_Uid_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        try
        {
            if (args.Reason is AutoSuggestionBoxTextChangeReason.UserInput)
            {
                UpdateSuggestionUids(sender.Text);
            }
        }
        catch { }
    }


    private void TextBox_AccountUid_BeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        args.Cancel = !args.NewText.All(x => char.IsDigit(x));
    }


    private void UpdateSuggestionUids(string text)
    {
        try
        {
            if (suggestionUids != null && suggestionUids.Count > 0)
            {
                if (string.IsNullOrWhiteSpace(text))
                {
                    AutoSuggestBox_Uid.ItemsSource = suggestionUids;
                    AutoSuggestBox_Uid.IsSuggestionListOpen = true;
                }
                else
                {
                    var list = suggestionUids.Where(x => x != text && x.StartsWith(text)).ToList();
                    if (list.Count == 0)
                    {
                        AutoSuggestBox_Uid.IsSuggestionListOpen = false;
                    }
                    else
                    {
                        if (!(AutoSuggestBox_Uid.ItemsSource is List<string> source && source.SequenceEqual(list)))
                        {
                            AutoSuggestBox_Uid.ItemsSource = list;
                        }
                        AutoSuggestBox_Uid.IsSuggestionListOpen = true;
                    }
                }
            }
        }
        catch { }
    }


}
