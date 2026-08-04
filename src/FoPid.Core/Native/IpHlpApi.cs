using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;
using FoPid.Core.Model;

namespace FoPid.Core.Native;

internal static class IpHlpApi
{
    internal const int AF_INET = 2;
    internal const int AF_INET6 = 23;
    internal const int TCP_TABLE_OWNER_PID_ALL = 5;
    internal const int UDP_TABLE_OWNER_PID = 1;
    internal const uint NO_ERROR = 0;
    internal const uint ERROR_INSUFFICIENT_BUFFER = 122;

    [DllImport("iphlpapi.dll", SetLastError = true)]
    internal static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable, ref int pdwSize, bool bOrder,
        int ulAf, int tableClass, uint reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    internal static extern uint GetExtendedUdpTable(
        IntPtr pUdpTable, ref int pdwSize, bool bOrder,
        int ulAf, int tableClass, uint reserved);

    internal static int DecodePort(uint raw) =>
        (int)(((raw & 0x00FFu) << 8) | ((raw & 0xFF00u) >> 8));

    internal static IReadOnlyList<SocketOwner> GetAllSocketOwners()
    {
        var results = new List<SocketOwner>();
        results.AddRange(EnumerateTcpV4());
        results.AddRange(EnumerateTcpV6());
        results.AddRange(EnumerateUdpV4());
        results.AddRange(EnumerateUdpV6());
        return results;
    }

    private static IEnumerable<SocketOwner> EnumerateTcpV4()
    {
        foreach (var row in EnumerateTable<MIB_TCPROW_OWNER_PID>(
                     AF_INET, TCP_TABLE_OWNER_PID_ALL, GetExtendedTcpTable))
        {
            var localAddress = DecodeIPv4(row.LocalAddr);
            var remoteAddress = row.RemoteAddr == 0 ? null : DecodeIPv4(row.RemoteAddr).ToString();
            var remotePort = row.RemoteAddr == 0 ? 0 : DecodePort(row.RemotePort);

            yield return new SocketOwner(
                PortProtocol.Tcp,
                localAddress.ToString(),
                DecodePort(row.LocalPort),
                remoteAddress,
                remotePort,
                MapTcpState(row.State),
                (int)row.OwningPid,
                false);
        }
    }

    private static IEnumerable<SocketOwner> EnumerateTcpV6()
    {
        foreach (var row in EnumerateTable<MIB_TCP6ROW_OWNER_PID>(
                     AF_INET6, TCP_TABLE_OWNER_PID_ALL, GetExtendedTcpTable))
        {
            var localAddress = DecodeIPv6(row.LocalAddr, row.LocalScopeId);
            var remoteBytes = row.RemoteAddr ?? Array.Empty<byte>();
            var hasRemote = remoteBytes.Length > 0 && !IsAllZero(remoteBytes);
            var remoteAddress = hasRemote ? DecodeIPv6(remoteBytes, row.RemoteScopeId).ToString() : null;
            var remotePort = hasRemote ? DecodePort(row.RemotePort) : 0;

            yield return new SocketOwner(
                PortProtocol.Tcp,
                localAddress.ToString(),
                DecodePort(row.LocalPort),
                remoteAddress,
                remotePort,
                MapTcpState(row.State),
                (int)row.OwningPid,
                true);
        }
    }

    private static IEnumerable<SocketOwner> EnumerateUdpV4()
    {
        foreach (var row in EnumerateTable<MIB_UDPROW_OWNER_PID>(
                     AF_INET, UDP_TABLE_OWNER_PID, GetExtendedUdpTable))
        {
            yield return new SocketOwner(
                PortProtocol.Udp,
                DecodeIPv4(row.LocalAddr).ToString(),
                DecodePort(row.LocalPort),
                null,
                0,
                TcpConnState.Listen,
                (int)row.OwningPid,
                false);
        }
    }

    private static IEnumerable<SocketOwner> EnumerateUdpV6()
    {
        foreach (var row in EnumerateTable<MIB_UDP6ROW_OWNER_PID>(
                     AF_INET6, UDP_TABLE_OWNER_PID, GetExtendedUdpTable))
        {
            yield return new SocketOwner(
                PortProtocol.Udp,
                DecodeIPv6(row.LocalAddr, row.LocalScopeId).ToString(),
                DecodePort(row.LocalPort),
                null,
                0,
                TcpConnState.Listen,
                (int)row.OwningPid,
                true);
        }
    }

    private static IEnumerable<T> EnumerateTable<T>(
        int addressFamily,
        int tableClass,
        TableQuery query)
        where T : struct
    {
        var results = new List<T>();
        const int maxAttempts = 5;

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            var size = 0;
            var rc = query(IntPtr.Zero, ref size, true, addressFamily, tableClass, 0);
            if (rc != ERROR_INSUFFICIENT_BUFFER && rc != NO_ERROR)
                throw new Win32Exception((int)rc);

            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                rc = query(buffer, ref size, true, addressFamily, tableClass, 0);
                if (rc == ERROR_INSUFFICIENT_BUFFER)
                    continue;

                if (rc != NO_ERROR)
                    throw new Win32Exception((int)rc);

                var count = Marshal.ReadInt32(buffer);
                var row = IntPtr.Add(buffer, 4);
                var stride = Marshal.SizeOf<T>();

                for (var i = 0; i < count; i++, row = IntPtr.Add(row, stride))
                    results.Add(Marshal.PtrToStructure<T>(row)!);

                return results;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        throw new Win32Exception((int)ERROR_INSUFFICIENT_BUFFER);
    }

    private static IPAddress DecodeIPv4(uint localAddr) =>
        new(BitConverter.GetBytes(localAddr));

    private static IPAddress DecodeIPv6(byte[] localAddrBytes, uint scopeId) =>
        new(localAddrBytes, scopeId);

    private static TcpConnState MapTcpState(uint state) =>
        Enum.IsDefined(typeof(TcpConnState), (int)state)
            ? (TcpConnState)state
            : TcpConnState.Unknown;

    private static bool IsAllZero(byte[] bytes)
    {
        foreach (var b in bytes)
        {
            if (b != 0)
                return false;
        }

        return true;
    }

    private delegate uint TableQuery(
        IntPtr table, ref int size, bool order, int addressFamily, int tableClass, uint reserved);
}
