using System.Runtime.InteropServices;

namespace HyperBuds.Core.Bluetooth
{
    /// <summary>
    /// 经典蓝牙 RFCOMM 套接字句柄封装：负责 Winsock 初始化、套接字创建、连接、收发、超时设置与释放。
    /// 只处理字节级 I/O，不理解任何上层协议（RCSP 帧结构由适配器负责）。
    /// </summary>
    /// <remarks>
    /// 本类不可重入，读写必须在同一线程内串行执行；<see cref="Dispose"/> 后句柄失效，重复调用安全。
    /// </remarks>
    internal sealed class BluetoothSocket : IDisposable
    {
        /// <summary>无效套接字句柄值（INVALID_SOCKET）。</summary>
        private static readonly IntPtr InvalidSocket = new(-1);

        /// <summary>接收超时毫秒数，取小值让上层循环能定期醒来处理待发命令。</summary>
        private const uint ReceiveTimeoutMs = 800;

        /// <summary>发送超时毫秒数，留足余量避免小包写出被误判失败。</summary>
        private const uint SendTimeoutMs = 2500;

        /// <summary>底层套接字句柄。</summary>
        private IntPtr _handle;

        /// <summary>
        /// 接管一个已连接成功的套接字，并配置收发超时。
        /// </summary>
        /// <param name="handle">已连接成功的套接字句柄，所有权移交本对象。</param>
        /// <exception cref="ArgumentException"><paramref name="handle"/> 为 INVALID_SOCKET 时抛出。</exception>
        private BluetoothSocket(IntPtr handle)
        {
            if (handle == InvalidSocket)
            {
                throw new ArgumentException("套接字句柄无效，无法建立会话。", nameof(handle));
            }

            _handle = handle;
            SetTimeouts();
        }

        /// <summary>
        /// 底层套接字句柄，供需要直接调用原生 API 的场景使用。
        /// </summary>
        internal IntPtr Handle => _handle;

        /// <summary>
        /// 初始化 Winsock。必须在使用任何套接字前调用，进程内多次调用安全。
        /// </summary>
        /// <exception cref="Exception">Winsock 初始化失败时抛出。</exception>
        public static void Startup()
        {
            // WSAStartup 请求 2.2 版本，WSADATA 结构用 512 字节缓冲承载
            if (NativeMethods.WSAStartup(0x202, new byte[512]) != 0)
            {
                throw new Exception("Winsock 初始化失败");
            }
        }

        /// <summary>
        /// 释放 Winsock 资源，与 <see cref="Startup"/> 成对调用。
        /// </summary>
        public static void Cleanup() => NativeMethods.WSACleanup();

        /// <summary>
        /// 按服务 UUID 连接目标蓝牙设备，端口交给 SDP 自动解析。
        /// </summary>
        /// <param name="btAddress">目标设备蓝牙地址（仅低 6 字节有效）。</param>
        /// <param name="service">目标 SPP 服务 UUID。</param>
        /// <param name="socket">连接成功时输出套接字封装，失败为 null。</param>
        /// <returns>0 表示成功；其余为 Winsock 错误码，-1 表示 socket 创建失败。</returns>
        public static int TryConnect(ulong btAddress, Guid service, out BluetoothSocket? socket)
        {
            socket = null;

            // 每次试探都新建套接字：失败的套接字已被系统标记，不能复用
            IntPtr handle = NativeMethods.socket(32, 1, 3);
            if (handle == InvalidSocket)
            {
                return -1;
            }

            // port=0 交给 SDP 按 serviceClassId 自动解析实际通道号
            BthAddress address = new()
            {
                family = 32,
                address = btAddress,
                service = service,
                port = 0,
            };

            if (NativeMethods.connect(handle, ref address, Marshal.SizeOf<BthAddress>()) == 0)
            {
                socket = new BluetoothSocket(handle);
                return 0;
            }

            // 失败的套接字必须立即关闭，否则句柄泄漏
            int error = NativeMethods.WSAGetLastError();
            NativeMethods.closesocket(handle);
            return error;
        }

        /// <summary>
        /// 发送全部字节，send 只写出一部分时按实际长度推进游标。
        /// </summary>
        /// <param name="data">待发送字节。</param>
        /// <param name="sentOffset">已发送的字节数。</param>
        /// <exception cref="Exception">发送失败时抛出。</exception>
        public void Send(byte[] data, int sentOffset = 0)
        {
            int offset = sentOffset;
            while (offset < data.Length)
            {
                // send 可能只写出一部分，按实际长度推进游标
                byte[] block = new byte[data.Length - offset];
                Buffer.BlockCopy(data, offset, block, 0, block.Length);

                int sent = NativeMethods.send(_handle, block, block.Length, 0);
                if (sent <= 0)
                {
                    throw new Exception($"蓝牙发送失败，Windows错误码={NativeMethods.WSAGetLastError()}");
                }

                offset += sent;
            }
        }

        /// <summary>
        /// 从套接字读取一次数据。
        /// </summary>
        /// <param name="buffer">接收缓冲区。</param>
        /// <param name="received">实际读到的字节数，0 表示对端已关闭。</param>
        /// <returns>true 表示连接仍可用（含超时无数据）；false 表示对端已关闭。</returns>
        /// <exception cref="Exception">接收出错（如连接重置）时抛出。</exception>
        public bool TryReceive(byte[] buffer, out int received)
        {
            received = NativeMethods.recv(_handle, buffer, buffer.Length, 0);

            // 对端有序关闭
            if (received == 0)
            {
                return false;
            }

            if (received < 0)
            {
                int error = NativeMethods.WSAGetLastError();

                // 超时与不可阻塞都视为暂时无数据，连接仍然可用
                if (error == 10060 || error == 10035)
                {
                    received = 0;
                    return true;
                }

                // 其他错误（如 10054 连接重置）视为链路已断
                throw new Exception($"蓝牙接收失败，Windows错误码={error}");
            }

            return true;
        }

        /// <summary>
        /// 关闭套接字并释放 Winsock 资源。重复调用安全。
        /// </summary>
        public void Dispose()
        {
            if (_handle == InvalidSocket)
            {
                return;
            }

            NativeMethods.closesocket(_handle);
            _handle = InvalidSocket;
            NativeMethods.WSACleanup();
        }

        /// <summary>
        /// 设置接收与发送超时，避免 recv 永久阻塞导致上层循环无法处理待发命令。
        /// </summary>
        private void SetTimeouts()
        {
            byte[] recvTimeout = BitConverter.GetBytes(ReceiveTimeoutMs);
            NativeMethods.setsockopt(_handle, 0xFFFF, 0x1006, recvTimeout, 4);

            byte[] sendTimeout = BitConverter.GetBytes(SendTimeoutMs);
            NativeMethods.setsockopt(_handle, 0xFFFF, 0x1005, sendTimeout, 4);
        }
    }
}
