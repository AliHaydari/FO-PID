using FoPid.Core.Model;
using FoPid.Core.Parsing;
using FoPid.Core.Tests.Fixtures;
using Xunit;

namespace FoPid.Core.Tests.Parsing;

public sealed class DynamicPortRangeParserTests
{
  [Fact]
  public void Parse_FixtureC_returns_expected_values()
  {
    var range = DynamicPortRangeParser.Parse(
      RawOutput.FixtureC_DynamicPortTcp, PortProtocol.Tcp, isIPv6: false);

    Assert.NotNull(range);
    Assert.Equal(1024, range!.StartPort);
    Assert.Equal(13977, range.NumberOfPorts);
    Assert.Equal(15000, range.EndPort);
    Assert.False(range.IsWindowsDefault);
  }

  [Fact]
  public void Parse_windows_default_returns_IsWindowsDefault_true()
  {
    const string defaultFixture =
"""
Protocol tcp Dynamic Port Range
---------------------------------
Start Port      : 49152
Number of Ports : 16384
""";

    var range = DynamicPortRangeParser.Parse(defaultFixture, PortProtocol.Tcp, isIPv6: false);

    Assert.NotNull(range);
    Assert.True(range!.IsWindowsDefault);
    Assert.Equal(49152, range.StartPort);
    Assert.Equal(16384, range.NumberOfPorts);
    Assert.Equal(65535, range.EndPort);
  }

  [Fact]
  public void Parse_empty_input_returns_null_without_throw()
  {
    var range = DynamicPortRangeParser.Parse("", PortProtocol.Tcp, isIPv6: false);
    Assert.Null(range);
  }

  [Fact]
  public void Parse_garbage_input_returns_null_without_throw()
  {
    var range = DynamicPortRangeParser.Parse("no numbers here", PortProtocol.Tcp, isIPv6: false);
    Assert.Null(range);
  }

  [Fact]
  public void Parse_localized_header_still_extracts_values()
  {
    const string localized =
"""
پروتکل tcp محدوده پورت پویا
---------------------------------
پورت شروع      : 1024
تعداد پورت‌ها  : 13977
""";

    var range = DynamicPortRangeParser.Parse(localized, PortProtocol.Tcp, isIPv6: false);

    Assert.NotNull(range);
    Assert.Equal(1024, range!.StartPort);
    Assert.Equal(13977, range.NumberOfPorts);
  }
}
