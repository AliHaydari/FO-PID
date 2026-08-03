using FuPid.App.Services;
using FuPid.App.ViewModels;
using FuPid.Core.Model;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace FuPid.App.Views;

public sealed partial class PortCheckPage : Page
{
    public PortCheckViewModel ViewModel { get; } = App.GetService<PortCheckViewModel>();

    public PortCheckPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.GetService<IDialogService>().SetXamlRoot(XamlRoot);
        PortBox.Focus(FocusState.Programmatic);
        PortBox.KeyDown += OnPortBoxKeyDown;
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(PortCheckViewModel.Diagnosis) or nameof(PortCheckViewModel.HasDiagnosis))
                UpdateVerdictCard();
        };
    }

    private void UpdateVerdictCard()
    {
        if (ViewModel.Diagnosis is null)
            return;

        var brushConverter = (Converters.VerdictToBrushConverter)Resources["VerdictToBrush"];
        var glyphConverter = (Converters.VerdictToGlyphConverter)Resources["VerdictToGlyph"];
        VerdictCard.Background = (Microsoft.UI.Xaml.Media.Brush)brushConverter.Convert(
            ViewModel.Diagnosis.Verdict, typeof(Microsoft.UI.Xaml.Media.Brush), null!, string.Empty);
        VerdictIcon.Glyph = (string)glyphConverter.Convert(
            ViewModel.Diagnosis.Verdict, typeof(string), null!, string.Empty);
    }

    private void OnPortBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            if (ViewModel.CheckCommand.CanExecute(null))
                _ = ViewModel.CheckCommand.ExecuteAsync(null);
            e.Handled = true;
        }
    }

    private async void FavoriteChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: FavoritePort favorite })
            await ViewModel.CheckFavoriteCommand.ExecuteAsync(favorite);
    }

    private async void StopService_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ServiceInfo service })
            return;

        var row = FindDataContext<ProcessRowViewModel>(sender as DependencyObject);
        if (row is not null)
            await row.StopServiceCommand.ExecuteAsync(service);
    }

    private static T? FindDataContext<T>(DependencyObject? start) where T : class
    {
        var current = start;
        while (current is not null)
        {
            if (current is FrameworkElement { DataContext: T ctx })
                return ctx;

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }
}
