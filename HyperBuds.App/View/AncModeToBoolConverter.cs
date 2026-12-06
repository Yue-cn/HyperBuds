using System.Globalization;
using System.Windows.Data;
using HyperBuds.Core.Accessory.ANC;

namespace HyperBuds.App.View
{
    /// <summary>
    /// 把 <see cref="AncMode"/> 与 bool 互转，供三个 RadioButton 的 IsChecked 绑定使用。
    /// 正向：当前模式等于 ConverterParameter 指定的模式时返回 true（选中）；
    /// 反向：RadioButton 被选中时把目标模式写回源属性，未被选中时返回 Binding.DoNothing 不干扰。
    /// </summary>
    public sealed class AncModeToBoolConverter : IValueConverter
    {
        /// <summary>
        /// 枚举 → bool。
        /// </summary>
        /// <param name="value">源值，应为 <see cref="AncMode"/>。</param>
        /// <param name="targetType">目标类型。</param>
        /// <param name="parameter">XAML 中指定的模式名，如 <c>Noise</c>。</param>
        /// <param name="culture">区域信息。</param>
        /// <returns>模式匹配时为 true。</returns>
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not AncMode mode || !Enum.TryParse(parameter?.ToString(), out AncMode expected))
            {
                return false;
            }

            return mode == expected;
        }

        /// <summary>
        /// bool → 枚举。
        /// </summary>
        /// <param name="value">RadioButton 的选中状态。</param>
        /// <param name="targetType">目标类型。</param>
        /// <param name="parameter">XAML 中指定的模式名，如 <c>Noise</c>。</param>
        /// <param name="culture">区域信息。</param>
        /// <returns>选中时返回对应模式；取消选中时返回 <see cref="Binding.DoNothing"/>，避免把模式改回默认值。</returns>
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // 同一 GroupName 下选中另一个按钮会让本按钮取消选中，
            // 此时若写回值会与刚选中的按钮互相覆盖，所以只在 true 时才回写
            if (value is not true || !Enum.TryParse(parameter?.ToString(), out AncMode mode))
            {
                return Binding.DoNothing;
            }

            return mode;
        }
    }
}
