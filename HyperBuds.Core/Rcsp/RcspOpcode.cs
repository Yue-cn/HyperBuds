namespace HyperBuds.Core.Rcsp
{
    /// <summary>
    /// RCSP 命令字，取值与设备固件 / rcsp.hpp 中的 CMD_* 常量一一对应。
    /// 底层为 byte，可直接与帧中解析出的原始 opcode 互相转换。
    /// </summary>
    public enum RcspOpcode : byte
    {
        /// <summary>透传数据。</summary>
        Data = 0x01,

        /// <summary>获取设备信息（含电量属性）。</summary>
        GetTargetInfo = 0x02,

        /// <summary>重启设备。</summary>
        RebootDevice = 0x03,

        /// <summary>设置设备信息。</summary>
        SetTargetInfo = 0x08,

        /// <summary>获取设备运行信息。</summary>
        GetDeviceRunInfo = 0x09,

        /// <summary>通知通信方式。</summary>
        NotifyCommWay = 0x0A,

        /// <summary>认证通知操作。</summary>
        AuthNotifyOp = 0x0D,

        /// <summary>设备主动上报状态（电量、TWS、ANC 等）。</summary>
        ReportDeviceStatus = 0x0E,

        /// <summary>寻找设备（响铃）。</summary>
        FindDevice = 0x42,

        /// <summary>认证挑战。</summary>
        AuthCheck = 0x50,

        /// <summary>回送认证计算结果。</summary>
        AuthSendCalcResult = 0x51,

        /// <summary>设置设备配置项。</summary>
        SetDeviceConfig = 0xF2,

        /// <summary>读取设备配置项。</summary>
        GetDeviceConfig = 0xF3,

        /// <summary>设备主动通知配置变更。</summary>
        NotifyDeviceConfig = 0xF4,
    }

    /// <summary>
    /// 帧标志位低 3 位表示的业务号，对应 rcsp.hpp 中 APP_CONFIG / APP_AUTH 约定。
    /// </summary>
    public enum RcspApp : byte
    {
        /// <summary>配置业务，flags 低 3 位为 0（即 0xC0）。</summary>
        Config = 0,

        /// <summary>认证业务，flags 低 3 位为 1（即 0xC1）。</summary>
        Auth = 1,
    }
}
