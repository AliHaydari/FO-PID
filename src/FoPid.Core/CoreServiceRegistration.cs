using FoPid.Core.Diagnostics;
using FoPid.Core.Platform;
using FoPid.Core.Providers;
using FoPid.Core.Remediation;
using Microsoft.Extensions.DependencyInjection;

namespace FoPid.Core;

public static class CoreServiceRegistration
{
    public static IServiceCollection AddFoPidCore(this IServiceCollection services)
    {
        services.AddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<INetshRunner, NetshRunner>();
        services.AddSingleton<IElevationContext, ElevationContext>();
        services.AddSingleton<IServiceInspector, ServiceInspector>();
        services.AddSingleton<IProcessInspector, ProcessInspector>();
        services.AddSingleton<ISocketProbe, SocketProbe>();
        services.AddSingleton<ISocketTableProvider, SocketTableProvider>();
        services.AddSingleton<IExcludedPortRangeProvider, ExcludedPortRangeProvider>();
        services.AddSingleton<IDynamicPortRangeProvider, DynamicPortRangeProvider>();
        services.AddSingleton<IReservedPortsProvider, ReservedPortsProvider>();
        services.AddSingleton<IHttpSysInspector, HttpSysInspector>();
        services.AddSingleton<IUrlAclProvider, UrlAclProvider>();
        services.AddSingleton<IPortProxyProvider, PortProxyProvider>();
        services.AddSingleton<IFreePortFinder, FreePortFinder>();
        services.AddSingleton<IFirewallInspector, FirewallInspector>();
        services.AddSingleton<IContainerOwnerResolver, ContainerOwnerResolver>();
        services.AddSingleton<ContainerPortReader>();
        services.AddSingleton<RemediationPlanner>();
        services.AddSingleton<SystemHealthChecker>();
        services.AddSingleton<IPortDiagnosticEngine, PortDiagnosticEngine>();
        services.AddSingleton<ProcessLookup>();
        services.AddSingleton<IRemediationExecutor, RemediationExecutor>();
        return services;
    }
}
