using FoPid.App.Services;
using FoPid.Core.Model;
using Xunit;

namespace FoPid.Core.Tests.Services;

public sealed class ProjectImporterTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("FoPidImport-");

    private void Write(string relative, string contents)
    {
        var path = Path.Combine(_root.FullName, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
    }

    [Fact]
    public void Solution_finds_launch_and_kestrel_bindings_without_importing_unrelated_values()
    {
        Write("src/Orders.Api/Properties/launchSettings.json", """
            {
              // Both profiles bind the same HTTP port.
              "profiles": {
                "http": { "applicationUrl": "http://localhost:5000", "launchUrl": "http://localhost:9876/docs" },
                "https": { "applicationUrl": "https://[::1]:7000; http://localhost:5000",
                  "environmentVariables": { "ASPNETCORE_URLS": "http://+:6000", "TOKEN": "unrelated" } }
              },
              "iisSettings": { "iisExpress": { "applicationUrl": "http://localhost:5001", "sslPort": 44321 } },
            }
            """);
        Write("src/Orders.Api/appsettings.Development.json", """
            { "kestrel": { "Endpoints": { "Local": { "Url": "http://*:5000" }, "Api": { "Url": "https://0.0.0.0:7001" } } },
              "ConnectionStrings": { "Db": "Host=db;Port=5432;Password=private" },
              "ExternalUrl": "https://example.test:8999" }
            """);
        Write("src/Worker/appsettings.json", """{"Urls":"http://127.0.0.1:6100","HTTP_PORTS":"6200;6201"}""");

        var (profile, skipped) = ProjectImporter.Scan(_root.FullName, TestContext.Current.CancellationToken);

        Assert.Equal(0, skipped);
        Assert.Equal(_root.Name, profile.Name);
        Assert.Equal("5000, 5001, 6000, 6100, 6200, 6201, 7000, 7001, 44321", profile.PortsText);
        Assert.All(profile.Ports, p =>
        {
            Assert.Equal(p.Port is >= 6100 and <= 6201 ? "Worker" : "Orders.Api", p.ServiceName);
            Assert.Equal(PortExpectation.ReportOnly, p.Expectation);
            Assert.Empty(p.ExpectedProcess);
        });
    }

    [Theory]
    [InlineData("docker-compose.yml")]
    [InlineData("compose.yaml")]
    [InlineData("docker-compose.override.yaml")]
    [InlineData("compose.dev.yml")]
    public void Compose_imports_only_fixed_host_ports_with_their_protocol(string file)
    {
        Write(file, """
            services:
              api:
                ports:
                  - "127.0.0.1:8080:80"
                  - "[::1]:8080:80/tcp" # same binding
                  - "443"
                  - "${PORT}:9000"
                  - "0:9001"
                  - "99999:80"
                  - "8082:80/sctp"
                expose: [8083]
              dns:
                ports:
                  - "5353:53/udp"
                  - target: 53
                    published: "5353"
                    protocol: tcp
                  - {target: 54, published: 5354, protocol: udp}
                  - target: 55
              db:
                ports: ["15432:5432"]
            """);

        var (profile, skipped) = ProjectImporter.Scan(_root.FullName, TestContext.Current.CancellationToken);

        Assert.Equal(0, skipped);
        Assert.Equal("5353, 5353/udp, 5354/udp, 8080, 15432", profile.PortsText);
        Assert.Equal(["dns", "dns", "dns", "api", "db"], profile.Ports.Select(p => p.ServiceName));
    }

    [Fact]
    public void Overlapping_services_are_combined_by_port_and_protocol_in_stable_order()
    {
        Write("Web/appsettings.json", """{"Urls":"http://localhost:8080"}""");
        Write("compose.yml", """
            services:
              api:
                ports: ["8080:80", "8080:53/udp"]
            """);
        var ports = ProjectImporter.Scan(_root.FullName, TestContext.Current.CancellationToken).Profile.Ports;
        Assert.Equal(["api, Web", "api"], ports.Select(p => p.ServiceName));
        Assert.Equal([PortProtocol.Tcp, PortProtocol.Udp], ports.Select(p => p.Protocol));
    }

    [Fact]
    public void Container_profiles_ignore_internal_ports_and_accept_explicit_host_bindings()
    {
        Write("Api/Properties/launchSettings.json", """
            {"profiles": {
                "container": {"commandName":"Docker","httpPort":8081,"sslPort":8443,
                  "environmentVariables":{"ASPNETCORE_HTTP_PORTS":"80","ASPNETCORE_HTTPS_PORTS":"443"}},
                "local": {"commandName":"Project","environmentVariables":{"ASPNETCORE_HTTPS_PORTS":"7010;7011"}}
            }}
            """);

        Assert.Equal("7010, 7011, 8081, 8443", ProjectImporter.Scan(_root.FullName, TestContext.Current.CancellationToken).Profile.PortsText);
    }

    [Fact]
    public void Invalid_files_do_not_hide_valid_results_or_scan_build_outputs()
    {
        Write("Bad/Properties/launchSettings.json", "{");
        Write("Bad/compose.yml", "services: [");
        Write("Deep/compose.yml", "services: " + new string('[', 80) + new string(']', 80));
        Write("Big/appsettings.json", new string(' ', 1024 * 1024 + 1));
        foreach (var dir in new[] { "bin", "obj", ".git", ".vs", "node_modules" })
            Write(dir + "/appsettings.json", """{"Urls":"http://localhost:1001"}""");
        Write("Good/appsettings.json", """
            {"Urls":"http://localhost:0;http://localhost:65536;http://localhost:65535;invalid;http://localhost:1"}
            """);
        var (profile, skipped) = ProjectImporter.Scan(_root.FullName, TestContext.Current.CancellationToken);
        Assert.Equal(4, skipped);
        Assert.Equal("1, 65535", profile.PortsText);
    }

    [Fact]
    public void Cancellation_stops_discovery() =>
        Assert.Throws<OperationCanceledException>(() => ProjectImporter.Scan(_root.FullName, new CancellationToken(true)));

    public void Dispose() => _root.Delete(recursive: true);
}
