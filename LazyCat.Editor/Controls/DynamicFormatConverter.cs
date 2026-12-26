using System.Globalization;
using System.Windows.Data;

namespace LazyCat.Editor.Controls
{
    public class DynamicFormatConverter : IMultiValueConverter
    {
        // 将 数值 + 格式 转换为显示的字符串
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length < 2)
                return string.Empty;

            var value = values[0];
            var format = values[1];

            if (value == null) return string.Empty;

            // 情况 1: 第二个参数是小数位数（如 int: 2）
            if (format is int digits && digits > 0)
            {
                return string.Format(culture, $"{{0:F{digits}}}", value);
            }

            // 情况 2: 第二个参数是完整的格式化字符串（如 "F2" 或 "{0:F2}"）
            if (format is string formatStr)
            {
                if (!formatStr.Contains("{0"))
                {
                    formatStr = $"{{0:{formatStr}}}";
                }
                return string.Format(culture, formatStr, value);
            }

            return value.ToString();
        }

        // 将用户在 TextBox 中输入的内容转回数值（用于双向绑定）
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            if (value is string text && targetTypes.Length > 0)
            {
                // 尝试把用户输入转为目标数字类型（如 double / decimal）
                if (float.TryParse(text, NumberStyles.Any, culture, out float result))
                {
                    return new object[] { result, Binding.DoNothing };
                }
            }
            return new object[] { Binding.DoNothing, Binding.DoNothing };
        }
    }
}
