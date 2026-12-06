using HyperBuds.Core.Rcsp;
using System;
using System.Collections.Generic;
using System.Text;

namespace HyperBuds.Core.Accessory.DeviceAttr
{
    public sealed class DeviceAttr
    {
        /// <summary>TargetInfo 属性：设备名称。</summary>
        public const byte TargetAttrName = 0x00;

        /// <summary>TargetInfo 属性：固件版本。</summary>
        public const byte TargetAttrFirmware = 0x01;

        /// <summary>TargetInfo 属性：整体电量单字节。</summary>
        public const byte TargetAttrQuantity = 0x02;

        /// <summary>TargetInfo 属性：厂商/产品 ID，前两字节 VID、后两字节 PID。</summary>
        public const byte TargetAttrVendorId = 0x03;

        /// <summary>TargetInfo 属性：UBOOT 版本。</summary>
        public const byte TargetAttrUBootVersion = 0x06;

        /// <summary>TargetInfo 属性：左/右/仓多路电量。</summary>
        public const byte TargetAttrMulQuantity = 0x07;

        /// <summary>TargetInfo 属性：编解码类型。</summary>
        public const byte TargetAttrCodec = 0x08;

        /// <summary>TargetInfo 属性：颜色类型。</summary>
        public const byte TargetAttrColor = 0x0D;

        /// <summary>状态上报属性：电量，多路或整体单字节，对应 rcsp.hpp 的 STATUS_ATTR_QUANTITY。</summary>
        public const byte StatusAttrQuantity = 0x00;




        /// <summary>设备名称（TargetInfo 属性 0x00），未上报时为 null。</summary>
        public string? DeviceName { get; set; }

        /// <summary>固件版本（属性 0x01），按半字节展开成四段版本号，未上报时为 null。</summary>
        public string? FirmwareVersion { get; set; }

        /// <summary>UBOOT 版本（属性 0x06），格式同固件版本，未上报时为 null。</summary>
        public string? UBootVersion { get; set; }

        /// <summary>厂商 ID（属性 0x03 前两字节大端），未上报时为 -1。</summary>
        public int VendorId { get; set; } = -1;

        /// <summary>产品 ID（属性 0x03 后两字节大端），未上报时为 -1。</summary>
        public int ProductId { get; set; } = -1;

        /// <summary>编解码类型（属性 0x08），未上报时为 -1。</summary>
        public int CodecType { get; set; } = -1;

        /// <summary>颜色类型（属性 0x0D），未上报时为 -1。</summary>
        public int ColorType { get; set; } = -1;

        /// <summary>
        /// 电量与充电状态，来自属性 0x02（整体）与 0x07（左/右/仓）。
        /// </summary>
        public BatteryReading Battery { get; set; } = new();

        /// <summary>
        /// 原始属性表：属性号到未解释字节的映射，保留下来便于排查未识别属性。
        /// </summary>
        public IReadOnlyDictionary<byte, byte[]> Attributes { get; set; } = new Dictionary<byte, byte[]>();

        /// <summary>
        /// 本次应答是否至少解析出一个有效字段，用于区分「设备拒绝或超时」与「真的读到了信息」。
        /// </summary>
        public bool HasValue =>
            DeviceName != null
            || FirmwareVersion != null
            || UBootVersion != null
            || VendorId >= 0
            || ProductId >= 0
            || CodecType >= 0
            || ColorType >= 0
            || Battery.HasValue;

        /// <summary>
        /// 把 TargetInfo 应答的属性表整理成统一的 <see cref="TargetInfo"/> 模型。
        /// 属性表为空时不抛异常，返回的模型 <see cref="TargetInfo.HasValue"/> 为 false。
        /// </summary>
        /// <param name="attributes">属性号到原始数据的映射。</param>
        /// <returns>组装好的设备信息模型，未识别属性保留在 <see cref="TargetInfo.Attributes"/> 中。</returns>
        public static DeviceAttr Parse(List<byte> payload)
            => Parse(RcspPayload.ParseTlv(payload));

        /// <summary>
        /// 把 TargetInfo 应答的属性表整理成统一的 <see cref="TargetInfo"/> 模型。
        /// 属性表为空时不抛异常，返回的模型 <see cref="TargetInfo.HasValue"/> 为 false。
        /// </summary>
        /// <param name="attributes">属性号到原始数据的映射。</param>
        /// <returns>组装好的设备信息模型，未识别属性保留在 <see cref="TargetInfo.Attributes"/> 中。</returns>
        public static DeviceAttr Parse(IReadOnlyDictionary<byte, byte[]> attributes)
        {
            DeviceAttr info = new() { Attributes = attributes };

            if (attributes.TryGetValue(TargetAttrName, out byte[]? name) && name.Length > 0)
            {
                info.DeviceName = DecodeText(name);
            }

            if (attributes.TryGetValue(TargetAttrFirmware, out byte[]? firmware) && firmware.Length > 0)
            {
                info.FirmwareVersion = DecodeVersion(firmware);
            }

            if (attributes.TryGetValue(TargetAttrUBootVersion, out byte[]? uboot) && uboot.Length > 0)
            {
                info.UBootVersion = DecodeVersion(uboot);
            }

            // 厂商/产品 ID 是 4 字节大端；长度不足说明设备只回了部分 ID，保持 -1 不做猜测
            if (attributes.TryGetValue(TargetAttrVendorId, out byte[]? vendor) && vendor.Length >= 4)
            {
                info.VendorId = (vendor[0] << 8) | vendor[1];
                info.ProductId = (vendor[2] << 8) | vendor[3];
            }

            if (attributes.TryGetValue(TargetAttrCodec, out byte[]? codec) && codec.Length > 0)
            {
                info.CodecType = codec[0];
            }

            if (attributes.TryGetValue(TargetAttrColor, out byte[]? color) && color.Length > 0)
            {
                info.ColorType = color[0];
            }

            info.Battery = ParseBattery(attributes);
            return info;
        }

        public static BatteryReading ParseBattery(IReadOnlyDictionary<byte, byte[]> attributes)
        {
            BatteryReading reading = new();

            // 优先多路电量，可区分左右耳与充电仓
            if (attributes.TryGetValue(TargetAttrMulQuantity, out byte[]? multi) && multi.Length > 0)
            {
                (reading.LeftPercent, reading.LeftCharging) = DecodeBatteryByte(multi[0]);
                if (multi.Length >= 2)
                {
                    (reading.RightPercent, reading.RightCharging) = DecodeBatteryByte(multi[1]);
                }

                if (multi.Length >= 3)
                {
                    (reading.BoxPercent, reading.BoxCharging) = DecodeBatteryByte(multi[2]);
                }
            }

            if (attributes.TryGetValue(TargetAttrQuantity, out byte[]? overall) && overall.Length > 0)
            {
                (int percent, bool charging) = DecodeBatteryByte(overall[0]);
                if (percent >= 0)
                {
                    reading.OverallPercent = percent;
                    reading.OverallCharging = charging;
                }
            }

            return reading;
        }

        /// <summary>
        /// 解析设备状态上报（0x0E）中的电量部分。
        /// 电量走 STATUS_ATTR_QUANTITY(0x00)，而非 TargetInfo 的 TARGET_ATTR_QUANTITY(0x02)，两者不能混用。
        /// </summary>
        /// <param name="payload">状态上报 payload，按 TLV 排列。</param>
        /// <returns>电量结果；上报中不含电量时 <see cref="BatteryReading.HasValue"/> 为 false。</returns>
        public static BatteryReading ParseStatus(List<byte> payload)
        {
            BatteryReading reading = new();
            Dictionary<byte, byte[]> attributes = RcspPayload.ParseTlv(payload);

            if (!attributes.TryGetValue(StatusAttrQuantity, out byte[]? quantity) || quantity.Length == 0)
            {
                return reading;
            }

            // 长度 >= 2 表示分体三路（左/右/仓），与 apply_status_attrs 的判断一致
            if (quantity.Length >= 2)
            {
                (reading.LeftPercent, reading.LeftCharging) = DecodeBatteryByte(quantity[0]);
                (reading.RightPercent, reading.RightCharging) = DecodeBatteryByte(quantity[1]);
                if (quantity.Length >= 3)
                {
                    (reading.BoxPercent, reading.BoxCharging) = DecodeBatteryByte(quantity[2]);
                }
            }
            else
            {
                // 单字节是整体电量，不是左耳，这里不能当作分路处理
                (int percent, bool charging) = DecodeBatteryByte(quantity[0]);
                if (percent >= 0)
                {
                    reading.OverallPercent = percent;
                    reading.OverallCharging = charging;
                }
            }

            return reading;
        }

        /// <summary>
        /// 解码单字节电量：bit7 为充电标志，低 7 位为百分比。
        /// </summary>
        /// <param name="raw">原始字节。</param>
        /// <returns>百分比（-1 表示不可用）与充电状态。</returns>
        public static (int Percent, bool Charging) DecodeBatteryByte(byte raw)
        {
            // 0xFF 表示该部件离线（例如耳机在仓内）
            if (raw == 0xFF)
            {
                return (-1, false);
            }

            int percent = raw & 0x7F;

            // 超过 100 视为异常值，按不可用处理
            if (percent > 100)
            {
                return (-1, false);
            }

            return (percent, (raw & 0x80) != 0);
        }

        /// <summary>
        /// 把可见字符串属性解码为文本，去掉末尾的 0 终止符与空格。
        /// </summary>
        /// <param name="value">原始字节。</param>
        /// <returns>去除终止符后的文本；全为空时返回 null。</returns>
        private static string? DecodeText(byte[] value)
        {
            string text = System.Text.Encoding.UTF8.GetString(value).TrimEnd('\0', ' ');
            return text.Length > 0 ? text : null;
        }

        /// <summary>
        /// 把版本号属性按半字节展开，例如 <c>10 50</c> 解读为 <c>1.0.5.0</c>，与设备 App 显示一致。
        /// </summary>
        /// <param name="value">原始字节，超过两字节的部分会被忽略。</param>
        /// <returns>点分版本号；字节为空时返回 null。</returns>
        private static string? DecodeVersion(byte[] value)
        {
            // 版本号只取前两字节，多余字节通常是填充
            ReadOnlySpan<byte> bytes = value.AsSpan(0, Math.Min(value.Length, 2));
            if (bytes.Length == 0)
            {
                return null;
            }

            List<string> parts = [];
            foreach (byte b in bytes)
            {
                parts.Add((b >> 4).ToString());
                parts.Add((b & 0x0F).ToString());
            }

            return string.Join('.', parts);
        }
    }
}
