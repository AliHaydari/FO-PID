using FoPid.App.Services;
using FoPid.Core.Model;
using Xunit;

namespace FoPid.Core.Tests.Services;

public sealed class SmartSearchQueryTests
{
    [Theory]
    [InlineData(" 8080 ", 8080)]
    [InlineData("۸۰۸۰", 8080)]
    [InlineData("١٤٣٣", 1433)]
    [InlineData("65535/TCP", 65535)]
    [InlineData("localhost:5000", 5000)]
    [InlineData("https://localhost:7001/swagger?next=123", 7001)]
    [InlineData("https://[::1]/docs", 443)]
    [InlineData("http://example.test/a:9100", 80)]
    [InlineData("System.IO.IOException: Failed to bind to address https://127.0.0.1:5001: address already in use.", 5001)]
    [InlineData("Error response from daemon: Bind for 0.0.0.0:8080 failed: port is already allocated", 8080)]
    [InlineData("Ports are not available: exposing port TCP 0.0.0.0:5432 -> 127.0.0.1:0: listen tcp 0.0.0.0:5432: bind", 5432)]
    [InlineData("SocketException (10048): address already in use [::]:6000", 6000)]
    [InlineData("Unable to start IIS Express.\r\nPort '۱۲۳۴' is in use.", 1234)]
    public void Extracts_local_port_without_treating_error_codes_as_ports(string input, int port)
    {
        var query = Assert.IsType<SmartSearchQuery.Ports>(SmartSearchQuery.Parse(input));
        var target = Assert.Single(query.Items);
        Assert.Equal(port, target.Port);
        Assert.Equal(PortProtocol.Tcp, target.Protocol);
    }

    [Fact]
    public void Batch_preserves_order_and_deduplicates_by_port_and_protocol()
    {
        var query = Assert.IsType<SmartSearchQuery.Ports>(SmartSearchQuery.Parse("۸۰۸۰، 53/UDP, 8080/tcp, 53"));
        Assert.Equal(["8080/Tcp", "53/Udp", "53/Tcp"], query.Items.Select(p => $"{p.Port}/{p.Protocol}"));
    }

    [Theory]
    [InlineData("0.0.0.0:5353->53/udp", PortProtocol.Udp)]
    [InlineData("[::]:۵۳۵۳->۵۳/UDP", PortProtocol.Udp)]
    [InlineData(":::5353->53/udp", PortProtocol.Udp)]
    [InlineData("5353->53/udp", PortProtocol.Udp)]
    [InlineData("dns  127.0.0.1:5353->53/udp, 0.0.0.0:8080->80/tcp", PortProtocol.Udp)]
    [InlineData("0.0.0.0:5353->53/tcp, [::]:9090->80/udp", PortProtocol.Tcp)]
    [InlineData("[::1]:5353/udp", PortProtocol.Udp)]
    public void Published_endpoints_use_the_first_host_port_and_its_protocol(string input, PortProtocol expected)
    {
        var query = Assert.IsType<SmartSearchQuery.Ports>(SmartSearchQuery.Parse(input));
        var target = Assert.Single(query.Items);
        Assert.Equal(5353, target.Port);
        Assert.Equal(expected, target.Protocol);
    }

    [Theory]
    [InlineData("listen udp 0.0.0.0:53: bind: access denied")]
    [InlineData("53/udp")]
    public void Explicit_udp_is_preserved(string input)
    {
        var target = Assert.Single(Assert.IsType<SmartSearchQuery.Ports>(SmartSearchQuery.Parse(input)).Items);
        Assert.Equal(53, target.Port);
        Assert.Equal(PortProtocol.Udp, target.Protocol);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("-42")]
    [InlineData("pid:0")]
    [InlineData("pid:2147483648")]
    [InlineData("pid:1.5")]
    [InlineData("8080-7999")]
    [InlineData("1-65536")]
    [InlineData("8080, bad")]
    [InlineData("8080, 0")]
    [InlineData("53/udpp")]
    [InlineData("http://localhost:99999")]
    [InlineData("http://localhost:0")]
    [InlineData("SocketException (10048): address already in use")]
    [InlineData("error at 12:34:56 on line 399")]
    [InlineData(" ")]
    public void Invalid_or_ambiguous_input_never_starts_a_check(string input) =>
        Assert.Null(SmartSearchQuery.Parse(input));

    [Fact]
    public void Pid_is_not_limited_to_port_numbers() =>
        Assert.Equal(new SmartSearchQuery.Pid(98765), SmartSearchQuery.Parse("PID: ۹۸۷۶۵"));

    [Fact]
    public void Range_accepts_local_digits_and_whitespace() =>
        Assert.Equal(new SmartSearchQuery.Range(8000, 8100, PortProtocol.Tcp), SmartSearchQuery.Parse("۸۰۰۰ - ۸۱۰۰"));

    [Theory]
    [InlineData("dotnet.exe")]
    [InlineData("My-App.Worker")]
    [InlineData("My Service.exe")]
    public void Process_name_is_preserved(string name) =>
        Assert.Equal(new SmartSearchQuery.Process(name), SmartSearchQuery.Parse(name));
}
