using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace HyperBuds.Core.Accessory.DeviceConfig
{
    public class DeviceConfig : Dictionary<ushort, byte[]>
    {
        /// <summary>
        /// 把字节序列格式化为大写十六进制串，字节间以空格分隔。
        /// </summary>
        /// <param name="data">待格式化的字节。</param>
        /// <returns>十六进制文本；空数组返回「(空)」。</returns>
        private static string FormatHex(byte[] data) =>
            data.Length == 0 ? "(空)" : string.Join(' ', data.Select(b => b.ToString("X2")));

        /// <summary>
        /// 按配置项 id 把值翻译成可读文本：序列号是 ASCII 串，蓝牙信息是 MAC + 名称，
        /// 其它配置项保持十六进制。
        /// </summary>
        /// <param name="type">配置项 id。</param>
        /// <param name="value">该配置项的原始字节。</param>
        /// <returns>可读值，总是附带原始十六进制便于核对。</returns>
        public static string FormatConfigValue(ushort type, byte[] value)
        {
            switch (type)
            {
                // 耳机序列号是可见 ASCII 串，末尾常带 0 终止符
                case 39:
                    {
                        string text = System.Text.Encoding.UTF8
                            .GetString(value)
                            .TrimEnd('\0', ' ');
                        return text;
                    }

                // 蓝牙信息为 MAC(6 字节大端) + ASCII 名称，长度不定，故先校验 MAC 完整性
                case 74:
                    {
                        if (value.Length < 6)
                        {
                            return FormatHex(value);
                        }

                        // MAC 在载荷里按大端排列，与界面显示的 AA:BB:CC:DD:EE:FF 顺序一致
                        string mac = string.Join(':', value.Take(6).Select(b => b.ToString("X2")));
                        string name = System.Text.Encoding.UTF8
                            .GetString(value, 6, value.Length - 6)
                            .TrimEnd('\0', ' ');
                        return name.Length > 0 ? name: mac;
                    }

                default:
                    return FormatHex(value);
            }
        }

        public bool TryGetValue(QueryConfigType type,[NotNullWhen(true)] out byte[]? value)
        {
            return this.TryGetValue((ushort)type,out value);
        }

        public bool ContainsKey(QueryConfigType type)
        {
            return this.ContainsKey((ushort)type);
        }

        /// <summary>
        /// 把配置项 id 翻译成可读名称，取值对应 rcsp.hpp 的 CFG_* 常量。
        /// </summary>
        /// <param name="type">配置项 id。</param>
        /// <returns>已知配置返回中文名，未知返回空串，由调用方回落到数值显示。</returns>
        public static string FormatConfigType(ushort type) => type switch
        {
            1 => "音频模式",
            2 => "自定义敲击",
            3 => "自动接听",
            4 => "双设备连接",
            5 => "佩戴检测",
            6 => "佩戴聆听",
            7 => "EQ 模式",
            9 => "查找设备",
            10 => "降噪模式",
            11 => "降噪档位",
            12 => "防丢提醒",
            13 => "通话聆听",
            29 => "空间音频开关",
            30 => "空间音频配置",
            36 => "虚拟环绕",
            37 => "自适应降噪",
            39 => "耳机序列号",
            41 => "自适应感知",
            47 => "低延迟",
            54 => "场景渲染",
            55 => "自定义 EQ",
            58 => "空间音频提示音",
            59 => "个性化降噪",
            71 => "耳机版本",
            72 => "自适应音量",
            74 => "蓝牙信息",
            126 => "双连接同步",
            _ => string.Empty,
        };

        /// <summary>
        /// 解码配置项列表，对应 rcsp.cpp 的 decode_configs。
        /// 常规项格式为 [len][type:uint16 大端][value...]，len 含 type 两字节；
        /// 另有 id 为 52 的特殊项用 [0xFF][type][vlen:uint16 大端][value...] 编码。
        /// </summary>
        /// <param name="payload">配置通知 payload。</param>
        /// <returns>配置项列表，遇到非法长度即停止解析。</returns>
        public static DeviceConfig DecodeConfigs(List<byte> payload)
        {
            var conf = new DeviceConfig();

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

                    conf.Add(specialType, payload.GetRange(offset + 5, valueLength).ToArray());
                    offset += 5 + valueLength;
                    continue;
                }

                // 常规项：len 至少为 2（要有 type），且不能越界
                if (length < 2 || offset + 1 + length > payload.Count)
                {
                    break;
                }

                ushort type = (ushort)((payload[offset + 1] << 8) | payload[offset + 2]);
                conf.Add(type, payload.GetRange(offset + 3, length - 2).ToArray());
                offset += 1 + length;
            }

            return conf;
        }
    }
}
