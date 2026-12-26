using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Threading.Tasks;

namespace Starward.Helpers;

internal static class RecordUrlDialog
{
    public static async Task<string?> ShowAsync(XamlRoot root, StackPanel? instructions = null)
    {
        var input = new TextBox { PlaceholderText = Lang.GachaLogPage_InputURL };
        if (instructions is not null)
        {
            input.Margin = new Thickness(0, 8, 0, 0);
            instructions.Children.Add(input);
        }
        var dialog = new ContentDialog
        {
            Title = Lang.GachaLogPage_InputURL,
            Content = instructions is null ? input : instructions,
            PrimaryButtonText = Lang.Common_Confirm,
            SecondaryButtonText = Lang.Common_Cancel,
            IsPrimaryButtonEnabled = false,
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = root,
        };
        input.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(input.Text);
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? input.Text : null;
    }
}
