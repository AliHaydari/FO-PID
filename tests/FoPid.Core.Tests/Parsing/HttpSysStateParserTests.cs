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
  public void Parse_named_queue_captures_queue_name_and_urls_and_unnamed_is_null()
  {
    const string output =
"""
Request queue name: DefaultAppPool
    Version: 2.0
    State: Active
    Processes:
        ID: 5120, image: w3wp.exe
    Registered URLs:
        HTTP://*:80/
        HTTP://*:8080/

Request queue name: Request queue is unnamed.
    Processes:
        ID: 4892, image: <?>
        Services: GameSDK Service
""";

    var registrations = HttpSysStateParser.Parse(output);

    Assert.Equal(2, registrations.Count);
    Assert.Equal("DefaultAppPool", registrations[0].RequestQueueName);
    Assert.Equal(5120, registrations[0].ProcessId);
    Assert.Equal(["HTTP://*:80/", "HTTP://*:8080/"], registrations[0].RegisteredUrls);
    Assert.Null(registrations[1].RequestQueueName);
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

  [Fact]
  public void Parse_keeps_urls_when_queue_name_repeats_inside_url_group()
  {
    // Real netsh layout: the queue name is repeated, indented, inside "URL groups".
    const string output = """
      Request queue name: TestAppPool
          Version: 2.0
          State: Active
          Processes:
              ID: 6616, image: C:\app\app.exe
          URL groups:
          URL group ID: FE00000420000001
              State: Active
              Request queue name: TestAppPool
                  Number of registered URLs: 1
                  Registered URLs:
                      HTTP://LOCALHOST:18765/
      """;

    var registrations = HttpSysStateParser.Parse(output);

    var registration = Assert.Single(registrations);
    Assert.Equal("TestAppPool", registration.RequestQueueName);
    Assert.Equal(["HTTP://LOCALHOST:18765/"], registration.RegisteredUrls);
  }
}
