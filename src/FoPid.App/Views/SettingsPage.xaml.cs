using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace FoPid.App.Views;

public sealed partial class SettingsPage : Page
{
    private bool _suppressLanguageChange;
    private bool _suppressThemeChange;

    public SettingsViewModel ViewModel { get; } = App.GetService<SettingsViewModel>();

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SettingsViewModel.SelectedLanguage) or null or "")
                SyncLanguageRadios();
            if (e.PropertyName is nameof(SettingsViewModel.SelectedTheme) or null or "")
                SyncThemeCombo();
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ThemeCombo.Items.Clear();
        foreach (var theme in ViewModel.Themes)
            ThemeCombo.Items.Add(ViewModel.ThemeDisplayName(theme));

        SyncLanguageRadios();
        SyncThemeCombo();
    }

    private void SyncLanguageRadios()
    {
        _suppressLanguageChange = true;
        EnglishRadio.IsChecked = ViewModel.SelectedLanguage == AppLanguage.English;
        PersianRadio.IsChecked = ViewModel.SelectedLanguage == AppLanguage.Persian;
        _suppressLanguageChange = false;
    }

    private void SyncThemeCombo()
    {
        _suppressThemeChange = true;
        ThemeCombo.SelectedIndex = (int)ViewModel.SelectedTheme;
        _suppressThemeChange = false;
    }

    private async void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(ViewModel.AboutCopyText);
        Clipboard.SetContent(package);

        CopiedText.Visibility = Visibility.Visible;
        await Task.Delay(2000);
        CopiedText.Visibility = Visibility.Collapsed;
    }

    private void LanguageRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_suppressLanguageChange)
            return;

        ViewModel.SelectedLanguage = PersianRadio.IsChecked == true
            ? AppLanguage.Persian
            : AppLanguage.English;
    }

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressThemeChange || ThemeCombo.SelectedIndex < 0)
            return;

        ViewModel.SelectedTheme = (AppTheme)ThemeCombo.SelectedIndex;
    }
}
