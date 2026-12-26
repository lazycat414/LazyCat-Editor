using LazyCat.Core;
using LazyCat.Graphic;
using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{
    public class IntToBufferTypeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if(value is int i)
            {
                return ((BufferType)(ushort)i).ToString();
            }

            return BufferType.Uniform.ToString();
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return 0;
        }
    }


    public class IRTNodeToIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var node = value as IRTNode;

            if (node == null)
                return Application.Current.Resources["GeoDefault"];

            if (node.IsDir)
                return Application.Current.Resources["GeoFolder"];

            return node.RT switch
            {
                ResourceType.Material => Application.Current.Resources["GeoMaterial"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.Environment => Application.Current.Resources["GeoEnvironment"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.Texture2D => Application.Current.Resources["GeoTex2D"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.Texture2DArray => Application.Current.Resources["GeoTex3D"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.Texture3D => Application.Current.Resources["GeoTex3D"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.CubeMap => Application.Current.Resources["GeoTexCube"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.Mesh => Application.Current.Resources["GeoMesh"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.CSharpScript => Application.Current.Resources["GeoCSharpScript"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.Prefab => Application.Current.Resources["GeoPrefab"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.Scene => Application.Current.Resources["GeoScene"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.Animation => Application.Current.Resources["GeoAnimation"] ?? Application.Current.Resources["GeoDefault"],
                ResourceType.Audio => Application.Current.Resources["GeoAudio"] ?? Application.Current.Resources["GeoDefault"],
                _ => Application.Current.Resources["GeoDefault"]
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }


    public class InverseBooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool v)
            {
                return v ? Visibility.Collapsed : Visibility.Visible;
            }

            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Visibility v)
            {
                return v != Visibility.Visible;
            }

            return false;
        }
    }

    public class IRTNodeToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var node = value as IRTNode;

            if (node == null)
                return GetBrush("BrushDefault", 156, 163, 175); // 中性灰 (#9CA3AF)

            if (node.IsDir)
                return GetBrush("BrushFolder", 245, 158, 11);  // 琥珀黄 (#F59E0B)

            return node.RT switch
            {
                ResourceType.Material => GetBrush("BrushMaterial", 139, 92, 246),       // 罗兰紫 (#8B5CF6)
                ResourceType.Environment => GetBrush("BrushEnvironment", 6, 182, 212),  // 天空青 (#06B6D4)
                ResourceType.Texture2D => GetBrush("BrushTex2D", 236, 72, 153),         // 玫瑰粉 (#EC4899)
                ResourceType.Texture2DArray => GetBrush("BrushTex2D", 236, 72, 153),         // 玫瑰粉 (#EC4899)
                ResourceType.Texture3D => GetBrush("BrushTex3D", 217, 70, 239),         // 洋红紫 (#D946EF)
                ResourceType.CubeMap => GetBrush("BrushTexCube", 168, 85, 247),         // 亮紫色 (#A855F7)
                ResourceType.Mesh => GetBrush("BrushMesh", 16, 185, 129),               // 翡翠绿 (#10B981)
                ResourceType.CSharpScript => GetBrush("BrushCSharpScript", 20, 184, 166),// 薄荷绿 (#14B8A6)
                ResourceType.Prefab => GetBrush("BrushPrefab", 14, 165, 233),           // 预制蓝 (#0EA5E9)
                ResourceType.Scene => GetBrush("BrushScene", 249, 115, 22),             // 活力橙 (#F97316)
                ResourceType.Animation => GetBrush("BrushAnimation", 244, 63, 94),       // 珊瑚红 (#F43F5E)
                ResourceType.Audio => GetBrush("BrushAudio", 234, 179, 8),              // 金黄色 (#EAB308)
                _ => GetBrush("BrushDefault", 156, 163, 175)
            };
        }

        /// <summary>
        /// 安全获取画刷，若全局资源字典中存在则使用资源字典中的画刷，否则使用硬编码的备用颜色。
        /// </summary>
        private object GetBrush(string resourceKey, byte r, byte g, byte b)
        {
            // 通过将 Resources 转换为非泛型 IDictionary，可保证在 WPF 和 Avalonia 下安全检索且不会因 Key 不存在而崩溃
            if (Application.Current?.Resources is IDictionary dict && dict.Contains(resourceKey))
            {
                var resource = dict[resourceKey];
                if (resource != null)
                {
                    return resource;
                }
            }

            // 备用画刷
            return new SolidColorBrush(Color.FromRgb(r, g, b));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }
}
