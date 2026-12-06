using HyperBuds.Core.Bluetooth;

namespace HyperBuds.Core.Rcsp
{
    /// <summary>
    /// RCSP 帧读取器：在已连接的套接字上累积字节并拆出完整帧。
    /// 只负责接收侧（缓冲、对齐帧头、拆帧、裸流读取），发送与业务解析不在此处。
    /// </summary>
    /// <remarks>
    /// 本类不可重入，必须在同一线程内串行使用；实例只在一次会话生命周期内有效。
    /// </remarks>
    public sealed class RcspFrameReader
    {
        /// <summary>底层套接字封装，仅使用其接收能力。</summary>
        private readonly BluetoothSocket _socket;

        /// <summary>接收缓冲，跨多次 recv 累积直到拼出完整帧。</summary>
        private readonly List<byte> _buffer = [];

        /// <summary>
        /// 绑定一个已连接的套接字。
        /// </summary>
        /// <param name="socket">已连接成功的套接字封装，本类不接管其所有权。</param>
        /// <exception cref="ArgumentNullException"><paramref name="socket"/> 为 null 时抛出。</exception>
        internal RcspFrameReader(BluetoothSocket socket)
        {
            ArgumentNullException.ThrowIfNull(socket);
            _socket = socket;
        }

        /// <summary>
        /// 链路是否仍可用，false 表示对端已关闭或接收出错。
        /// </summary>
        public bool IsConnected { get; private set; } = true;

        /// <summary>
        /// 当前接收缓冲的字节数，用于诊断残留数据。
        /// </summary>
        public int BufferedCount => _buffer.Count;

        /// <summary>
        /// 清空接收缓冲，丢弃残留字节。
        /// </summary>
        public void Clear() => _buffer.Clear();

        /// <summary>
        /// 按期限读取一个完整 RCSP 帧，超时返回 null，用于主循环定期醒来处理待发命令。
        /// </summary>
        /// <param name="deadline">接收截止时间（UTC）。</param>
        /// <returns>解析出的帧；超时返回 null。</returns>
        /// <exception cref="Exception">连接已断时抛出。</exception>
        public RcspFrame? ReadFrame(DateTime deadline)
        {
            RcspFrame? frame = NextFrame(deadline);
            if (frame != null)
            {
                return frame;
            }

            // 返回 null 可能只是本轮 recv 超时，连接已断才向上抛
            if (!IsConnected)
            {
                throw new Exception("蓝牙连接已断开，设备停止回传数据");
            }
            
            return null;
        }

        /// <summary>
        /// 按超时读取一个完整 RCSP 帧。
        /// </summary>
        /// <param name="timeoutMs">超时毫秒数。</param>
        /// <returns>解析出的帧；超时返回 null。</returns>
        /// <exception cref="Exception">连接已断时抛出。</exception>
        public RcspFrame? ReadFrame(int timeoutMs) => ReadFrame(DateTime.UtcNow.AddMilliseconds(timeoutMs));



        /// <summary>
        /// 等待一段裸流数据（不带 RCSP 帧头），用于裸流认证。
        /// </summary>
        /// <param name="timeoutMs">超时毫秒数。</param>
        /// <returns>固定 17 字节的认证包；超时或连接关闭返回 null。</returns>
        public byte[]? WaitRaw(int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);

            // 裸流认证包固定 17 字节（tag + 16 字节载荷）
            while (_buffer.Count < RcspFraming.RawAuthPacketLength)
            {
                if (!Fill(deadline))
                {
                    return null;
                }
            }

            byte[] packet = _buffer.Take(RcspFraming.RawAuthPacketLength).ToArray();
            _buffer.RemoveRange(0, RcspFraming.RawAuthPacketLength);
            return packet;
        }

        /// <summary>
        /// 从接收缓冲中拆出一个完整 RCSP 帧，数据不足时继续读。
        /// </summary>
        /// <param name="deadline">整体截止时间。</param>
        /// <returns>解析出的帧；超时或连接关闭返回 null。</returns>
        /// <exception cref="Exception">接收出错（连接重置等）时抛出。</exception>
        private RcspFrame? NextFrame(DateTime deadline)
        {
            while (true)
            {
                // 先对齐帧头，丢弃前面的噪声字节
                int headIndex = RcspFraming.FindHead(_buffer);
                if (headIndex < 0)
                {
                    if (!Fill(deadline))
                    {
                        return null;
                    }

                    continue;
                }

                if (headIndex > 0)
                {
                    _buffer.RemoveRange(0, headIndex);
                }

                if (!RcspFraming.TryGetFrameLength(_buffer, out int total))
                {
                    if (_buffer.Count >= 8 && ((_buffer[5] << 8) | _buffer[6]) is 0 or > RcspFraming.MaxFrameLength)
                    {
                        // 长度非法，跳过这个伪帧头继续找
                        _buffer.RemoveAt(0);
                        continue;
                    }

                    if (!Fill(deadline))
                    {
                        return null;
                    }

                    continue;
                }

                byte[] frame = _buffer.Take(total).ToArray();
                _buffer.RemoveRange(0, total);
                return RcspFraming.ParseFrame(frame);
            }
        }

        /// <summary>
        /// 从套接字读一次数据追加到缓冲。
        /// </summary>
        /// <param name="deadline">整体截止时间。</param>
        /// <returns>true 表示读到了数据；false 表示超时或连接关闭。</returns>
        /// <exception cref="Exception">接收出错（连接重置等）时抛出。</exception>
        private bool Fill(DateTime deadline)
        {
            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            byte[] chunk = new byte[1024];
            if (!_socket.TryReceive(chunk, out int received))
            {
                // 对端有序关闭
                IsConnected = false;
                return false;
            }

            if (received == 0)
            {
                // 本轮 recv 超时，连接仍在，交给调用方判断是否继续等
                return DateTime.UtcNow < deadline;
            }

            _buffer.AddRange(chunk.Take(received));
            return true;
        }
    }
}
