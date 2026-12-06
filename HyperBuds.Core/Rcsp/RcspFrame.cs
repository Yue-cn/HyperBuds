namespace HyperBuds.Core.Rcsp
{
    /// <summary>
    /// RCSP 应答/命令帧的解析结果。
    /// </summary>
    public sealed class RcspFrame
    {
        /// <summary>帧标志位：bit7 命令，bit6 需应答，低 3 位为业务号。</summary>
        public byte Flags { get; set; }

        /// <summary>命令字。</summary>
        public byte Opcode { get; set; }

        /// <summary>应答状态，0 表示成功；命令帧该字段无意义。</summary>
        public byte Status { get; set; }

        /// <summary>帧序号，设备按此匹配请求与应答。</summary>
        public byte Sn { get; set; }

        /// <summary>业务载荷。</summary>
        public List<byte> Payload { get; set; } = [];

        /// <summary>是否为设备发来的命令帧（bit7 置位）。</summary>
        public bool IsCommand => (Flags & 0x80u) != 0;

        /// <summary>应答是否成功（状态为 0）。</summary>
        public bool Ok => Status == 0;
    }
}
