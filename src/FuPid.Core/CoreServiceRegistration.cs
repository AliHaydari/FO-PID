using FuPid.Core.Diagnostics;
using FuPid.Core.Platform;
using FuPid.Core.Providers;
using FuPid.Core.Remediation;
using Microsoft.Extensions.DependencyInjection;

namespace FuPid.Core;

public static class CoreServiceRegistration
{
    public static IServiceCollection AddFuPidCore(this IServiceCollection services)
    {
        services.AddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<INetshRunner, NetshRunner>();
        services.AddSingleton<IElevationContext, ElevationContext>();
        services.AddSingleton<IServiceInspector, ServiceInspector>();
        services.AddSingleton<IProcessInspector, ProcessInspector>();
        services.AddSingleton<RemediationPlanner>();
        services.AddSingleton<SystemHealthChecker>();
        services.AddSingleton<IRemediationExecutor, RemediationExecutor>();
        return services;
    }
}
