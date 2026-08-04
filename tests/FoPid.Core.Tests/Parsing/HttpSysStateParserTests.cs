using FoPid.Core.Parsing;
using FoPid.Core.Tests.Fixtures;
using Xunit;

namespace FoPid.Core.Tests.Parsing;

public sealed class HttpSysStateParserTests
{
  [Fact]
  public void Parse_FixtureD_returns_pid_image_and_service()
  {
    var registrations = HttpSysStateParser.Parse(RawOutput.FixtureD_HttpSysState);

    Assert.Single(registrations);
    var reg = registrations[0];
    Assert.Equal(4892, reg.ProcessId);
    Assert.Equal("<?>", reg.ImageName);
    Assert.Contains("GameSDK Service", reg.ServiceNames);
  }

  [Fact]
  public void Parse_empty_input_returns_empty_without_throw()
  {
    var registrations = HttpSysStateParser.Parse("");
    Assert.Empty(registrations);
  }

  [Fact]
  public void Parse_garbage_input_returns_empty_without_throw()
  {
    var registrations = HttpSysStateParser.Parse("random noise\nno processes here");
    Assert.Empty(registrations);
  }

  [Fact]
  public void Parse_localized_header_still_extracts_process_block()
  {
    const string localized =
"""
نمای HTTP service state:
        ID: 1234, image: test.exe
        Services: My Service, Other Service
        http://localhost:8080/
""";

    var registrations = HttpSysStateParser.Parse(localized);

    Assert.Single(registrations);
    Assert.Equal(1234, registrations[0].ProcessId);
    Assert.Equal("test.exe", registrations[0].ImageName);
    Assert.Equal(2, registrations[0].ServiceNames.Count);
    Assert.Single(registrations[0].RegisteredUrls);
  }
}
