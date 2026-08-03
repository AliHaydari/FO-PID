using FuPid.App.Localization;
using Microsoft.UI.Xaml.Controls;

namespace FuPid.App.Views;

public sealed partial class PortCheckPage : Page
{
    public ILocalizer Loc { get; } = App.GetService<ILocalizer>();

    public string Title => Loc["PortCheck.Title"];

    public PortCheckPage() => InitializeComponent();
}
