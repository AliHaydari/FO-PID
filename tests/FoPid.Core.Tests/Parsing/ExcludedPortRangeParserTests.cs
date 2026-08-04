using FoPid.Core.Model;
using FoPid.Core.Parsing;
using FoPid.Core.Tests.Fixtures;
using Xunit;

namespace FoPid.Core.Tests.Parsing;

public sealed class ExcludedPortRangeParserTests
{
  [Fact]
  public void Parse_FixtureA_returns_exactly_22_ranges()
  {
    var ranges = ExcludedPortRangeParser.Parse(
      RawOutput.FixtureA_ExcludedPortRangeTcp, PortProtocol.Tcp, isIPv6: false);

    Assert.Equal(22, ranges.Count);
  }

  [Fact]
  public void Parse_FixtureA_administered_only_on_50000_50059()
  {
    var ranges = ExcludedPortRangeParser.Parse(
      RawOutput.FixtureA_ExcludedPortRangeTcp, PortProtocol.Tcp, isIPv6: false);

    var administered = ranges.Where(r => r.IsAdministered).ToList();
    Assert.Single(administered);
    Assert.Equal(50000, administered[0].StartPort);
    Assert.Equal(50059, administered[0].EndPort);
    Assert.Equal(21, ranges.Count(r => !r.IsAdministered));
  }

  [Fact]
  public void Parse_FixtureA_contains_8283_not_8284()
  {
    var ranges = ExcludedPortRangeParser.Parse(
      RawOutput.FixtureA_ExcludedPortRangeTcp, PortProtocol.Tcp, isIPv6: false);

    Assert.Contains(ranges, r => r.Contains(8283));
    Assert.DoesNotContain(ranges, r => r.Contains(8284));
  }

  [Fact]
  public void Parse_empty_input_returns_empty_without_throw()
  {
    var ranges = ExcludedPortRangeParser.Parse("", PortProtocol.Tcp, isIPv6: false);
    Assert.Empty(ranges);
  }

  [Fact]
  public void Parse_garbage_input_returns_empty_without_throw()
  {
    var ranges = ExcludedPortRangeParser.Parse(
      "not a port table\nfoo bar baz\n???", PortProtocol.Tcp, isIPv6: false);
    Assert.Empty(ranges);
  }

  [Fact]
  public void Parse_localized_header_still_extracts_numeric_rows()
  {
    const string localized =
"""
پروتکل tcp محدوده‌های مستثنی پورت

پورت شروع    پورت پایان
----------    --------
      1077        1176
      8283        8283
""";

    var ranges = ExcludedPortRangeParser.Parse(localized, PortProtocol.Tcp, isIPv6: false);

    Assert.Equal(2, ranges.Count);
    Assert.Contains(ranges, r => r.StartPort == 1077 && r.EndPort == 1176);
    Assert.Contains(ranges, r => r.StartPort == 8283 && r.EndPort == 8283);
  }
}
