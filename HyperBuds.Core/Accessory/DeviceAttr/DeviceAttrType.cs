namespace HyperBuds.Core.Accessory.DeviceAttr
{
    /// <summary>
    /// 设备属性 ID，对应 rcsp.hpp 的 TARGET_ATTR_* 常量。
    /// 该值用于 CMD_GET_TARGET_INFO / CMD_SET_TARGET_INFO 载荷的 TLV 类型字段。
    /// </summary>
    public enum DeviceAttrType : byte
    {
        /// <summary>设备名称，对应 TARGET_ATTR_NAME，载荷为 UTF-8 字符串。</summary>
        Name = 0x00,

        /// <summary>固件版本，对应 TARGET_ATTR_VERSION，载荷为版本号字节序列。</summary>
        Version = 0x01,

        /// <summary>电量，对应 TARGET_ATTR_QUANTITY，各分路电量以 TLV 子项上报。</summary>
        Quantity = 0x02,

        /// <summary>厂商 ID 与产品 ID，对应 TARGET_ATTR_VID_PID，VID 在前、PID 在后。</summary>
        VidPid = 0x03,

        /// <summary>UBOOT 版本，对应 TARGET_ATTR_UBOOT_VER。</summary>
        UBootVersion = 0x06,

        /// <summary>多路电量，对应 TARGET_ATTR_MUL_QUANTITY，用于左右耳与充电仓分别上报。</summary>
        MultipleQuantity = 0x07,

        /// <summary>编解码类型，对应 TARGET_ATTR_CODEC_TYPE，标识当前音频编码格式。</summary>
        CodecType = 0x08,

        /// <summary>配色类型，对应 TARGET_ATTR_COLOR_TYPE，标识耳机颜色款式。</summary>
        ColorType = 0x0D,
    }
}
