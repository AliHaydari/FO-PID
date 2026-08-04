using FoPid.Core.Parsing;
using FoPid.Core.Tests.Fixtures;
using Xunit;

namespace FoPid.Core.Tests.Parsing;

public sealed class PortProxyParserTests
{
  [Fact]
  public void Parse_FixtureF_empty_returns_empty_list()
  {
    var entries = PortProxyParser.Parse(RawOutput.FixtureF_PortProxyEmpty);
    Assert.Empty(entries);
  }

  [Fact]
  public void Parse_blank_lines_returns_empty_list_without_throw()
  {
    var entries = PortProxyParser.Parse("\r\n\r\n");
    Assert.Empty(entries);
  }

  [Fact]
  public void Parse_nonempty_line_extracts_entry()
  {
    const string output =
"""
Listen on ipv4:             Connect to ipv4:

Address         Port        Address         Port
--------------- ----------  --------------- ----------
0.0.0.0         8283        172.17.0.2      8283
""";

    var entries = PortProxyParser.Parse(output);

    Assert.Single(entries);
    Assert.Equal("v4tov4", entries[0].Kind);
    Assert.Equal("0.0.0.0", entries[0].ListenAddress);
    Assert.Equal(8283, entries[0].ListenPort);
    Assert.Equal("172.17.0.2", entries[0].ConnectAddress);
    Assert.Equal(8283, entries[0].ConnectPort);
  }

  [Fact]
  public void Parse_v4tov6_section_uses_kind_from_header()
  {
    const string output =
"""
v4tov6

0.0.0.0         9090        ::1             9090
""";

    var entries = PortProxyParser.Parse(output);

    Assert.Single(entries);
    Assert.Equal("v4tov6", entries[0].Kind);
  }

  [Fact]
  public void Parse_garbage_input_returns_empty_without_throw()
  {
    var entries = PortProxyParser.Parse("not portproxy data\nfoo bar");
    Assert.Empty(entries);
  }

  [Fact]
  public void Parse_localized_header_still_extracts_numeric_rows()
  {
    const string localized =
"""
شنود روی ipv4:             اتصال به ipv4:

آدرس            پورت        آدرس            پورت
--------------- ----------  --------------- ----------
0.0.0.0         5357        10.0.0.1        5357
""";

    var entries = PortProxyParser.Parse(localized);

    Assert.Single(entries);
    Assert.Equal(5357, entries[0].ListenPort);
    Assert.Equal(5357, entries[0].ConnectPort);
  }
}
