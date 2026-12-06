namespace HyperBuds.Core.Bluetooth
{
    /// <summary>
    /// 一个已配对经典蓝牙设备（BR/EDR）的只读快照，由 <see cref="BluetoothDeviceFinder"/> 枚举生成。
    /// </summary>
    public sealed class BluetoothDevice
    {
        /// <summary>设备蓝牙地址原始值，仅低 6 字节有效。</summary>
        public required ulong Address { get; init; }

        /// <summary>设备友好名称；系统未缓存名称时为空串。</summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>设备类别（Class of Device），标识设备大类与子类。</summary>
        public uint DeviceClass { get; init; }

        /// <summary>当前是否已建立连接。</summary>
        public bool IsConnected { get; init; }

        /// <summary>是否已被系统记住（配对过）。</summary>
        public bool IsRemembered { get; init; }

        /// <summary>是否已通过配对认证。</summary>
        public bool IsAuthenticated { get; init; }

        /// <summary>是否属于音频/视频大类（CoD 主类别 0x04），耳机、音箱等均落在此类。</summary>
        public bool IsAudioDevice => ((DeviceClass >> 8) & 0x1F) == 0x04;

        /// <summary>格式化为系统设置面板同款的大端 <c>AA:BB:CC:DD:EE:FF</c> 字符串。</summary>
        public string MacAddress => FormatAddress(Address);

        /// <summary>把 8 字节蓝牙地址格式化为冒号分隔的大端字符串。</summary>
        /// <param name="address">蓝牙地址原始值，仅低 6 字节有效。</param>
        /// <returns>人类可读的地址，例如 <c>20:3B:34:6C:ED:81</c>。</returns>
        public static string FormatAddress(ulong address)
        {
            // 从高字节往低字节拼，得到与系统一致的显示顺序
            string[] parts = new string[6];
            for (int i = 5; i >= 0; i--)
            {
                parts[5 - i] = ((address >> (8 * i)) & 0xFF).ToString("X2");
            }

            return string.Join(":", parts);
        }

        /// <summary>判断名称是否命中米系耳机关键词，用于从设备列表中快速定位目标。</summary>
        /// <returns>命中任一关键词返回 true。</returns>
        public bool LooksLikeHeadset()
        {
            // 耳机类设备的品牌/型号关键词，统一转小写后按 Ordinal 包含匹配
            string[] headsetKeywords =
            [
                "buds", "redmi", "xiaomi", "mi ", "earphone", "flipbuds", "air",
            ];

            string name = Name.ToLowerInvariant();
            return headsetKeywords.Any(keyword => name.Contains(keyword, StringComparison.Ordinal));
        }

        /// <summary>返回 <c>名称 [MAC]</c> 形式的简短描述，便于日志输出。</summary>
        public override string ToString() => $"{Name} [{MacAddress}]";
    }
}
