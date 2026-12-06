using HyperBuds.Core.Accessory.ANC;
using HyperBuds.Core.Bluetooth;
using System.Collections.Concurrent;
using System.Reflection.PortableExecutable;

namespace HyperBuds.Core.Rcsp
{
    /// <summary>
    /// 移动配件（小米/红米耳机）接入会话：负责 SPP 通道探测、认证流程编排、配置读写与常驻监听。
    /// 字节级收发委托给 <see cref="BluetoothSocket"/>，接收拆帧委托给 <see cref="RcspFrameReader"/>，
    /// 帧结构与载荷解析委托给 <see cref="RcspFraming"/> 与 <see cref="RcspPayload"/>。
    /// </summary>
    /// <remarks>
    /// 本类必须在同一线程内使用；回调均在调用 <see cref="Listen"/> 的线程上触发。
    /// </remarks>
    public sealed class MobileAccessory : IDisposable
    {
        /// <summary>配置写入后等待设备应答的超时毫秒数。</summary>
        private const int ConfigTimeoutMs = 1500;

        /// <summary>常驻监听循环单轮等待帧的毫秒数，用于定期醒来处理待发命令。</summary>
        private const int ListenPollMs = 200;

        /// <summary>
        /// 依次尝试的 SPP 服务 UUID：单个 UUID 打不通不代表耳机不支持 SPP，必须逐个尝试。
        /// 顺序为 FD2D(MIUI SPP) → XiaoAi SPP → 标准 SPP，与 connect_and_auth 一致。
        /// </summary>
        private static readonly (string Label, Guid Service)[] ServiceCatalog =
        [
            ("FD2D (MIUI SPP)", new Guid("0000fd2d-0000-1000-8000-00805f9b34fb")),
            ("1101 (XiaoAi SPP)", new Guid("00001101-0000-1000-8000-00805f9b34fb")),
            ("1101 (Standard SPP)", new Guid("00001101-0000-1000-8000-00805f9b34fb")),
        ];

        /// <summary>底层套接字封装，负责字节级收发与超时。</summary>
        private readonly BluetoothSocket _socket;

        /// <summary>RCSP 帧读取器，负责接收缓冲、帧头对齐与拆帧。</summary>
        private readonly RcspFrameReader _reader;

        /// <summary>
        /// 旁路帧队列：同步请求期间收到的非目标帧会先入队，
        /// 之后由 <see cref="Listen"/> 循环按到达顺序补处理，避免设备推送丢失。
        /// </summary>
        private readonly ConcurrentQueue<RcspFrame> _pendingFrames = new();

        /// <summary>帧序号，每次发命令递增，设备按此匹配应答。</summary>
        private byte _sn;

        /// <summary>最近一次认证是否通过，用于上层判断信息读取结果是否可信。</summary>
        private bool _authenticated;

        /// <summary>
        /// 接管一个已连接的套接字建立会话。
        /// </summary>
        /// <param name="socket">已连接成功的套接字封装，所有权移交本对象。</param>
        private MobileAccessory(BluetoothSocket socket)
        {
            _socket = socket;
            _reader = new RcspFrameReader(socket);
            Anc = new AncControl(this);
        }

        /// <summary>
        /// 最近一次认证是否通过。
        /// </summary>
        public bool IsAuthenticated => _authenticated;

        /// <summary>
        /// ANC 控制器，负责降噪模式与档位的下发。
        /// </summary>
        public AncControl Anc { get; }

        /// <summary>
        /// 每收到一帧就触发一次，供上层做日志或扩展解析。
        /// 由 <see cref="Listen"/> 循环与旁路帧补处理在同一线程上顺序触发。
        /// </summary>
        public event Action<RcspFrame>? FrameReceived;

        public event Action Disconnected;

        /// <summary>
        /// 探测耳机可用的 SPP 通道并建立 RCSP 会话。
        /// </summary>
        /// <param name="mac">目标设备 MAC 地址，格式如 <c>20:3B:34:6C:ED:81</c>。</param>
        /// <param name="log">可选的诊断日志回调，用于输出通道探测过程；可为 null。</param>
        /// <returns>已连通的会话实例，调用方负责释放。</returns>
        /// <exception cref="ArgumentException"><paramref name="mac"/> 为空或格式非法时抛出。</exception>
        /// <exception cref="Exception">Winsock 初始化失败，或所有 SPP 通道均探测失败时抛出。</exception>
        public static MobileAccessory Connect(string mac, Action<string>? log = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(mac);

            BluetoothSocket.Startup();

            ulong btAddr = Convert.ToUInt64(mac.Replace(":", string.Empty), 16);
            int lastError = 0;

            foreach ((string label, Guid service) in ServiceCatalog)
            {
                // 每次试探都新建套接字：失败的套接字已被系统标记，不能复用
                lastError = BluetoothSocket.TryConnect(btAddr, service, out BluetoothSocket? socket);

                if (socket != null)
                {
                    log?.Invoke($"SPP 通道探测成功：{mac}  通道={label}");
                    return new MobileAccessory(socket);
                }

                // 任一失败（含 10049 服务未注册）都继续下一个通道，与 connect_and_auth 行为一致
                if (lastError == -1)
                {
                    break;
                }
            }

            BluetoothSocket.Cleanup();
            throw new Exception(
                "RFCOMM/SDP探测失败，所有 SPP 通道均不可用，最后 Windows错误码=" + lastError
                + (lastError == 10060
                    ? "。耳机未回应通道连接；请确认耳机已开机、在范围内并已与 Windows 配对。若仍失败，请删除两端旧配对后重新配对。"
                    : string.Empty));
        }

        /// <summary>
        /// 执行 RCSP 认证握手：先试帧式，失败后换裸流再试一次，与 reauthenticate 行为一致。
        /// </summary>
        /// <returns>true 表示认证通过。</returns>
        /// <exception cref="Exception">通道收发失败时抛出。</exception>
        public bool Authenticate()
        {
            // 清掉上一个阶段残留的字节，避免干扰认证状态机
            _reader.Clear();

            _authenticated = Authenticate(framed: true);
            if (!_authenticated)
            {
                _reader.Clear();
                _authenticated = Authenticate(framed: false);
            }

            return _authenticated;
        }

      

       

        /// <summary>
        /// 按命令字分派一帧的业务处理，监听循环与旁路补处理共用同一套逻辑。
        /// </summary>
        /// <param name="frame">已解析的帧。</param>
        /// <param name="onBattery">电量回调；为 null 时只维持连接不回调。</param>
        private void DispatchFrame(RcspFrame frame)
        {
            FrameReceived?.Invoke(frame);
        }

        /// <summary>
        /// 读取指定配置项（CMD_GET_DEVICE_CONFIG）。只负责发送，应答由监听循环统一处理。
        /// </summary>
        /// <param name="ids">要读取的配置项 id，每个 id 以两字节大端传输。</param>
        /// <exception cref="Exception">通道收发失败时抛出。</exception>
        public void QueryConfigs(params ushort[] ids)
        {
            if (ids.Length == 0)
            {
                return;
            }

            List<byte> payload = [];
            foreach (ushort id in ids)
            {
                payload.Add((byte)((id >> 8) & 0xFF));
                payload.Add((byte)(id & 0xFF));
            }

            // 读配置与写配置同属配置业务，同样走 APP_CONFIG(0)
            SendCommand(RcspOpcode.GetDeviceConfig, payload, RcspApp.Config);
        }

        /// <summary>
        /// 写入一个配置项（CMD_SET_DEVICE_CONFIG）。payload 编码对应 rcsp.cpp 的 CommonConfig::encode：
        /// <c>[len][type:uint16 大端][value...]</c>，其中 len 为 value 长度加 2。
        /// </summary>
        /// <param name="type">配置项 id。</param>
        /// <param name="value">配置值。</param>
        /// <returns>true 表示设备确认生效；超时或返回失败状态视为 false。</returns>
        /// <exception cref="Exception">通道收发失败时抛出。</exception>
        public bool WriteConfig(ushort type, byte[] value)
        {
            // 长度字段统计 type 的两字节，故为 value.Length + 2
            List<byte> payload =
            [
                (byte)(value.Length + 2),
                (byte)((type >> 8) & 0xFF),
                (byte)(type & 0xFF),
                .. value,
            ];

            // 配置业务走 APP_CONFIG(0)，不是认证业务
            SendCommand(RcspOpcode.SetDeviceConfig, payload, RcspApp.Config);

            DateTime deadline = DateTime.UtcNow.AddMilliseconds(ConfigTimeoutMs);
            while (true)
            {
                RcspFrame? frame = _reader.ReadFrame(deadline);
                if (frame == null)
                {
                    // 超时或链路已断，调用方按失败处理
                    return false;
                }

                if (frame.Opcode == (byte)RcspOpcode.SetDeviceConfig && !frame.IsCommand)
                {
                    return frame.Ok;
                }

                // 部分固件不回 0xF2，而是直接推 0xF4 通知配置已变更，同样说明写入生效
                if (frame.Opcode == (byte)RcspOpcode.NotifyDeviceConfig)
                {
                    return true;
                }

                // 其它帧（电量上报等）与本次写入无关，继续等目标帧
                DispatchFrame(frame);
            }
        }

        /// <summary>
        /// 等待指定命令字的应答帧。等待期间收到的其它帧不丢弃，
        /// 而是交给 <paramref name="onSideFrame"/> 处理（例如设备主动上报的电量、配置变更通知），
        /// 避免同步请求期间丢失设备推送。
        /// </summary>
        /// <param name="opcode">期望的命令字。</param>
        /// <param name="timeoutMs">超时毫秒数。</param>
        /// <returns>匹配的应答帧；超时返回 null。</returns>
        public RcspFrame? WaitResponse(byte opcode, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                RcspFrame? frame = _reader.ReadFrame(deadline);
                if (frame == null)
                {
                    return null;
                }

                // 只取应答帧（bit7 为 0）且命令字匹配；命令帧与其它应答均视为旁路消息
                if (!frame.IsCommand && frame.Opcode == opcode)
                {
                    return frame;
                }

                // 旁路消息交给调用方处理，不再静默丢弃
                DispatchFrame(frame);
            }

            return null;
        }

        /// <summary>
        /// 关闭套接字并释放 Winsock 资源。重复调用安全。
        /// </summary>
        public void Dispose() => _socket.Dispose();

        /// <summary>
        /// 在已认证的通道上常驻监听：设备每次上报就解析并回调，连接保持不关闭。
        /// 本方法阻塞直到链路断开或抛出异常。
        /// </summary>
        /// <exception cref="Exception">通道收发失败（对端断开或 Winsock 错误）时抛出。</exception>
        public void Listen()
        {
            // 尚未认证时先补一次，避免上层忘记调用 Authenticate
            if (!_authenticated)
            {
                Authenticate();
            }

            var thread = new Thread(() =>
            {
                try
                {
                    // 连接后不主动查询电量，纯粹等设备自己回传
                    while (true)
                    {
                        RcspFrame? frame = _reader.ReadFrame(DateTime.UtcNow.AddMilliseconds(ListenPollMs));

                        if (frame == null)
                        {
                            continue;
                        }

                        DispatchFrame(frame);
                    }
                }
                catch(Exception ex)
                {
                    switch (ex.Message)
                    {
                        case "蓝牙连接已断开，设备停止回传数据":
                            Disconnected.Invoke();
                            break;
                    }
                }
            });
            thread.Start();
        }

        /// <summary>
        /// 执行一次按指定编码的认证握手。
        /// </summary>
        /// <param name="framed">true 走帧式认证，false 走裸流认证。</param>
        /// <returns>认证是否通过。</returns>
        /// <exception cref="Exception">通道收发失败时抛出。</exception>
        private bool Authenticate(bool framed)
        {
            // 帧式与裸流共用同一套挑战应答算法，区别只在报文是否带 RCSP 帧头
            byte[] challenge = new byte[16];
            Random.Shared.NextBytes(challenge);
            byte[] expected = RcspCipher.AuthResponse(challenge);

            if (framed)
            {
                List<byte> request = [0x01];
                request.AddRange(challenge);
                SendCommand(RcspOpcode.AuthCheck, request, RcspApp.Auth);

                RcspFrame? response = WaitResponse((byte)RcspOpcode.AuthCheck, 3500);
                if (response == null)
                {
                    return false;
                }

                // 应答载荷为 [tag][16 字节密文]：tag=0x01 表示设备回我方挑战的加密结果，
                // 此时密文从下标 1 开始；设备也可能回 tag=0x00 反向挑战，那说明帧式通道被降级，
                // 交给裸流分支重试，不应在这里判定 mismatched 浪费时间。
                if (response.Payload.Count < RcspFraming.RawAuthPacketLength || response.Payload[0] != 0x01)
                {
                    return false;
                }

                

                bool matched = response.Payload.Skip(1).Take(16).SequenceEqual(expected);

                // 无论校验结果如何都要回送，否则设备会停在认证中状态
                SendCommand(RcspOpcode.AuthSendCalcResult, [0x01, 0x00], RcspApp.Auth);
                WaitResponse((byte)RcspOpcode.AuthSendCalcResult, 2000);

                return matched;
            }

            // 裸流认证：直接发 16 字节挑战，设备回 [tag][16B]
            _socket.Send(challenge);

            byte[]? packet = _reader.WaitRaw(3000);
            if (packet == null || packet.Length < RcspFraming.RawAuthPacketLength)
            {
                return false;
            }

            byte tag = packet[0];
            byte[] body = packet.Skip(1).Take(16).ToArray();

            if (tag == 0x00)
            {
                // 设备反向挑战，用同一算法应答后再等确认
                byte[] answer = RcspCipher.AuthResponse(body);
                List<byte> reply = [0x01];
                reply.AddRange(answer);
                _socket.Send([.. reply]);

                byte[]? confirm = _reader.WaitRaw(2000);
                return confirm != null && confirm.Length > 0 && confirm[0] != 0x00;
            }

            // tag=0x01 表示设备用加密结果回应了我方挑战
            return body.SequenceEqual(expected);
        }

        /// <summary>
        /// 组装并发送一条 RCSP 命令帧。
        /// </summary>
        /// <param name="opcode">命令字。</param>
        /// <param name="payload">命令载荷。</param>
        /// <param name="app">目标业务号，占用 flags 低 3 位。</param>
        /// <exception cref="Exception">通道收发失败时抛出。</exception>
        public void SendCommand(RcspOpcode opcode, List<byte> payload, RcspApp app)
        {
            // 帧序号从 1 开始递增，0 保留为空闲值
            byte sn = ++_sn;
            if (sn == 0)
            {
                sn = ++_sn;
            }

            _socket.Send(RcspFraming.BuildCommand(opcode, payload, app, sn));
        }

    }
}
