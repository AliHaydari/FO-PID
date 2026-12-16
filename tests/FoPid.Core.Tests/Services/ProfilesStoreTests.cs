using FoPid.App.Services;
using FoPid.Core.Model;
using Xunit;

namespace FoPid.Core.Tests.Services;

public sealed class ProfilesStoreTests
{
    [Fact]
    public void Http_health_is_opt_in_and_the_path_and_scheme_survive_reloading()
    {
        var directory = Directory.CreateTempSubdirectory("FoPidProfiles-");
        try
        {
            var path = Path.Combine(directory.FullName, "profiles.json");
            File.WriteAllText(path, """
                [{"Name":"App","Ports":[{"Port":5000,"Expectation":1},{"Port":5001,"Expectation":1}]}]
                """);
            var store = new ProfilesStore(path);
            var project = Assert.Single(store.Load());
            Assert.All(project.Ports, p => Assert.Empty(p.HttpHealthPath));
            project.Ports[1].HttpHealthPath = "/health/ready";
            project.Ports[1].HttpHealthUseHttps = true;
            store.Save([project]);

            var ports = Assert.Single(new ProfilesStore(path).Load()).Ports;
            Assert.Empty(ports[0].HttpHealthPath);
            Assert.False(ports[0].HttpHealthUseHttps);
            Assert.Equal("/health/ready", ports[1].HttpHealthPath);
            Assert.True(ports[1].HttpHealthUseHttps);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Legacy_profiles_remain_report_only_and_health_settings_round_trip_by_protocol()
    {
        var directory = Directory.CreateTempSubdirectory("FoPidProfiles-");
        try
        {
            var path = Path.Combine(directory.FullName, "profiles.json");
            File.WriteAllText(path, """
                [{"Name":"App","Ports":[{"Port":53,"Protocol":0},{"Port":53,"Protocol":1}],"PortsText":"53, 53/udp"}]
                """);
            var store = new ProfilesStore(path);
            var project = Assert.Single(store.Load());
            Assert.All(project.Ports, p => Assert.Equal(PortExpectation.ReportOnly, p.Expectation));
            Assert.All(project.Ports, p => Assert.Empty(p.ExpectedProcess));
            project.Ports[0].Expectation = PortExpectation.Free;
            project.Ports[1].Expectation = PortExpectation.Listening;
            project.Ports[1].ServiceName = "سرویس DNS";
            project.Ports[1].ExpectedProcess = "My DNS.dll";
            store.Save([project]);

            var loaded = Assert.Single(new ProfilesStore(path).Load());
            Assert.Equal("53, 53/udp", loaded.PortsText);
            Assert.Equal(PortExpectation.Free, loaded.Ports[0].Expectation);
            Assert.Equal(PortProtocol.Udp, loaded.Ports[1].Protocol);
            Assert.Equal(PortExpectation.Listening, loaded.Ports[1].Expectation);
            Assert.Equal("سرویس DNS", loaded.Ports[1].ServiceName);
            Assert.Empty(loaded.Ports[0].ExpectedProcess);
            Assert.Equal("My DNS.dll", loaded.Ports[1].ExpectedProcess);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
