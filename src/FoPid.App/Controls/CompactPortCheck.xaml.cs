using FoPid.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FoPid.App.Controls;

public sealed partial class CompactPortCheck : UserControl
{
    public ShellViewModel Shell { get; } = App.GetService<ShellViewModel>();
    public PortCheckViewModel Check { get; } = App.GetService<PortCheckViewModel>();

    public CompactPortCheck()
    {
        InitializeComponent();
        PortInput.Register(PortBox, Check);
    }

    public void FocusPort()
    {
        if (Check.ShowCompactPort)
            PortBox.Focus(FocusState.Programmatic);
    }
}
