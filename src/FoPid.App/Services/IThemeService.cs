using Microsoft.UI.Xaml;

namespace FoPid.App.Services;

public interface IThemeService
{
    void RegisterRoot(FrameworkElement root);

    void Apply(AppTheme theme);
}
