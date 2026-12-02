using System.Text;
using FoPid.Core.Model;
using FoPid.Core.Providers;
using Xunit;

namespace FoPid.Core.Tests.Providers;

public sealed class OwnerAndFirewallParsingTests
{
  [Fact]
  public void Docker_matches_single_and_range_published_ports()
  {
    const string output =
      "abc123|web|nginx:1|0.0.0.0:8080->80/tcp, :::8080->80/tcp\n" +
      "def456|multi|img|0.0.0.0:5000-5002->5000-5002/tcp\n" +
      "ghi789|internal|img|443/tcp\n";

    Assert.Equal(["web"], ContainerOwnerResolver.ParseDockerPs(output, 8080, PortProtocol.Tcp).Select(h => h.Name));
    Assert.Equal(["multi"], ContainerOwnerResolver.ParseDockerPs(output, 5001, PortProtocol.Tcp).Select(h => h.Name));
    Assert.Empty(ContainerOwnerResolver.ParseDockerPs(output, 8080, PortProtocol.Udp));
    Assert.Empty(ContainerOwnerResolver.ParseDockerPs(output, 443, PortProtocol.Tcp));
  }

  [Fact]
  public void Wsl_utf16_output_read_as_utf8_is_cleaned()
  {
    var raw = Encoding.UTF8.GetString(Encoding.Unicode.GetBytes("Ubuntu\r\ndocker-desktop\r\nDebian\r\n"));

    Assert.Equal(["Ubuntu", "Debian"], ContainerOwnerResolver.ParseWslList(raw));
  }

  [Theory]
  [InlineData("*", 80, FirewallInspector.PortMatch.Any)]
  [InlineData("", 80, FirewallInspector.PortMatch.Any)]
  [InlineData("80,443", 443, FirewallInspector.PortMatch.Port)]
  [InlineData("5000-5010", 5010, FirewallInspector.PortMatch.Port)]
  [InlineData("5000-5010", 5011, FirewallInspector.PortMatch.None)]
  [InlineData("RPC,8080", 80, FirewallInspector.PortMatch.None)]
  public void Firewall_local_ports_matching(string spec, int port, FirewallInspector.PortMatch expected) =>
    Assert.Equal(expected, FirewallInspector.MatchLocalPorts(spec, port));

  [Fact]
  public void Firewall_relevance_keeps_port_rules_and_owner_program_rules_only()
  {
    const string owner = @"C:\Apps\Svc\svc.exe";
    FirewallInspector.RawRule R(string name, string? prog, string? ports, bool allow = true, string? group = null) =>
      new(name, allow, "Private", prog, ports, group);

    var rules = FirewallInspector.SelectRelevant(
    [
      R("explicit", null, "135"),
      R("owner-any", @"c:\apps\svc\..\svc\SVC.EXE", "*"),
      R("other-any", @"C:\Apps\Other\chrome.exe", "*"),
      R("no-program-any", null, "*"),
      R("other-port", null, "80")
    ], 135, [owner]);

    Assert.Equal(["explicit", "owner-any"], rules.Select(r => r.Name));
  }

  [Fact]
  public void Firewall_display_name_falls_back_for_indirect_names()
  {
    FirewallInspector.RawRule R(string name, string? prog, string? group) => new(name, true, "Private", prog, "*", group);

    Assert.Equal("Core Networking", FirewallInspector.DisplayName(R("@{x?ms-resource://y}", @"C:\a\b.exe", "Core Networking")));
    Assert.Equal("b.exe", FirewallInspector.DisplayName(R("@{x}", @"C:\a\b.exe", "@{g}")));
    Assert.Equal("(unnamed rule)", FirewallInspector.DisplayName(R("@{x}", null, null)));
    Assert.Equal("Plain", FirewallInspector.DisplayName(R("Plain", null, null)));
  }

  [Fact]
  public void Firewall_summary_block_wins_and_default_block_applies_without_rules()
  {
    var allow = new FirewallRuleInfo("a", true, "Private", null, false);
    var block = new FirewallRuleInfo("b", false, "Private", null, false);

    Assert.Equal(FirewallStatus.Blocked, FirewallInspector.Summarize(false, false, [allow, block]));
    Assert.Equal(FirewallStatus.Allowed, FirewallInspector.Summarize(false, true, [allow]));
    Assert.Equal(FirewallStatus.NoRuleDefaultBlock, FirewallInspector.Summarize(false, true, []));
    Assert.Equal(FirewallStatus.FirewallOff, FirewallInspector.Summarize(true, true, []));
  }
}
