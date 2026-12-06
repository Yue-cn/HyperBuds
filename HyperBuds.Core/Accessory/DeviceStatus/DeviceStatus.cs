using HyperBuds.Core.Accessory.DeviceAttr;
using HyperBuds.Core.Rcsp;

namespace HyperBuds.Core.Accessory.DeviceStatus
{
    /// <summary>
    /// 设备状态上报（CMD_REPORT_DEVICE_STATUS, 0x0E）的解析模型。
    /// 对应 bt_session.cpp 的 <c>apply_status_attrs</c>：只解释电量类属性，
    /// 其余属性保留在 <see cref="Attributes"/> 中供排查。
    /// </summary>
    /// <remarks>
    /// 注意：本类刻意不解析 STATUS_ATTR_ANC(0x04) 来更新 ANC 模式。
    /// 耳机离耳时 0x0E 会上报物理 DSP 待机值（0），即使配置项 CFG 11 仍为降噪/通透；
    /// 官方 NoiseReductionView 只以 CFG 11（0xF3/0xF4）为准，因此这里同样不采信状态上报里的 ANC 值。
    /// </remarks>
    public sealed class DeviceStatus
    {
        /// <summary>
        /// 电量与充电状态，来自 STATUS_ATTR_QUANTITY。
        /// 双字节及以上按左/右/仓分路解析，单字节按整体电量解析。
        /// </summary>
        public BatteryReading Battery { get; set; } = new();

        /// <summary>
        /// TWS 状态原始字节（STATUS_ATTR_TWS），设备未上报时为 null。
        /// 语义由固件定义，这里只保留原始值不做解释。
        /// </summary>
        public byte[]? TwsState { get; set; }

        /// <summary>
        /// 原始属性表：属性号到数据段的映射，保留下来便于排查未识别属性。
        /// </summary>
        public IReadOnlyDictionary<byte, byte[]> Attributes { get; set; } = new Dictionary<byte, byte[]>();

        /// <summary>
        /// 本次上报是否至少解析出一路有效电量，用于区分「只报了 TWS/ANC」与「带电量」。
        /// </summary>
        public bool HasValue => Battery.HasValue;

        /// <summary>
        /// 解析一帧状态上报载荷（TLV 序列）。
        /// 属性表为空或格式损坏时不抛异常，返回的模型 <see cref="HasValue"/> 为 false。
        /// </summary>
        /// <param name="payload">状态上报 payload，按 <c>[长度][属性号][数据...]</c> 排列。</param>
        /// <returns>解析出的状态模型，未识别属性保留在 <see cref="Attributes"/> 中。</returns>
        public static DeviceStatus Parse(List<byte> payload)
        {
            ArgumentNullException.ThrowIfNull(payload);
            return Parse(RcspPayload.ParseTlv(payload));
        }

        /// <summary>
        /// 解析已拆好的属性表，对应 <c>apply_status_attrs</c> 的入参形态。
        /// </summary>
        /// <param name="attributes">属性号到原始数据的映射。</param>
        /// <returns>解析出的状态模型，未识别属性保留在 <see cref="Attributes"/> 中。</returns>
        public static DeviceStatus Parse(IReadOnlyDictionary<byte, byte[]> attributes)
        {
            ArgumentNullException.ThrowIfNull(attributes);

            DeviceStatus status = new() { Attributes = attributes };

            if (attributes.TryGetValue((byte)DeviceStatusType.STATUS_ATTR_QUANTITY, out byte[]? quantity)
                && quantity.Length > 0)
            {
                // 长度 >= 2 表示分体三路（左/右/仓），单字节是整体电量，两者不能混用
                if (quantity.Length >= 2)
                {
                    // 复用 TargetInfo 的多路解码：属性 0x07 与 STATUS_ATTR_QUANTITY 的字节布局一致
                    status.Battery = DeviceAttr.DeviceAttr.ParseBattery(
                        new Dictionary<byte, byte[]> { [(byte)DeviceAttr.DeviceAttr.TargetAttrMulQuantity] = quantity });
                }
                else
                {
                    (int percent, bool charging) = DeviceAttr.DeviceAttr.DecodeBatteryByte(quantity[0]);
                    // 离线（0xFF）时 percent 为 -1，保持默认值不写入
                    if (percent >= 0)
                    {
                        status.Battery.OverallPercent = percent;
                        status.Battery.OverallCharging = charging;
                    }
                }
            }

            if (attributes.TryGetValue((byte)DeviceStatusType.STATUS_ATTR_TWS, out byte[]? tws) && tws.Length > 0)
            {
                status.TwsState = tws;
            }

            // 不解析 STATUS_ATTR_ANC：离耳时该值是物理待机值，会覆盖真实的降噪模式
            return status;
        }
    }
}
