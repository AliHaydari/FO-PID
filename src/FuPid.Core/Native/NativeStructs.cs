using System.Runtime.InteropServices;

namespace FuPid.Core.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct MIB_TCPROW_OWNER_PID
{
    public uint State;
    public uint LocalAddr;
    public uint LocalPort;
    public uint RemoteAddr;
    public uint RemotePort;
    public uint OwningPid;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MIB_TCP6ROW_OWNER_PID
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
    public byte[] LocalAddr;

    public uint LocalScopeId;
    public uint LocalPort;

    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
    public byte[] RemoteAddr;

    public uint RemoteScopeId;
    public uint RemotePort;
    public uint State;
    public uint OwningPid;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MIB_UDPROW_OWNER_PID
{
    public uint LocalAddr;
    public uint LocalPort;
    public uint OwningPid;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MIB_UDP6ROW_OWNER_PID
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
    public byte[] LocalAddr;

    public uint LocalScopeId;
    public uint LocalPort;
    public uint OwningPid;
}
