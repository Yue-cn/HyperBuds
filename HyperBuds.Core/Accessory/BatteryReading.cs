namespace HyperBuds.Core.Accessory
{
    /// <summary>
    /// 一次电量读取的结果。各部件未取到数据时为 -1。
    /// </summary>
    public sealed class BatteryReading
    {
        /// <summary>左耳电量百分比，-1 表示未取到或离线。</summary>
        public int LeftPercent { get; set; } = -1;

        /// <summary>右耳电量百分比，-1 表示未取到或离线。</summary>
        public int RightPercent { get; set; } = -1;

        /// <summary>充电仓电量百分比，-1 表示未取到或离线。</summary>
        public int BoxPercent { get; set; } = -1;

        /// <summary>整体电量百分比，仅在设备未提供分路数据时使用。</summary>
        public int OverallPercent { get; set; } = -1;

        /// <summary>左耳是否在充电。</summary>
        public bool LeftCharging { get; set; }

        /// <summary>右耳是否在充电。</summary>
        public bool RightCharging { get; set; }

        /// <summary>充电仓是否在充电。</summary>
        public bool BoxCharging { get; set; }

        /// <summary>整体是否在充电。</summary>
        public bool OverallCharging { get; set; }

        /// <summary>
        /// 是否至少解析到一路有效电量。用于区分「设备上报了状态但没带电量」的情况。
        /// </summary>
        public bool HasValue =>
            LeftPercent >= 0 || RightPercent >= 0 || BoxPercent >= 0 || OverallPercent >= 0;
    }
}
