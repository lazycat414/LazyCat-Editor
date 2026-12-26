using LazyCat.Core;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using static LazyCat.Editor.MainWindow;
using Geometry = System.Windows.Media.Geometry;

namespace LazyCat.Editor.Controls
{
    public partial class ObjectRefControl : UserControl, IHandlePaste
    {
        public ObjectRefControl()
        {
            InitializeComponent();
        }

        #region Dependency Properties

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value),
            typeof(ObjectRef),
            typeof(ObjectRefControl),
            new FrameworkPropertyMetadata(default(ObjectRef)));

        public ObjectRef Value
        {
            get => (ObjectRef)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        #endregion

        //private void OnPreviewDragOver(object sender, DragEventArgs e)
        //{
        //    if (e.Data.GetDataPresent(typeof(SceneHierarchyNode)))
        //    {
        //        e.Effects = DragDropEffects.Link;
        //        e.Handled = true;
        //    }
        //    else
        //    {
        //        e.Effects = DragDropEffects.None;
        //    }
        //}

        //private void OnDrop(object sender, DragEventArgs e)
        //{
        //    if (e.Data.GetDataPresent(typeof(List<SceneHierarchyNode>)))
        //    {
        //        if (e.Data.TryGetData<List<SceneHierarchyNode>>(out var l))
        //        {
        //            if(l?.Count>0)
        //            {
        //                var r = l[0];

        //                var t = Value;
        //                t.node_id = r.node_id;
        //                Value = t;

        //                e.Handled = true;
        //            }

        //        }
        //    }
        //}

        void IHandlePaste.OnPaste(object[] copy_source, KeyEventArgs e)
        {
            if (copy_source == null) return;

            if (copy_source.Length > 0 && copy_source[0] is SceneHierarchyNode n)
            {
                var t = Value;
                t.node_id = n.node_id;
                Value = t;

                e.Handled = true;
            }
        }

        object[] IHandlePaste.OnCopy(KeyEventArgs e)
        {
            return [];
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            var t = Value;
            t.node_id = LCID.Zero;
            t.component_id = LCID.Zero;
            Value = t;
        }
    }

    #region Converters

    /// <summary>
    /// 判断 ObjectRef 是否为空，并输出显示文本
    /// </summary>
    public class ObjectRefStatusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ObjectRef objRef)
            {
                bool isEmpty = objRef.node_id.IsZero && objRef.component_id.IsZero;
                if (isEmpty)
                {
                    return "None";
                }

                // 如果不为空，优先显示 Node ID 或 Component ID 标识（有具体 Name 属性也可在此拓展）
                return objRef.component_id.IsValid
                    ? $"Component ({objRef.component_id})"
                    : $"Node ({objRef.node_id})";
            }

            return "None";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }

    /// <summary>
    /// 根据 ObjectRef 是否为空返回图标填充颜色（空：灰色；有值：绿色/蓝色）
    /// </summary>
    public class ObjectRefStatusToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ObjectRef objRef)
            {
                bool isEmpty = objRef.node_id.IsZero && objRef.component_id.IsZero;
                if (!isEmpty)
                {
                    // 已赋值状态图标颜色 (亮绿色)
                    return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4CAF50"));
                }
            }

            // 空值状态图标颜色 (深灰色)
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#888888"));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }

    /// <summary>
    /// 根据 ObjectRef.type 映射矢量图标 (Path Data)
    /// </summary>
    public class ObjectTypeToGeometryConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string typeName && !string.IsNullOrEmpty(typeName))
            {
                // 根据传入的类型名称决定 Resource Key
                string key = typeName switch
                {
                    "Node" => "GeoNode",
                    "Transform" => "GeoTransform",
                    "Camera" => "GeoCamera",
                    "MeshRenderer" => "GeoMesh",
                    "Light" => "GeoLight",
                    _ => "GeoDefaultObject" // 默认图标 Key
                };

                if (Application.Current.TryFindResource(key) is Geometry geo)
                {
                    return geo;
                }
            }

            // 如果找不到，尝试返回全局默认图标
            return Application.Current.TryFindResource("GeoDefaultObject") as Geometry;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }

    #endregion
}