using FuPid.Core.Native;
using Xunit;

namespace FuPid.Core.Tests.Native;

public sealed class DecodePortTests
{
    public static TheoryData<int> RoundTripPorts => new()
    {
        1, 80, 443, 8080, 8283, 10305, 49152, 65535
    };

    [Theory]
    [MemberData(nameof(RoundTripPorts))]
    public void DecodePort_round_trip_returns_original_port(int port)
    {
        var raw = BitConverter.ToUInt16(BigEndianBytes(port));
        Assert.Equal(port, IpHlpApi.DecodePort(raw));
    }

    [Fact]
    public void DecodePort_naive_no_swap_fails_for_8283()
    {
        const int port = 8283;
        var raw = BitConverter.ToUInt16(BigEndianBytes(port));

        var decoded = IpHlpApi.DecodePort(raw);
        var naive = (int)raw;

        Assert.Equal(port, decoded);
        Assert.NotEqual(port, naive);
        Assert.Equal(23328, naive);
    }

    private static byte[] BigEndianBytes(int port)
    {
        return
        [
            (byte)((port >> 8) & 0xFF),
            (byte)(port & 0xFF)
        ];
    }
}
