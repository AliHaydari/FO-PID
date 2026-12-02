using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Model;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

namespace FoPid.App.Views;

public sealed partial class PortCheckPage : Page
{
    public PortCheckViewModel ViewModel { get; } = App.GetService<PortCheckViewModel>();

    public PortCheckPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        // NumberBox marks Enter as handled, so a plain KeyDown/KeyUp handler never sees it.
        PortBox.AddHandler(KeyDownEvent, new KeyEventHandler(OnPortBoxKeyDown), true);
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        TryConsumeNavigationRequest();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.GetService<IDialogService>().SetXamlRoot(XamlRoot);
        PortBox.Focus(FocusState.Programmatic);
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;

        UpdateVerdictCard();
        TryConsumeNavigationRequest();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(PortCheckViewModel.Diagnosis) or nameof(PortCheckViewModel.HasDiagnosis))
            UpdateVerdictCard();
    }

    private void TryConsumeNavigationRequest()
    {
        var nav = App.GetService<PortCheckNavigationState>();
        if (!nav.TryConsume(out var port, out var protocol))
            return;

        ViewModel.PortValue = port;
        ViewModel.SelectedProtocolIndex = protocol == PortProtocol.Udp ? 1 : 0;
        _ = ViewModel.CheckCommand.ExecuteAsync(null);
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
            // Value/Text are not committed yet when Enter arrives; read the inner TextBox.
            if (e.OriginalSource is TextBox { Text: var text } && double.TryParse(text, out var typed))
                ViewModel.PortValue = typed;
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

    private async void RecentChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: RecentCheck recent })
            await ViewModel.CheckRecentCommand.ExecuteAsync(recent);
    }

    private void FreePortChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int port })
            ViewModel.CopyPortCommand.Execute(port);
    }

    private async void ProfileRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ProfileResultRow row })
            await ViewModel.LoadProfileRowCommand.ExecuteAsync(row);
    }

    private void CopyMarkdown_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        ViewModel.CopyMarkdownCommand.Execute(null);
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
