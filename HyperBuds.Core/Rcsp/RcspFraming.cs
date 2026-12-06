using System.Runtime.InteropServices;

namespace HyperBuds.Core.Rcsp
{
    /// <summary>
    /// RCSP 协议适配器：负责字节流与 RCSP 帧之间的转换（组帧、拆帧、TLV 与配置项解析）。
    /// 不持有套接字，也不做任何 I/O，纯字节处理，便于单独测试与复用。
    /// </summary>
    public static class RcspFraming
    {
        /// <summary>RCSP 帧头，固定三字节。</summary>
        public static readonly byte[] FrameHead = [0xFE, 0xDC, 0xBA];

        /// <summary>RCSP 帧尾。</summary>
        public const byte FrameTail = 0xEF;

        /// <summary>帧长度上限，超出视为脏数据。</summary>
        public const int MaxFrameLength = 4096;

        /// <summary>裸流认证包的固定长度：tag 一字节 + 16 字节载荷。</summary>
        public const int RawAuthPacketLength = 17;

        /// <summary>
        /// 按 RCSP 格式组装一条命令帧。
        /// </summary>
        /// <param name="opcode">命令字。</param>
        /// <param name="payload">命令载荷。</param>
        /// <param name="app">目标业务号，占用 flags 低 3 位。</param>
        /// <param name="sn">帧序号，由调用方维护递增。</param>
        /// <returns>可直接写往套接字的完整帧字节。</returns>
        public static byte[] BuildCommand(RcspOpcode opcode, List<byte> payload, RcspApp app, byte sn)
        {
            // flags: bit7 表示命令，bit6 表示需要应答，低 3 位为业务号
            byte flags = (byte)(0x80u | 0x40u | ((byte)app & 0x07u));

            // 载荷长度统计 sn 这一字节
            int bodyLength = 1 + payload.Count;

            List<byte> frame =
            [
                .. FrameHead,
                flags,
                (byte)opcode,
                (byte)((bodyLength >> 8) & 0xFF),
                (byte)(bodyLength & 0xFF),
                sn,
            ];
            frame.AddRange(payload);
            frame.Add(FrameTail);

            return [.. frame];
        }

        /// <summary>
        /// 在缓冲区中查找帧头位置。
        /// </summary>
        /// <param name="buffer">接收缓冲。</param>
        /// <returns>帧头下标；未找到返回 -1。</returns>
        public static int FindHead(List<byte> buffer)
        {
            for (int i = 0; i + 2 < buffer.Count; i++)
            {
                if (buffer[i] == FrameHead[0] && buffer[i + 1] == FrameHead[1] && buffer[i + 2] == FrameHead[2])
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// 判断缓冲中是否已存在一个完整且合法的帧。
        /// </summary>
        /// <param name="buffer">接收缓冲，帧头必须已对齐到下标 0。</param>
        /// <param name="total">完整帧的字节数。</param>
        /// <returns>true 表示可以取出整帧；false 表示数据不足或长度非法。</returns>
        public static bool TryGetFrameLength(List<byte> buffer, out int total)
        {
            total = 0;

            // 帧头 3 + 固定头 4 + 载荷 + 帧尾 1
            if (buffer.Count < 8)
            {
                return false;
            }

            int payloadLength = (buffer[5] << 8) | buffer[6];
            if (payloadLength == 0 || payloadLength > MaxFrameLength)
            {
                return false;
            }

            total = 3 + 4 + payloadLength + 1;
            if (buffer.Count < total)
            {
                return false;
            }

            // 帧尾不匹配说明帧头是伪同步字节
            return buffer[total - 1] == FrameTail;
        }

        /// <summary>
        /// 把完整帧字节解析为 <see cref="RcspFrame"/>。
        /// </summary>
        /// <param name="frame">完整帧字节，长度与 <see cref="TryGetFrameLength"/> 输出一致。</param>
        /// <returns>解析结果。</returns>
        public static RcspFrame ParseFrame(byte[] frame)
        {
            byte flags = frame[3];
            int payloadLength = (frame[5] << 8) | frame[6];

            RcspFrame result = new()
            {
                Flags = flags,
                Opcode = frame[4],
            };

            ReadOnlySpan<byte> param = frame.AsSpan(7, payloadLength);
            if ((flags & 0x80u) != 0)
            {
                // 命令帧：首字节是 sn，其后为载荷
                result.Sn = param[0];
                if (payloadLength > 1)
                {
                    result.Payload = [.. param[1..]];
                }
            }
            else
            {
                // 应答帧：首字节是状态，次字节是 sn
                result.Status = param[0];
                result.Sn = payloadLength > 1 ? param[1] : (byte)0;
                if (payloadLength > 2)
                {
                    result.Payload = [.. param[2..]];
                }
            }

            return result;
        }
    }
}
