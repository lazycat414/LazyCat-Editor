using System.Globalization;
using System.Windows.Data;

namespace LazyCat.Editor.Controls
{
    public class KeyframePositionConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 3) return 0.0;

            double time = System.Convert.ToDouble(values[0]);   // 关键帧的时间
            double scale = System.Convert.ToDouble(values[1]);  // 标尺的缩放 (Scale)
            double offset = System.Convert.ToDouble(values[2]); // 标尺的偏移 (ScrollOffset)

            return (time - offset) * scale;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
