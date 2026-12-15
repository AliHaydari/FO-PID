using FoPid.App.Services;
using FoPid.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace FoPid.App.Controls;

internal static class PortInput
{
    public static void Register(NumberBox box, PortCheckViewModel check)
    {
        // NumberBox handles Enter before the bound Value is committed.
        box.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Enter)
                return;

            e.Handled = true;
            if (e.OriginalSource is TextBox input &&
                double.TryParse(SmartSearchQuery.NormalizeDigits(input.Text), out var port))
                check.PortValue = port;
            if (check.CheckCommand.CanExecute(null))
                check.CheckCommand.Execute(null);
        }), true);
    }
}
