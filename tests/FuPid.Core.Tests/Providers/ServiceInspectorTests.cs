using FuPid.Core.Providers;
using Xunit;

namespace FuPid.Core.Tests.Providers;

public sealed class ServiceInspectorTests
{
    [Fact]
    public void GetServicesForProcesses_returns_without_throwing()
    {
        var inspector = new ServiceInspector();
        var exception = Record.Exception(() => inspector.GetServicesForProcesses(new[] { 4 }));
        Assert.Null(exception);
    }

    [Fact]
    public void GetServicesForProcess_empty_pid_returns_empty()
    {
        var inspector = new ServiceInspector();
        var services = inspector.GetServicesForProcess(0);
        Assert.Empty(services);
    }

    [Fact]
    public void GetServicesForProcesses_system_pid_may_have_services()
    {
        var inspector = new ServiceInspector();
        var services = inspector.GetServicesForProcesses(new[] { 4 });

        // svchost-hosted services are common; assert shape only
        foreach (var service in services)
        {
            Assert.False(string.IsNullOrWhiteSpace(service.ServiceName));
            Assert.False(string.IsNullOrWhiteSpace(service.DisplayName));
            Assert.Equal(4, service.ProcessId);
        }
    }
}
