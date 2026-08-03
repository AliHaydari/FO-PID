using System.ComponentModel;
using Microsoft.UI.Xaml;

namespace FuPid.App.Localization;

/// <summary>Placeholder until T10 replaces with full Localizer + Strings tables.</summary>
public sealed class StubLocalizer : ILocalizer
{
    public AppLanguage Language { get; set; } = AppLanguage.English;

    public FlowDirection FlowDirection => FlowDirection.LeftToRight;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => key;

    public string Format(string key, params object[] args) =>
        string.Format(this[key], args);
}
