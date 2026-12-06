namespace HyperBuds.Core.Accessory.ANC
{
    /// <summary>
    /// ANC（主动降噪）模式，取值对应 rcsp.hpp 的 ANC_MODE_* 常量。
    /// </summary>
    public enum AncMode : byte
    {
        /// <summary>关闭降噪，对应 ANC_MODE_CLOSE。</summary>
        Close = 0,

        /// <summary>主动降噪，对应 ANC_MODE_NOISE。</summary>
        Noise = 1,

        /// <summary>通透模式，对应 ANC_MODE_TRANSPARENT。</summary>
        Transparent = 2,
    }

    /// <summary>
    /// ANC 档位。降噪与通透共用同一枚举：0/1/2 分别对应降噪的浅/中/深、
    /// 通透的标准/人声增强/环境增强，语义由当前 <see cref="AncMode"/> 决定。
    /// </summary>
    public enum AncLevel : byte
    {
        /// <summary>降噪：浅（ANC_LEVEL_BALANCE）；通透：标准（TRANS_LEVEL_STANDARD）。</summary>
        Low = 1,

        /// <summary>降噪：中（ANC_LEVEL_MILD）；通透：人声增强（TRANS_LEVEL_VOCAL）。</summary>
        Medium = 0,

        /// <summary>降噪：深（ANC_LEVEL_DEEP）；通透：环境增强（TRANS_LEVEL_ENV）。</summary>
        High = 2,
    }
}
