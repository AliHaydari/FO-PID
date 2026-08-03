using FuPid.App.Localization;
using FuPid.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace FuPid.App.Services;

public static class AppServiceRegistration
{
    public static IServiceCollection AddFuPidApp(this IServiceCollection services)
    {
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();
        services.AddSingleton<IFavoritesStore, FavoritesStore>();
        services.AddSingleton<ILocalizer, Localizer>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddTransient<ShellViewModel>();
        services.AddTransient<PortCheckViewModel>();
        services.AddTransient<SettingsViewModel>();
        return services;
    }
}
