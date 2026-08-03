using FuPid.App.Localization;
using Microsoft.UI.Xaml.Controls;

namespace FuPid.App.Views;

public sealed partial class RangeScanPage : Page
{
    public ILocalizer Loc { get; } = App.GetService<ILocalizer>();

    public string Title => Loc["RangeScan.Title"];

    public RangeScanPage() => InitializeComponent();
}
