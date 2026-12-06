namespace HyperBuds.Core.Bluetooth
{
    /// <summary>
    /// 枚举本机已配对经典蓝牙设备。只读系统配对库，不发起 inquiry 扫描，因此调用不会阻塞。
    /// </summary>
    public static class BluetoothDeviceFinder
    {
        /// <summary>
        /// 枚举指定适配器下已认证、已记住或当前已连接的设备。
        /// </summary>
        /// <param name="radio">已打开的蓝牙适配器，枚举范围绑定到该适配器。</param>
        /// <returns>设备快照集合；无匹配设备时返回空集合而非 null。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="radio"/> 为 null 时抛出。</exception>
        public static IReadOnlyList<BluetoothDevice> Enumerate(BluetoothRadio radio)
        {
            ArgumentNullException.ThrowIfNull(radio);

            // 不再有无法预期的空引用，但句柄可能已释放，交给 API 自然失败并返回空
            if (radio.Handle == IntPtr.Zero)
            {
                throw new InvalidOperationException("蓝牙适配器已释放，无法继续枚举设备。");
            }

            // authenticated/remembered/connected 同时置 1：已配对、已记住或当前已连接的设备都列出来
            SearchParams searchParams = new()
            {
                size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<SearchParams>(),
                authenticated = 1,
                remembered = 1,
                connected = 1,
                unknown = 0,
                inquiry = 0, // 不发起 inquiry，只读系统配对库，避免扫描阻塞
                radio = radio.Handle,
            };

            DeviceInfo deviceInfo = new()
            {
                size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<DeviceInfo>(),
            };

            List<BluetoothDevice> devices = [];

            IntPtr hFind = NativeMethods.BluetoothFindFirstDevice(ref searchParams, ref deviceInfo);
            if (hFind == IntPtr.Zero)
            {
                return devices;
            }

            try
            {
                do
                {
                    devices.Add(new BluetoothDevice
                    {
                        Address = deviceInfo.address,
                        Name = deviceInfo.name ?? string.Empty,
                        DeviceClass = deviceInfo.deviceClass,
                        IsConnected = deviceInfo.connected != 0,
                        IsRemembered = deviceInfo.remembered != 0,
                        IsAuthenticated = deviceInfo.authenticated != 0,
                    });

                    // 逐条重置 size，避免上一条的字段残留影响下一次调用
                    deviceInfo.size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<DeviceInfo>();
                }
                while (NativeMethods.BluetoothFindNextDevice(hFind, ref deviceInfo));
            }
            finally
            {
                // 无论是否遍历完都关闭枚举句柄，避免泄漏
                NativeMethods.BluetoothFindDeviceClose(hFind);
            }

            return devices;
        }

        /// <summary>
        /// 枚举设备并按 MAC 地址查找目标设备。
        /// </summary>
        /// <param name="radio">已打开的蓝牙适配器。</param>
        /// <param name="mac">目标 MAC 地址，格式如 <c>20:3B:34:6C:ED:81</c>，比较时忽略大小写。</param>
        /// <returns>命中的设备；未找到返回 null。</returns>
        public static BluetoothDevice? FindByMac(BluetoothRadio radio, string mac)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(mac);

            return Enumerate(radio)
                .FirstOrDefault(d => string.Equals(d.MacAddress, mac, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 从 CoD 解析设备大类与子类的中文名称，用于日志展示。
        /// </summary>
        /// <param name="cod">设备类别（Class of Device）。</param>
        /// <returns>中文描述，未知类别返回「未知设备」。</returns>
        public static string GetDeviceTypeName(uint cod)
        {
            uint major = (cod >> 8) & 0x1F;
            uint minor = (cod >> 2) & 0x3F;

            return major switch
            {
                0x00 => "其他设备",
                0x01 => "计算机",
                0x02 => "手机",
                0x03 => "网络设备",
                0x04 => minor switch
                {
                    0x01 => "可穿戴耳机",
                    0x02 => "免提设备",
                    0x04 => "麦克风",
                    0x05 => "扬声器",
                    0x06 => "头戴式耳机",
                    0x07 => "便携式音频设备",
                    0x08 => "车载音响",
                    0x09 => "机顶盒",
                    0x0A => "高保真音响",
                    0x0B => "录像机",
                    0x0C => "摄像机",
                    0x0D => "摄录一体机",
                    0x0E => "视频监视器",
                    0x0F => "视频显示及扬声器",
                    0x10 => "视频会议设备",
                    0x12 => "游戏设备",
                    _ => "音视频设备",
                },
                0x05 => "外设",
                0x06 => "图像设备",
                0x07 => "可穿戴设备",
                0x08 => "玩具",
                0x09 => "健康设备",
                0x1F => "未分类设备",
                _ => "未知设备",
            };
        }


    }
}
