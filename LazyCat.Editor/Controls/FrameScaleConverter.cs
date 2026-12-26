using System.Globalization;
using System.Windows.Data;

namespace LazyCat.Editor.Controls
{
    public class FrameScaleConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length >= 2)
            {
                double frame = System.Convert.ToDouble(values[0]);
                double scale = System.Convert.ToDouble(values[1]);
                return frame * scale;
            }
            return 0.0;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 计算整条轨道 Canvas 的水平平移偏移量：-ScrollOffset * Scale
    /// </summary>
    public class ScrollOffsetConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length >= 2)
            {
                double scrollOffset = System.Convert.ToDouble(values[0]);
                double scale = System.Convert.ToDouble(values[1]);
                return -scrollOffset * scale;
            }
            return 0.0;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
