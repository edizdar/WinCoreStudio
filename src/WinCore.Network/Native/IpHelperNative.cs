using System.Net;
using System.Runtime.InteropServices;

namespace WinCore.Network.Native;

public sealed record RawSocketEntry(
    string Protocol,
    string LocalIp,
    int LocalPort,
    string RemoteIp,
    int RemotePort,
    string State,
    int Pid);

public static class IpHelperNative
{
    private const int AfInet = 2;
    private const int AfInet6 = 23;
    private const int TcpTableOwnerPidAll = 5;
    private const int UdpTableOwnerPid = 1;
    private const uint MibTcpStateDeleteTcb = 12;
    private const int ErrorInsufficientBuffer = 122;
    private const int MaxTableRetries = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRowOwnerPid
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcp6RowOwnerPid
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
    private struct MibUdpRowOwnerPid
    {
        public uint LocalAddr;
        public uint LocalPort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MibUdp6RowOwnerPid
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] LocalAddr;
        public uint LocalScopeId;
        public uint LocalPort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRow
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MibIpNetRow
    {
        public uint Index;
        public uint PhysAddrLen;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
        public byte[] PhysAddr;
        public uint Addr;
        public uint Type;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable, ref int pdwSize, bool bOrder, int ulAf, int tableClass, uint reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedUdpTable(
        IntPtr pUdpTable, ref int pdwSize, bool bOrder, int ulAf, int tableClass, uint reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint SetTcpEntry(ref MibTcpRow pTcpRow);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int SendARP(uint destIp, uint srcIp, byte[] macAddr, ref uint phyAddrLen);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern int GetIpNetTable(IntPtr pIpNetTable, ref int pdwSize, bool bOrder);

    public static List<RawSocketEntry> GetAllConnections()
    {
        var result = new List<RawSocketEntry>(256);
        ReadTcpV4(result);
        ReadTcpV6(result);
        ReadUdpV4(result);
        ReadUdpV6(result);
        return result;
    }

    public static (bool Success, string Message) KillTcpConnection(
        string localIp, int localPort, string remoteIp, int remotePort)
    {
        if (!IPAddress.TryParse(localIp, out var lAddr) || lAddr.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
            !IPAddress.TryParse(remoteIp, out var rAddr) || rAddr.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return (false, "Only IPv4 TCP connections can be terminated.");
        }

        var row = new MibTcpRow
        {
            State = MibTcpStateDeleteTcb,
            LocalAddr = BitConverter.ToUInt32(lAddr.GetAddressBytes(), 0),
            LocalPort = ToNetworkPort(localPort),
            RemoteAddr = BitConverter.ToUInt32(rAddr.GetAddressBytes(), 0),
            RemotePort = ToNetworkPort(remotePort)
        };

        uint rc = SetTcpEntry(ref row);
        return rc switch
        {
            0 => (true, "Connection terminated."),
            5 => (false, "Access denied (Administrator privileges required)."),
            317 => (true, "Connection already closed."),
            _ => (false, $"SetTcpEntry failed with error code {rc}.")
        };
    }

    public static string? ResolveMacViaSendArp(string ipv4)
    {
        if (!IPAddress.TryParse(ipv4, out var addr) || addr.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            return null;

        uint dest = BitConverter.ToUInt32(addr.GetAddressBytes(), 0);
        byte[] mac = new byte[8];
        uint len = (uint)mac.Length;
        if (SendARP(dest, 0, mac, ref len) == 0 && len == 6)
        {
            var formatted = string.Join(":", mac.Take(6).Select(b => b.ToString("X2")));
            if (formatted != "00:00:00:00:00:00" && formatted != "FF:FF:FF:FF:FF:FF")
                return formatted;
        }
        return null;
    }

    public static Dictionary<string, string> GetArpTable()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int size = 0;
        GetIpNetTable(IntPtr.Zero, ref size, false);
        if (size <= 0) return map;

        for (int attempt = 0; attempt < MaxTableRetries; attempt++)
        {
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                int rc = GetIpNetTable(buf, ref size, false);
                if (rc == ErrorInsufficientBuffer && size > 0)
                    continue;
                if (rc != 0 || size < 4)
                    return map;

                int count = Marshal.ReadInt32(buf);
                int rowSize = Marshal.SizeOf<MibIpNetRow>();
                if (count < 0 || 4L + (long)count * rowSize > size)
                    return map;

                IntPtr ptr = IntPtr.Add(buf, 4);
                for (int i = 0; i < count; i++)
                {
                    var row = Marshal.PtrToStructure<MibIpNetRow>(ptr);
                    ptr = IntPtr.Add(ptr, rowSize);

                    // Type 3 = Dynamic, 4 = Static
                    if (row.PhysAddrLen != 6 || row.Type is not (3 or 4)) continue;
                    var ip = new IPAddress(BitConverter.GetBytes(row.Addr)).ToString();
                    if (ip.StartsWith("224.") || ip.StartsWith("239.") || ip == "255.255.255.255") continue;

                    var mac = string.Join(":", row.PhysAddr.Take(6).Select(b => b.ToString("X2")));
                    if (mac != "00:00:00:00:00:00" && mac != "FF:FF:FF:FF:FF:FF")
                        map[ip] = mac;
                }
                return map;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        return map;
    }

    private static void ReadTcpV4(List<RawSocketEntry> list)
    {
        int size = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref size, false, AfInet, TcpTableOwnerPidAll, 0);
        if (size <= 0) return;

        for (int attempt = 0; attempt < MaxTableRetries; attempt++)
        {
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                uint rc = GetExtendedTcpTable(buf, ref size, false, AfInet, TcpTableOwnerPidAll, 0);
                if (rc == ErrorInsufficientBuffer && size > 0)
                    continue;
                if (rc != 0 || size < 4) return;

                int count = Marshal.ReadInt32(buf);
                int rowSize = Marshal.SizeOf<MibTcpRowOwnerPid>();
                if (count < 0 || 4L + (long)count * rowSize > size) return;

                IntPtr ptr = IntPtr.Add(buf, 4);
                for (int i = 0; i < count; i++)
                {
                    var row = Marshal.PtrToStructure<MibTcpRowOwnerPid>(ptr);
                    ptr = IntPtr.Add(ptr, rowSize);
                    list.Add(new RawSocketEntry(
                        "TCP",
                        new IPAddress(BitConverter.GetBytes(row.LocalAddr)).ToString(),
                        FromNetworkPort(row.LocalPort),
                        new IPAddress(BitConverter.GetBytes(row.RemoteAddr)).ToString(),
                        row.State == 2 ? 0 : FromNetworkPort(row.RemotePort),
                        MapTcpState(row.State),
                        (int)row.OwningPid));
                }
                return;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
    }

    private static void ReadTcpV6(List<RawSocketEntry> list)
    {
        int size = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref size, false, AfInet6, TcpTableOwnerPidAll, 0);
        if (size <= 0) return;

        for (int attempt = 0; attempt < MaxTableRetries; attempt++)
        {
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                uint rc = GetExtendedTcpTable(buf, ref size, false, AfInet6, TcpTableOwnerPidAll, 0);
                if (rc == ErrorInsufficientBuffer && size > 0)
                    continue;
                if (rc != 0 || size < 4) return;

                int count = Marshal.ReadInt32(buf);
                int rowSize = Marshal.SizeOf<MibTcp6RowOwnerPid>();
                if (count < 0 || 4L + (long)count * rowSize > size) return;

                IntPtr ptr = IntPtr.Add(buf, 4);
                for (int i = 0; i < count; i++)
                {
                    var row = Marshal.PtrToStructure<MibTcp6RowOwnerPid>(ptr);
                    ptr = IntPtr.Add(ptr, rowSize);
                    list.Add(new RawSocketEntry(
                        "TCP",
                        FormatIpv6(row.LocalAddr, row.LocalScopeId),
                        FromNetworkPort(row.LocalPort),
                        FormatIpv6(row.RemoteAddr, row.RemoteScopeId),
                        row.State == 2 ? 0 : FromNetworkPort(row.RemotePort),
                        MapTcpState(row.State),
                        (int)row.OwningPid));
                }
                return;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
    }

    private static void ReadUdpV4(List<RawSocketEntry> list)
    {
        int size = 0;
        GetExtendedUdpTable(IntPtr.Zero, ref size, false, AfInet, UdpTableOwnerPid, 0);
        if (size <= 0) return;

        for (int attempt = 0; attempt < MaxTableRetries; attempt++)
        {
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                uint rc = GetExtendedUdpTable(buf, ref size, false, AfInet, UdpTableOwnerPid, 0);
                if (rc == ErrorInsufficientBuffer && size > 0)
                    continue;
                if (rc != 0 || size < 4) return;

                int count = Marshal.ReadInt32(buf);
                int rowSize = Marshal.SizeOf<MibUdpRowOwnerPid>();
                if (count < 0 || 4L + (long)count * rowSize > size) return;

                IntPtr ptr = IntPtr.Add(buf, 4);
                for (int i = 0; i < count; i++)
                {
                    var row = Marshal.PtrToStructure<MibUdpRowOwnerPid>(ptr);
                    ptr = IntPtr.Add(ptr, rowSize);
                    list.Add(new RawSocketEntry(
                        "UDP",
                        new IPAddress(BitConverter.GetBytes(row.LocalAddr)).ToString(),
                        FromNetworkPort(row.LocalPort),
                        string.Empty,
                        0,
                        "LISTEN",
                        (int)row.OwningPid));
                }
                return;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
    }

    private static void ReadUdpV6(List<RawSocketEntry> list)
    {
        int size = 0;
        GetExtendedUdpTable(IntPtr.Zero, ref size, false, AfInet6, UdpTableOwnerPid, 0);
        if (size <= 0) return;

        for (int attempt = 0; attempt < MaxTableRetries; attempt++)
        {
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                uint rc = GetExtendedUdpTable(buf, ref size, false, AfInet6, UdpTableOwnerPid, 0);
                if (rc == ErrorInsufficientBuffer && size > 0)
                    continue;
                if (rc != 0 || size < 4) return;

                int count = Marshal.ReadInt32(buf);
                int rowSize = Marshal.SizeOf<MibUdp6RowOwnerPid>();
                if (count < 0 || 4L + (long)count * rowSize > size) return;

                IntPtr ptr = IntPtr.Add(buf, 4);
                for (int i = 0; i < count; i++)
                {
                    var row = Marshal.PtrToStructure<MibUdp6RowOwnerPid>(ptr);
                    ptr = IntPtr.Add(ptr, rowSize);
                    list.Add(new RawSocketEntry(
                        "UDP",
                        FormatIpv6(row.LocalAddr, row.LocalScopeId),
                        FromNetworkPort(row.LocalPort),
                        string.Empty,
                        0,
                        "LISTEN",
                        (int)row.OwningPid));
                }
                return;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
    }

    private static string FormatIpv6(byte[] addrBytes, uint scopeId)
    {
        var ip = new IPAddress(addrBytes);
        if (scopeId != 0 && ip.IsIPv6LinkLocal)
            return new IPAddress(addrBytes, scopeId).ToString();
        return ip.ToString();
    }

    private static int FromNetworkPort(uint port) =>
        (int)(((port & 0xFF) << 8) | ((port & 0xFF00) >> 8));

    private static uint ToNetworkPort(int port) =>
        (uint)(((port & 0xFF) << 8) | ((port & 0xFF00) >> 8));

    private static string MapTcpState(uint state) => state switch
    {
        1 => "CLOSED",
        2 => "LISTEN",
        3 => "SYN_SENT",
        4 => "SYN_RECV",
        5 => "ESTABLISHED",
        6 => "FIN_WAIT1",
        7 => "FIN_WAIT2",
        8 => "CLOSE_WAIT",
        9 => "CLOSING",
        10 => "LAST_ACK",
        11 => "TIME_WAIT",
        12 => "DELETE_TCB",
        _ => "UNKNOWN"
    };
}
