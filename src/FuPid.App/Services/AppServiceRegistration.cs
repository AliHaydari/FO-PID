using FuPid.App.Localization;
using FuPid.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace FuPid.App.Services;

public static class AppServiceRegistration
{
    public static IServiceCollection AddFuPidApp(this IServiceCollection services)
    {
        services.AddSingleton<ILocalizer, StubLocalizer>();
        services.AddTransient<ShellViewModel>();
        return services;
    }
}
