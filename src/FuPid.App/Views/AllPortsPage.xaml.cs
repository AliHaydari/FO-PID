using FuPid.App.Localization;
using Microsoft.UI.Xaml.Controls;

namespace FuPid.App.Views;

public sealed partial class AllPortsPage : Page
{
    public ILocalizer Loc { get; } = App.GetService<ILocalizer>();

    public string Title => Loc["AllPorts.Title"];

    public AllPortsPage() => InitializeComponent();
}
