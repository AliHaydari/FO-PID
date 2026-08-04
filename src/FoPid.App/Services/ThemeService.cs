using Microsoft.UI.Xaml;

namespace FoPid.App.Services;

public sealed class ThemeService : IThemeService
{
    private readonly List<FrameworkElement> _roots = [];

    public void RegisterRoot(FrameworkElement root)
    {
        if (!_roots.Contains(root))
            _roots.Add(root);
    }

    public void Apply(AppTheme theme)
    {
        var elementTheme = theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };

        foreach (var root in _roots)
            root.RequestedTheme = elementTheme;
    }
}
