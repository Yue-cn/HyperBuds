using System.Runtime.InteropServices;

namespace HyperBuds.Core
{
    /// <summary>
    /// 经典蓝牙（BR/EDR）相关的 Win32 原生声明，集中放在一处便于核对结构体布局。
    /// </summary>
    internal static class NativeMethods
    {
        /// <summary>
        /// 打开无线电枚举句柄并返回第一个蓝牙适配器。
        /// </summary>
        /// <param name="p">无线电搜索参数，size 必须为结构体实际大小。</param>
        /// <param name="radio">接收适配器句柄。</param>
        /// <returns>非零枚举句柄；无适配器时为零。</returns>
        [DllImport("bthprops.cpl", SetLastError = true)]
        internal static extern IntPtr BluetoothFindFirstRadio(ref RadioParams p, out IntPtr radio);

        /// <summary>
        /// 关闭无线电枚举句柄。
        /// </summary>
        /// <param name="find">BluetoothFindFirstRadio 返回的枚举句柄。</param>
        /// <returns>true 表示关闭成功。</returns>
        [DllImport("bthprops.cpl", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool BluetoothFindRadioClose(IntPtr find);

        /// <summary>
        /// 读取适配器信息。
        /// </summary>
        /// <param name="radio">适配器句柄。</param>
        /// <param name="info">接收结果的适配器信息。</param>
        /// <returns>0 表示成功，其余为 Win32 错误码。</returns>
        [DllImport("bthprops.cpl", SetLastError = true)]
        internal static extern uint BluetoothGetRadioInfo(IntPtr radio, ref RadioInfo info);

        /// <summary>
        /// 打开设备枚举句柄并返回第一个匹配设备。
        /// </summary>
        /// <param name="p">搜索条件，size 必须等于结构体实际大小，否则返回 ERROR_WRITE_FAULT(1306)。</param>
        /// <param name="info">接收结果的设备信息，size 同理解释。</param>
        /// <returns>非零句柄表示成功，交由 BluetoothFindDeviceClose 关闭。</returns>
        [DllImport("bthprops.cpl", SetLastError = true)]
        internal static extern IntPtr BluetoothFindFirstDevice(ref SearchParams p, ref DeviceInfo info);

        /// <summary>
        /// 获取下一个匹配设备。
        /// </summary>
        /// <param name="find">设备枚举句柄。</param>
        /// <param name="info">接收结果的设备信息。</param>
        /// <returns>true 表示还有设备；false 表示枚举结束。</returns>
        [DllImport("bthprops.cpl", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool BluetoothFindNextDevice(IntPtr find, ref DeviceInfo info);

        /// <summary>
        /// 关闭设备枚举句柄。
        /// </summary>
        /// <param name="find">设备枚举句柄。</param>
        /// <returns>true 表示关闭成功。</returns>
        [DllImport("bthprops.cpl", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool BluetoothFindDeviceClose(IntPtr find);

        /// <summary>
        /// 关闭内核对象句柄，用于释放适配器句柄。
        /// </summary>
        /// <param name="handle">待关闭的句柄。</param>
        /// <returns>true 表示关闭成功。</returns>
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(IntPtr handle);

        /// <summary>
        /// 对已配对的设备发起认证（配对）。设备必须已存在于系统配对库中，
        /// 否则调用会返回 ERROR_NOT_FOUND。
        /// </summary>
        /// <param name="hRadio">适配器句柄；为 IntPtr.Zero 时由系统任选。</param>
        /// <param name="pDeviceInfo">设备信息，size 必须为结构体实际大小。</param>
        /// <param name="pAuthentication">配对参数，可为 IntPtr.Zero 使用默认。</param>
        /// <param name="pDeviceOut">接收认证后的设备信息，可为 IntPtr.Zero 表示不关心。</param>
        /// <returns>0 表示成功，其余为 Win32 错误码。</returns>
        [DllImport("bthprops.cpl", SetLastError = true)]
        internal static extern uint BluetoothAuthenticateDeviceEx(
            IntPtr hRadio,
            IntPtr pDeviceInfo,
            IntPtr pAuthentication,
            IntPtr pDeviceOut);

        // ---------------- Winsock（RFCOMM 套接字） ----------------

        /// <summary>
        /// 初始化 Winsock。Classic 蓝牙 RFCOMM 走 Socket，必须先调用本函数。
        /// </summary>
        /// <param name="version">请求的 Winsock 版本，0x202 表示 2.2。</param>
        /// <param name="data">接收 WSADATA 的缓冲区，本实现只关心返回码，用 512 字节承载。</param>
        /// <returns>0 表示成功，其余为 Winsock 错误码。</returns>
        [DllImport("ws2_32.dll")]
        internal static extern int WSAStartup(ushort version, byte[] data);

        /// <summary>
        /// 释放 Winsock 资源，与 WSAStartup 成对调用。
        /// </summary>
        /// <returns>0 表示成功。</returns>
        [DllImport("ws2_32.dll")]
        internal static extern int WSACleanup();

        /// <summary>
        /// 创建套接字。
        /// </summary>
        /// <param name="family">地址族，蓝牙为 AF_BTH(32)。</param>
        /// <param name="type">套接字类型，SOCK_STREAM(1) 对应 RFCOMM 的面向连接语义。</param>
        /// <param name="protocol">协议，BTHPROTO_RFCOMM(3)。</param>
        /// <returns>套接字句柄，失败时返回 INVALID_SOCKET(-1)。</returns>
        [DllImport("ws2_32.dll")]
        internal static extern IntPtr socket(int family, int type, int protocol);

        /// <summary>
        /// 连接到蓝牙设备。SOCKADDR_BTH 的布局 C# 无法用现成托管类型表达，
        /// 故直接用原生 connect 而不是 Socket.Connect(EndPoint)。
        /// </summary>
        /// <param name="s">套接字句柄。</param>
        /// <param name="address">蓝牙地址结构，port 为 0 时由 SDP 自动发现服务端口。</param>
        /// <param name="length">地址结构字节数。</param>
        /// <returns>0 表示成功，失败返回 SOCKET_ERROR(-1)。</returns>
        [DllImport("ws2_32.dll")]
        internal static extern int connect(IntPtr s, ref BthAddress address, int length);

        /// <summary>
        /// 从套接字接收数据。
        /// </summary>
        /// <param name="s">套接字句柄。</param>
        /// <param name="buffer">接收缓冲区。</param>
        /// <param name="length">缓冲区可用字节数。</param>
        /// <param name="flags">接收标志，常为 0。</param>
        /// <returns>实际接收字节数；0 表示对端已关闭；-1 表示失败。</returns>
        [DllImport("ws2_32.dll")]
        internal static extern int recv(IntPtr s, byte[] buffer, int length, int flags);

        /// <summary>
        /// 向套接字发送数据。
        /// </summary>
        /// <param name="s">套接字句柄。</param>
        /// <param name="buffer">待发送缓冲区。</param>
        /// <param name="length">待发送字节数。</param>
        /// <param name="flags">发送标志，常为 0。</param>
        /// <returns>实际发送字节数；-1 表示失败。</returns>
        [DllImport("ws2_32.dll")]
        internal static extern int send(IntPtr s, byte[] buffer, int length, int flags);

        /// <summary>
        /// 关闭套接字。
        /// </summary>
        /// <param name="s">套接字句柄。</param>
        /// <returns>0 表示成功。</returns>
        [DllImport("ws2_32.dll")]
        internal static extern int closesocket(IntPtr s);

        /// <summary>
        /// 设置套接字选项，用于配置收发超时。
        /// </summary>
        /// <param name="s">套接字句柄。</param>
        /// <param name="level">选项层级，SOL_SOCKET(0xFFFF)。</param>
        /// <param name="optName">选项名，SO_RCVTIMEO(0x1006) / SO_SNDTIMEO(0x1005)。</param>
        /// <param name="optValue">选项值缓冲区（超时为毫秒 DWORD）。</param>
        /// <param name="optLen">缓冲区字节数。</param>
        /// <returns>0 表示成功，-1 表示失败。</returns>
        [DllImport("ws2_32.dll")]
        internal static extern int setsockopt(IntPtr s, int level, int optName, byte[] optValue, int optLen);

        /// <summary>
        /// 获取最近一次 Winsock 调用的错误码。
        /// </summary>
        /// <returns>Winsock 错误码。</returns>
        [DllImport("ws2_32.dll")]
        internal static extern int WSAGetLastError();
    }

    /// <summary>
    /// 蓝牙套接字地址（SOCKADDR_BTH）。必须使用 Pack=1，否则 Guid 与 port 会因默认对齐而偏移。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct BthAddress
    {
        /// <summary>地址族，蓝牙固定为 AF_BTH(32)。</summary>
        public ushort family;

        /// <summary>目标设备蓝牙地址，仅低 6 字节有效。</summary>
        public ulong address;

        /// <summary>目标服务 UUID；Guid 全零时需依靠 port 指定端口。</summary>
        public Guid service;

        /// <summary>RFCOMM 端口号，0 表示交给 SDP 自动发现。</summary>
        public uint port;
    }

    /// <summary>
    /// 无线电搜索参数（BLUETOOTH_FIND_RADIO_PARAMS）。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct RadioParams
    {
        /// <summary>结构体大小（字节）。</summary>
        public uint size;
    }

    /// <summary>
    /// 蓝牙适配器信息（BLUETOOTH_RADIO_INFO）。字段顺序与原生定义严格一致。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct RadioInfo
    {
        /// <summary>结构体大小（字节）。</summary>
        public uint size;

        /// <summary>适配器蓝牙地址，仅低 6 字节有效。</summary>
        public ulong address;

        /// <summary>适配器名称，最多 248 个字符（含终止符）。</summary>
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
        public string name;

        /// <summary>适配器设备类别（CoD）。</summary>
        public uint deviceClass;

        /// <summary>蓝牙规格子版本号。</summary>
        public ushort subversion;

        /// <summary>芯片厂商标识。</summary>
        public ushort manufacturer;
    }

    /// <summary>
    /// 设备搜索条件（BLUETOOTH_DEVICE_SEARCH_PARAMS）。字段顺序与布局必须与原生一致，
    /// 末尾的 usDeviceTypeFilter 未声明——bthprops 只校验 size，与既有实现保持同一布局。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SearchParams
    {
        /// <summary>结构体大小（字节），必须由调用方填充。</summary>
        public uint size;

        /// <summary>是否返回已认证（配对）的设备，非 0 表示是。</summary>
        public int authenticated;

        /// <summary>是否返回已记住的设备，非 0 表示是。</summary>
        public int remembered;

        /// <summary>是否返回未知状态的设备，非 0 表示是。</summary>
        public int unknown;

        /// <summary>是否返回当前已连接的设备，非 0 表示是。</summary>
        public int connected;

        /// <summary>是否发起 inquiry 扫描新设备，非 0 表示是。</summary>
        public int inquiry;

        /// <summary>inquiry 超时倍率，仅在 inquiry 非 0 时有效。</summary>
        public byte timeout;

        /// <summary>绑定的适配器句柄。</summary>
        public IntPtr radio;
    }

    /// <summary>
    /// 设备信息（BLUETOOTH_DEVICE_INFO）。字段顺序为 connected → remembered → authenticated，与原生一致。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct DeviceInfo
    {
        /// <summary>结构体大小（字节）。</summary>
        public uint size;

        /// <summary>蓝牙 MAC 地址，仅低 6 字节有效。</summary>
        public ulong address;

        /// <summary>设备类别（Class of Device）。</summary>
        public uint deviceClass;

        /// <summary>当前是否已连接，非 0 表示是。</summary>
        public int connected;

        /// <summary>是否已被系统记住，非 0 表示是。</summary>
        public int remembered;

        /// <summary>是否已认证（配对），非 0 表示是。</summary>
        public int authenticated;

        /// <summary>上次被发现的时刻（FILETIME 字节缓冲）。</summary>
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] seen;

        /// <summary>上次被使用的时刻（FILETIME 字节缓冲）。</summary>
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] used;

        /// <summary>设备友好名称，最多 248 个字符（含终止符）。</summary>
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
        public string name;
    }
}
