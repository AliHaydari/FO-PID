using FoPid.App.Services;
using FoPid.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace FoPid.App.Views;

public sealed partial class PidLookupPage : Page
{
    public PidLookupViewModel ViewModel { get; } = App.GetService<PidLookupViewModel>();

    public PidLookupPage() => InitializeComponent();

    private void CheckSocket_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: FoPid.Core.Model.SocketOwner socket })
            App.GetService<ShellViewModel>().NavigateToPortCheck(socket.LocalPort, socket.Protocol);
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        App.GetService<IDialogService>().SetXamlRoot(XamlRoot);
        PidBox.Focus(FocusState.Programmatic);
    }

    private void PidBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter)
            return;

        ViewModel.LookupCommand.Execute(null);
        e.Handled = true;
    }
}
