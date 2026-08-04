using FoPid.App.Localization;
using FoPid.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace FoPid.App.Services;

public static class AppServiceRegistration
{
    public static IServiceCollection AddFoPidApp(this IServiceCollection services)
    {
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();
        services.AddSingleton<IFavoritesStore, FavoritesStore>();
        services.AddSingleton<ILocalizer, Localizer>();
        services.AddSingleton<PortCheckNavigationState>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<ShellViewModel>();
        services.AddTransient<PortCheckViewModel>();
        services.AddTransient<AllPortsViewModel>();
        services.AddTransient<RangeScanViewModel>();
        services.AddTransient<SettingsViewModel>();
        return services;
    }
}
