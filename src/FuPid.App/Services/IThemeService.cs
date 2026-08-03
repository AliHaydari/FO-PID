using Microsoft.UI.Xaml;

namespace FuPid.App.Services;

public interface IThemeService
{
    void RegisterRoot(FrameworkElement root);

    void Apply(AppTheme theme);
}
