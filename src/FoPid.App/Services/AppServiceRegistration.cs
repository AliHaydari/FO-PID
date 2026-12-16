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
        services.AddSingleton<IProfilesStore, ProfilesStore>();
        services.AddSingleton<IToastService, ToastService>();
        services.AddSingleton<ILocalizer, Localizer>();
        services.AddSingleton<PortCheckNavigationState>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IUpdateChecker, UpdateChecker>();
        services.AddSingleton<IUpdateInstaller, UpdateInstaller>();
        services.AddSingleton<UpdateViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<SmartSearchViewModel>();
        // Singletons so results survive page navigation (pages themselves are recreated).
        services.AddSingleton<PortCheckViewModel>();
        services.AddSingleton<AllPortsViewModel>();
        services.AddSingleton<RangeScanViewModel>();
        services.AddSingleton<PidLookupViewModel>();
        services.AddSingleton<ContainerDashboardViewModel>();
        services.AddTransient<SettingsViewModel>();
        return services;
    }
}
