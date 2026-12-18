using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace RealmeBudsPortable
{
    public sealed class BtDeviceInfo
    {
        public ulong Address { get; set; }
        public string Name { get; set; }
        public bool Connected { get; set; }
        public bool HasVendorUuid { get; set; }
        public bool IsLikelyRealmeOrOppo { get; set; }

        public string AddressString
        {
            get
            {
                byte[] b = BitConverter.GetBytes(Address);
                return string.Format("{0:X2}:{1:X2}:{2:X2}:{3:X2}:{4:X2}:{5:X2}", b[5], b[4], b[3], b[2], b[1], b[0]);
            }
        }

        public override string ToString()
        {
            string tag = Connected ? "Connected" : "Paired";
            return string.Format("{0} [{1}] ({2})", string.IsNullOrWhiteSpace(Name) ? "Unknown Device" : Name, AddressString, tag);
        }
    }

    public sealed class RfcommLink : IDisposable
    {
        private IntPtr _socket;
        private readonly object _closeLock = new object();
        private bool _disposed;

        public RfcommLink(IntPtr socket)
        {
            _socket = socket;
        }

        public bool IsOpen
        {
            get { lock (_closeLock) { return !_disposed && _socket != BluetoothTransport.INVALID_SOCKET; } }
        }

        /// <summary>
        /// Returns bytes read (>0), 0 on timeout, or -1 if closed/error (with error message).
        /// </summary>
        public int Read(byte[] buffer, out string error)
        {
            error = null;
            IntPtr s;
            lock (_closeLock)
            {
                if (_disposed || _socket == BluetoothTransport.INVALID_SOCKET)
                {
                    error = "Socket closed";
                    return -1;
                }
                s = _socket;
            }

            int n = BluetoothTransport.recv(s, buffer, buffer.Length, 0);
            if (n > 0) return n;
            if (n == 0)
            {
                error = "Connection closed by earbuds";
                return -1;
            }
            int wsa = BluetoothTransport.WSAGetLastError();
            if (wsa == BluetoothTransport.WSAETIMEDOUT) return 0;
            error = "recv failed (WSA " + wsa + ")";
            return -1;
        }

        public bool Write(byte[] data, out string error)
        {
            error = null;
            IntPtr s;
            lock (_closeLock)
            {
                if (_disposed || _socket == BluetoothTransport.INVALID_SOCKET)
                {
                    error = "Socket closed";
                    return false;
                }
                s = _socket;
            }

            int offset = 0;
            while (offset < data.Length)
            {
                byte[] slice = offset == 0 ? data : SubArray(data, offset);
                int n = BluetoothTransport.send(s, slice, slice.Length, 0);
                if (n <= 0)
                {
                    int wsa = BluetoothTransport.WSAGetLastError();
                    error = "send failed (WSA " + wsa + ")";
                    return false;
                }
                offset += n;
            }
            return true;
        }

        private static byte[] SubArray(byte[] src, int offset)
        {
            byte[] dst = new byte[src.Length - offset];
            Buffer.BlockCopy(src, offset, dst, 0, dst.Length);
            return dst;
        }

        public void Dispose()
        {
            lock (_closeLock)
            {
                if (_disposed) return;
                _disposed = true;
                if (_socket != BluetoothTransport.INVALID_SOCKET)
                {
                    BluetoothTransport.closesocket(_socket);
                    _socket = BluetoothTransport.INVALID_SOCKET;
                }
            }
        }
    }

    public static class BluetoothTransport
    {
        public static readonly Guid OppoVendorUuid1 = new Guid("0000079A-D102-11E1-9B23-00025B00A5A5");
        public static readonly Guid OppoVendorUuid2 = new Guid("00001107-D102-11E1-9B23-00025B00A5A5");
        public static readonly Guid PlainSppUuid = new Guid("00001101-0000-1000-8000-00805F9B34FB");
        private static readonly Guid A2dpSinkUuid = new Guid("0000110B-0000-1000-8000-00805F9B34FB");
        private static readonly Guid HfpUuid = new Guid("0000111E-0000-1000-8000-00805F9B34FB");

        private const int AF_BTH = 32;
        private const int SOCK_STREAM = 1;
        private const int BTHPROTO_RFCOMM = 3;
        private const int SOL_SOCKET = 0xFFFF;
        private const int SO_RCVTIMEO = 0x1006;
        private const int SO_SNDTIMEO = 0x1005;
        public const int WSAETIMEDOUT = 10060;
        private const int WSAEADDRNOTAVAIL = 10049;
        private const uint BLUETOOTH_SERVICE_ENABLE = 0x01;

        public static readonly IntPtr INVALID_SOCKET = new IntPtr(-1);

        private static bool _wsaInitialized;
        private static readonly object _wsaLock = new object();

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct SOCKADDR_BTH
        {
            public ushort addressFamily;
            public ulong btAddr;
            public Guid serviceClassId;
            public uint port;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WSADATA
        {
            public ushort wVersion;
            public ushort wHighVersion;
            public ushort iMaxSockets;
            public ushort iMaxUdpDg;
            public IntPtr lpVendorInfo;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
            public string szDescription;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 129)]
            public string szSystemStatus;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BLUETOOTH_DEVICE_SEARCH_PARAMS
        {
            public uint dwSize;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fReturnAuthenticated;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fReturnRemembered;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fReturnUnknown;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fReturnConnected;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fIssueInquiry;
            public byte cTimeoutMultiplier;
            public IntPtr hRadio;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEMTIME
        {
            public ushort wYear, wMonth, wDayOfWeek, wDay, wHour, wMinute, wSecond, wMilliseconds;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct BLUETOOTH_DEVICE_INFO
        {
            public uint dwSize;
            public ulong Address;
            public uint ulClassofDevice;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fConnected;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fRemembered;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fAuthenticated;
            public SYSTEMTIME stLastSeen;
            public SYSTEMTIME stLastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string szName;
        }

        [DllImport("ws2_32.dll")]
        private static extern int WSAStartup(ushort wVersionRequested, out WSADATA lpWSAData);

        [DllImport("ws2_32.dll")]
        private static extern IntPtr socket(int af, int type, int protocol);

        [DllImport("ws2_32.dll")]
        private static extern int connect(IntPtr s, ref SOCKADDR_BTH name, int namelen);

        [DllImport("ws2_32.dll")]
        public static extern int recv(IntPtr s, [Out] byte[] buf, int len, int flags);

        [DllImport("ws2_32.dll")]
        public static extern int send(IntPtr s, [In] byte[] buf, int len, int flags);

        [DllImport("ws2_32.dll")]
        public static extern int closesocket(IntPtr s);

        [DllImport("ws2_32.dll")]
        public static extern int WSAGetLastError();

        [DllImport("ws2_32.dll")]
        private static extern int setsockopt(IntPtr s, int level, int optname, ref int optval, int optlen);

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)]
        private static extern IntPtr BluetoothFindFirstDevice(ref BLUETOOTH_DEVICE_SEARCH_PARAMS pbtsp, ref BLUETOOTH_DEVICE_INFO pbtdi);

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindNextDevice(IntPtr hFind, ref BLUETOOTH_DEVICE_INFO pbtdi);

        [DllImport("bthprops.cpl")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindDeviceClose(IntPtr hFind);

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)]
        private static extern uint BluetoothEnumerateInstalledServices(
            IntPtr hRadio,
            ref BLUETOOTH_DEVICE_INFO pbtdi,
            ref uint pcServiceInout,
            [Out] Guid[] pGuidServices);

        [DllImport("bthprops.cpl")]
        private static extern uint BluetoothSetServiceState(
            IntPtr hRadio,
            ref BLUETOOTH_DEVICE_INFO pbtdi,
            ref Guid pGuidService,
            uint dwServiceFlags);

        private static void EnsureWsa()
        {
            lock (_wsaLock)
            {
                if (_wsaInitialized) return;
                WSADATA data;
                WSAStartup(0x0202, out data);
                _wsaInitialized = true;
            }
        }

        public static List<BtDeviceInfo> GetPairedDevices()
        {
            var list = new List<BtDeviceInfo>();
            var search = new BLUETOOTH_DEVICE_SEARCH_PARAMS
            {
                dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_SEARCH_PARAMS)),
                fReturnAuthenticated = true,
                fReturnRemembered = true,
                fReturnConnected = true,
                fReturnUnknown = false,
                fIssueInquiry = false,
                cTimeoutMultiplier = 0,
                hRadio = IntPtr.Zero
            };

            var info = new BLUETOOTH_DEVICE_INFO
            {
                dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO))
            };

            IntPtr hFind = BluetoothFindFirstDevice(ref search, ref info);
            if (hFind == IntPtr.Zero) return list;

            try
            {
                do
                {
                    bool hasVendor = false;
                    Guid[] guids = new Guid[32];
                    uint count = (uint)guids.Length;
                    if (BluetoothEnumerateInstalledServices(IntPtr.Zero, ref info, ref count, guids) == 0)
                    {
                        int n = (int)Math.Min(count, (uint)guids.Length);
                        for (int i = 0; i < n; i++)
                        {
                            if (guids[i] == OppoVendorUuid1 || guids[i] == OppoVendorUuid2)
                            {
                                hasVendor = true;
                                break;
                            }
                        }
                    }

                    string name = info.szName ?? string.Empty;
                    string lower = name.ToLowerInvariant();
                    bool likely = hasVendor
                        || ModelCatalog.Find(null, name) != null
                        || lower.Contains("realme")
                        || lower.Contains("dizo")
                        || lower.Contains("oppo")
                        || lower.Contains("enco")
                        || lower.Contains("oneplus")
                        || lower.Contains("nord")
                        || lower.Contains("bullets")
                        || lower.Contains("techlife")
                        || lower.Contains("buds");

                    list.Add(new BtDeviceInfo
                    {
                        Address = info.Address,
                        Name = name,
                        Connected = info.fConnected,
                        HasVendorUuid = hasVendor,
                        IsLikelyRealmeOrOppo = likely
                    });
                }
                while (BluetoothFindNextDevice(hFind, ref info));
            }
            finally
            {
                BluetoothFindDeviceClose(hFind);
            }

            list.Sort((a, b) =>
            {
                int scoreA = (a.Connected ? 4 : 0) + (a.HasVendorUuid ? 2 : 0) + (a.IsLikelyRealmeOrOppo ? 1 : 0);
                int scoreB = (b.Connected ? 4 : 0) + (b.HasVendorUuid ? 2 : 0) + (b.IsLikelyRealmeOrOppo ? 1 : 0);
                int cmp = scoreB.CompareTo(scoreA);
                return cmp != 0 ? cmp : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            return list;
        }

        public static void BringUpAudio(ulong addr)
        {
            var info = new BLUETOOTH_DEVICE_INFO
            {
                dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO)),
                Address = addr
            };
            Guid a2dp = A2dpSinkUuid;
            Guid hfp = HfpUuid;
            try { BluetoothSetServiceState(IntPtr.Zero, ref info, ref a2dp, BLUETOOTH_SERVICE_ENABLE); } catch { }
            try { BluetoothSetServiceState(IntPtr.Zero, ref info, ref hfp, BLUETOOTH_SERVICE_ENABLE); } catch { }
        }

        public static RfcommLink ConnectOppo(ulong addr, out string usedService, out string error)
        {
            EnsureWsa();
            usedService = null;
            error = null;

            Guid[] primary = new[] { OppoVendorUuid1, OppoVendorUuid2 };
            bool offered = false;
            string lastErr = string.Empty;

            foreach (Guid uuid in primary)
            {
                int wsa;
                string err;
                RfcommLink link = ConnectUuid(addr, uuid, out wsa, out err);
                if (link != null)
                {
                    usedService = uuid == OppoVendorUuid1 ? "079A" : "1107";
                    return link;
                }
                if (wsa != WSAEADDRNOTAVAIL) offered = true;
                lastErr = err;
            }

            if (offered)
            {
                error = lastErr;
                return null;
            }

            int sppWsa;
            string sppErr;
            RfcommLink spp = ConnectUuid(addr, PlainSppUuid, out sppWsa, out sppErr);
            if (spp != null)
            {
                usedService = "1101 (SPP)";
                return spp;
            }
            error = sppWsa == WSAEADDRNOTAVAIL
                ? "Device does not advertise realme/OPPO/OnePlus control service (WSA 10049)"
                : sppErr;
            return null;
        }

        private static RfcommLink ConnectUuid(ulong addr, Guid uuid, out int wsaCode, out string error)
        {
            wsaCode = 0;
            error = null;

            IntPtr s = socket(AF_BTH, SOCK_STREAM, BTHPROTO_RFCOMM);
            if (s == INVALID_SOCKET)
            {
                wsaCode = WSAGetLastError();
                error = "socket failed (WSA " + wsaCode + ")";
                return null;
            }

            var sa = new SOCKADDR_BTH
            {
                addressFamily = AF_BTH,
                btAddr = addr,
                serviceClassId = uuid,
                port = 0
            };

            int saLen = Marshal.SizeOf(typeof(SOCKADDR_BTH));
            if (connect(s, ref sa, saLen) != 0)
            {
                wsaCode = WSAGetLastError();
                closesocket(s);
                error = string.Format("connect {0} failed (WSA {1}: {2})",
                    uuid.ToString().Substring(4, 4).ToUpperInvariant(),
                    wsaCode,
                    DescribeWsa(wsaCode));
                return null;
            }

            int rcvTimeoutMs = 100;
            int sndTimeoutMs = 2000;
            setsockopt(s, SOL_SOCKET, SO_RCVTIMEO, ref rcvTimeoutMs, 4);
            setsockopt(s, SOL_SOCKET, SO_SNDTIMEO, ref sndTimeoutMs, 4);
            return new RfcommLink(s);
        }

        private static string DescribeWsa(int code)
        {
            switch (code)
            {
                case 10049: return "service UUID not advertised";
                case 10060: return "timed out (earbuds out of range or asleep)";
                case 10061: return "connection refused";
                case 10064: return "host down / earbuds not connected";
                case 10051: return "Bluetooth radio unreachable";
                default: return "Winsock error";
            }
        }
    }
}
