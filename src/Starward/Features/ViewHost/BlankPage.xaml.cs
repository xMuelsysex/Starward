// 文件说明：BlankPage 页面的代码后置，负责数据加载、事件处理和界面状态同步。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using GameSelectorControl = Starward.Features.GameSelector.GameSelector;


namespace Starward.Features.ViewHost;

public sealed partial class BlankPage : Page
{
    public BlankPage()
    {
        this.InitializeComponent();
    }

    public GameSelectorControl? GameSelector { get; private set; }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        GameSelector = e.Parameter as GameSelectorControl;
        Bindings.Update();
    }
}
