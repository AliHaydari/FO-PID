using System.ComponentModel;
using Microsoft.UI.Xaml;

namespace FoPid.App.Localization;

public sealed class Localizer : ILocalizer
{
    private readonly Services.ISettingsStore _settingsStore;
    private AppLanguage _language;

    public Localizer(Services.ISettingsStore settingsStore)
    {
        _settingsStore = settingsStore;
        _language = settingsStore.Load().Language;
    }

    public AppLanguage Language
    {
        get => _language;
        set
        {
            if (_language == value)
                return;

            _language = value;
            var settings = _settingsStore.Load();
            settings.Language = value;
            _settingsStore.Save(settings);

            OnPropertyChanged(nameof(Language));
            OnPropertyChanged(nameof(FlowDirection));
            OnPropertyChanged(string.Empty);
        }
    }

    public FlowDirection FlowDirection =>
        Language == AppLanguage.Persian ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    public string this[string key]
    {
        get
        {
            var table = Language == AppLanguage.Persian ? Strings.Fa : Strings.En;
            return table.TryGetValue(key, out var value) ? value : key;
        }
    }

    public string Format(string key, params object[] args) =>
        string.Format(this[key], args);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
