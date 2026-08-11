using FoPid.App.Localization;
using FoPid.App.ViewModels;
using FoPid.Core.Platform;
using Microsoft.Extensions.DependencyInjection;

namespace FoPid.App.Services;

public static class AppServiceRegistration
{
    public static IServiceCollection AddFoPidApp(this IServiceCollection services)
    {
        // Replace Core's IElevationContext so relaunch releases the single-instance key and exits.
        var elevation = services.Single(d => d.ServiceType == typeof(IElevationContext));
        services.Remove(elevation);
        services.AddSingleton<IElevationContext>(
            _ => new SingleInstanceElevationContext(new ElevationContext()));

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
