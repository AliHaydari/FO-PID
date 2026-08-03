using FuPid.Core.Parsing;
using Xunit;

namespace FuPid.Core.Tests.Parsing;

public sealed class UrlAclParserTests
{
  private const string SyntheticUrlAcl =
"""
    Reserved URL            : http://*:5357/
    User: NT AUTHORITY\LOCAL SERVICE
    User: NT AUTHORITY\NETWORK SERVICE

    Reserved URL            : http://+:80/Temporary_Listen_Addresses/
    User: BUILTIN\Users
""";

  [Fact]
  public void Parse_extracts_5357_url_with_port_and_users()
  {
    var entries = UrlAclParser.Parse(SyntheticUrlAcl);

    var entry5357 = entries.FirstOrDefault(e => e.Url == "http://*:5357/");
    Assert.NotNull(entry5357);
    Assert.Equal(5357, entry5357!.Port);
    Assert.Equal(2, entry5357.Users.Count);
    Assert.Contains("NT AUTHORITY\\LOCAL SERVICE", entry5357.Users);
    Assert.Contains("NT AUTHORITY\\NETWORK SERVICE", entry5357.Users);
  }

  [Fact]
  public void Parse_extracts_80_temporary_listen_url_with_port()
  {
    var entries = UrlAclParser.Parse(SyntheticUrlAcl);

    var entry80 = entries.FirstOrDefault(e => e.Url == "http://+:80/Temporary_Listen_Addresses/");
    Assert.NotNull(entry80);
    Assert.Equal(80, entry80!.Port);
    Assert.Single(entry80.Users);
    Assert.Equal("BUILTIN\\Users", entry80.Users[0]);
  }

  [Fact]
  public void Parse_empty_input_returns_empty_without_throw()
  {
    var entries = UrlAclParser.Parse("");
    Assert.Empty(entries);
  }

  [Fact]
  public void Parse_garbage_input_returns_empty_without_throw()
  {
    var entries = UrlAclParser.Parse("no urlacl here");
    Assert.Empty(entries);
  }

  [Fact]
  public void Parse_localized_header_still_extracts_urls_and_users()
  {
    const string localized =
"""
    URL رزرو شده            : http://*:5357/
    User: NT AUTHORITY\LOCAL SERVICE
""";

    var entries = UrlAclParser.Parse(localized);

    Assert.Single(entries);
    Assert.Equal("http://*:5357/", entries[0].Url);
    Assert.Equal(5357, entries[0].Port);
    Assert.Single(entries[0].Users);
  }
}
