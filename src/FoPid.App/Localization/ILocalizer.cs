using System.ComponentModel;
using Microsoft.UI.Xaml;

namespace FoPid.App.Localization;

public interface ILocalizer : INotifyPropertyChanged
{
    AppLanguage Language { get; set; }
    FlowDirection FlowDirection { get; }
    string this[string key] { get; }
    string Format(string key, params object[] args);
}
