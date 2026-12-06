namespace HyperBuds.Core.Rcsp
{
    /// <summary>
    /// RCSP 业务载荷解析适配器：把 TargetInfo、状态上报、配置项的原始字节翻译为模型。
    /// 只做纯解析，不涉及 I/O 与状态，便于单独验证字节语义。
    /// </summary>
    public static class RcspPayload
    {
        /// <summary>
        /// 解析 RCSP 的 TLV 属性列表：每项为 <c>[长度][属性号][数据...]</c>。
        /// </summary>
        /// <param name="payload">响应体。</param>
        /// <returns>属性号到数据段的映射。</returns>
        public static Dictionary<byte, byte[]> ParseTlv(List<byte> payload)
        {
            Dictionary<byte, byte[]> result = [];
            int offset = 0;

            while (offset + 1 < payload.Count)
            {
                int length = payload[offset++];

                // 长度为 0 或越界说明数据损坏，结束解析
                if (length == 0 || offset + length > payload.Count)
                {
                    break;
                }

                byte attrType = payload[offset];
                result[attrType] = payload.Skip(offset + 1).Take(length - 1).ToArray();
                offset += length;
            }

            return result;
        }

        /// <summary>
        /// 解码配置项列表，对应 rcsp.cpp 的 decode_configs。
        /// 常规项格式为 <c>[len][type:uint16 大端][value...]</c>，len 含 type 两字节；
        /// 另有 id 为 52 的特殊项用 <c>[0xFF][type][vlen:uint16 大端][value...]</c> 编码。
        /// </summary>
        /// <param name="payload">配置通知或读配置应答的 payload。</param>
        /// <returns>配置项列表，遇到非法长度即停止解析。</returns>
        public static List<(ushort Type, byte[] Value)> DecodeConfigs(List<byte> payload)
        {
            List<(ushort Type, byte[] Value)> result = [];
            int offset = 0;

            while (offset < payload.Count)
            {
                byte length = payload[offset];

                // 0xFF 前缀是 id=52 的长格式，长度字段升为两字节
                if (length == 0xFF && offset + 5 <= payload.Count)
                {
                    ushort specialType = (ushort)((payload[offset + 1] << 8) | payload[offset + 2]);
                    if (specialType != 52)
                    {
                        // 非 52 的 0xFF 段无法确定边界，按原实现只前移一字节继续找
                        offset++;
                        continue;
                    }

                    int valueLength = (payload[offset + 3] << 8) | payload[offset + 4];
                    if (offset + 5 + valueLength > payload.Count)
                    {
                        break;
                    }

                    result.Add((specialType, payload.GetRange(offset + 5, valueLength).ToArray()));
                    offset += 5 + valueLength;
                    continue;
                }

                // 常规项：len 至少为 2（要有 type），且不能越界
                if (length < 2 || offset + 1 + length > payload.Count)
                {
                    break;
                }

                ushort type = (ushort)((payload[offset + 1] << 8) | payload[offset + 2]);
                result.Add((type, payload.GetRange(offset + 3, length - 2).ToArray()));
                offset += 1 + length;
            }

            return result;
        }
    }
}
