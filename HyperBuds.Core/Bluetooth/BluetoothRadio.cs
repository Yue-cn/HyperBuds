using System.Runtime.InteropServices;

namespace HyperBuds.Core.Bluetooth
{
    /// <summary>
    /// 本机蓝牙适配器（无线电）句柄的持有者。构造即打开枚举并取得第一个适配器，
    /// 释放时统一关闭枚举句柄与适配器句柄，避免调用方遗漏清理。
    /// </summary>
    public sealed class BluetoothRadio : IDisposable
    {
        /// <summary>适配器枚举句柄，由 BluetoothFindFirstRadio 返回。</summary>
        private IntPtr _hRadioFind;

        /// <summary>适配器句柄，供设备枚举绑定使用。</summary>
        private IntPtr _hRadio;

        /// <summary>是否已释放，防止重复清理。</summary>
        private bool _disposed;

        /// <summary>初始化并打开本机第一个蓝牙适配器。</summary>
        /// <exception cref="InvalidOperationException">系统未检测到可用蓝牙适配器，或无法读取适配器信息时抛出。</exception>
        public BluetoothRadio()
        {
            // size 必须为结构体实际大小，否则 API 直接失败
            RadioParams radioParams = new()
            {
                size = (uint)Marshal.SizeOf<RadioParams>(),
            };

            _hRadioFind = NativeMethods.BluetoothFindFirstRadio(ref radioParams, out _hRadio);
            if (_hRadioFind == IntPtr.Zero)
            {
                throw new InvalidOperationException("系统未检测到可用蓝牙适配器。");
            }

            // BluetoothGetRadioInfo 返回 0（ERROR_SUCCESS）表示成功
            RadioInfo radioInfo = new()
            {
                size = (uint)Marshal.SizeOf<RadioInfo>(),
            };
            if (NativeMethods.BluetoothGetRadioInfo(_hRadio, ref radioInfo) != 0)
            {
                Dispose();
                throw new InvalidOperationException("无法读取蓝牙适配器信息。");
            }

            Address = radioInfo.address;
            Name = radioInfo.name;
            DeviceClass = radioInfo.deviceClass;
        }

        /// <summary>适配器蓝牙地址，仅低 6 字节有效。</summary>
        public ulong Address { get; }

        /// <summary>适配器名称，与系统设置中显示的一致。</summary>
        public string Name { get; } = string.Empty;

        /// <summary>适配器设备类别（CoD）。</summary>
        public uint DeviceClass { get; }

        /// <summary>适配器句柄，供 <see cref="BluetoothDeviceFinder"/> 绑定枚举范围。</summary>
        internal IntPtr Handle => _hRadio;

        /// <summary>关闭枚举句柄与适配器句柄；重复调用无副作用。</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_hRadioFind != IntPtr.Zero)
            {
                NativeMethods.BluetoothFindRadioClose(_hRadioFind);
                _hRadioFind = IntPtr.Zero;
            }

            if (_hRadio != IntPtr.Zero)
            {
                NativeMethods.CloseHandle(_hRadio);
                _hRadio = IntPtr.Zero;
            }
        }
    }
}
