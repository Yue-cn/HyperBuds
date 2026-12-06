namespace HyperBuds.Core.Accessory
{
    /// <summary>
    /// 可通过 CMD_GET_DEVICE_CONFIG 主动查询的配置项 id，取值对应 rcsp.hpp 的 CFG_* 常量。
    /// 与 <see cref="DeviceConfig.DeviceConfig.FormatConfigType(ushort)"/> 中的映射保持一致，
    /// 新增配置项时两处需同步维护。
    /// </summary>
    public enum QueryConfigType : ushort
    {
        /// <summary>音频模式，对应 CFG_AUDIO_MODE。</summary>
        AudioMode = 1,

        /// <summary>自定义敲击，对应 CFG_KEY_FUNCTION。</summary>
        KeyFunction = 2,

        /// <summary>自动接听，对应 CFG_AUTO_ANSWER。</summary>
        AutoAnswer = 3,

        /// <summary>双设备连接，对应 CFG_TWO_DEVICE。</summary>
        TwoDevice = 4,

        /// <summary>佩戴检测，对应 CFG_WEAR_DETECTION。</summary>
        WearDetection = 5,

        /// <summary>佩戴聆听，对应 CFG_WEAR_LISTEN。</summary>
        WearListen = 6,

        /// <summary>EQ 模式，对应 CFG_EQ_MODE。</summary>
        EqMode = 7,

        /// <summary>查找设备，对应 CFG_FIND_DEVICE。</summary>
        FindDevice = 9,

        /// <summary>降噪模式，对应 CFG_NOISE_MODE，取值为 ANC_MODE_*。</summary>
        NoiseMode = 10,

        /// <summary>降噪档位，对应 CFG_NOISE_LEVEL。</summary>
        NoiseLevel = 11,

        /// <summary>防丢提醒，对应 CFG_LOSE_WARNING。</summary>
        LoseWarning = 12,

        /// <summary>通话聆听，对应 CFG_CALL_LISTEN。</summary>
        CallListen = 13,

        /// <summary>空间音频开关，对应 CFG_SPATIAL_AUDIO_ENABLE。</summary>
        SpatialAudioEnable = 29,

        /// <summary>空间音频配置，对应 CFG_SPATIAL_AUDIO_CONFIG。</summary>
        SpatialAudioConfig = 30,

        /// <summary>虚拟环绕，对应 CFG_VIRTUAL_SURROUND。</summary>
        VirtualSurround = 36,

        /// <summary>自适应降噪，对应 CFG_AUTO_NOISE，关闭后才能手动设置降噪档位。</summary>
        AutoNoise = 37,

        /// <summary>耳机序列号，对应 CFG_SERIAL_NUMBER，值为可见 ASCII 串。</summary>
        SerialNumber = 39,

        /// <summary>自适应感知，对应 CFG_ADAPTIVE_PERCEPTION。</summary>
        AdaptivePerception = 41,

        /// <summary>低延迟，对应 CFG_LOW_LATENCY。</summary>
        LowLatency = 47,

        /// <summary>场景渲染，对应 CFG_SCENE_RENDER。</summary>
        SceneRender = 54,

        /// <summary>自定义 EQ，对应 CFG_CUSTOM_EQ。</summary>
        CustomEq = 55,

        /// <summary>空间音频提示音，对应 CFG_SPATIAL_AUDIO_NOTIFY。</summary>
        SpatialAudioNotify = 58,

        /// <summary>个性化降噪，对应 CFG_PERSONAL_NOISE。</summary>
        PersonalNoise = 59,

        /// <summary>耳机版本，对应 CFG_FIRMWARE_VERSION。</summary>
        FirmwareVersion = 71,

        /// <summary>自适应音量，对应 CFG_AUTO_VOLUME。</summary>
        AutoVolume = 72,

        /// <summary>蓝牙信息，对应 CFG_BT_INFO，值为 MAC(6 字节) + 名称。</summary>
        BluetoothInfo = 74,

        /// <summary>双连接同步，对应 CFG_TWO_DEVICE_SYNC。</summary>
        TwoDeviceSync = 126,
    }
}
