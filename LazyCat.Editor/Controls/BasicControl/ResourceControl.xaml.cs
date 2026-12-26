using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Services.Reqs;
using System.Globalization;
using System.Security.Policy;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using ResourceType = LazyCat.Core.ResourceType;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// ResourceControl.xaml 的交互逻辑
    /// </summary>
    public partial class ResourceControl : UserControl, IHandlePaste
    {
        public ResourceControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(ResourceControl), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(LCID), typeof(ResourceControl), new FrameworkPropertyMetadata(LCID.Zero, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public static readonly DependencyProperty ThumbnailProperty = DependencyProperty.Register("Thumbnail", typeof(string), typeof(ResourceControl));

        public static readonly DependencyProperty TypeProperty = DependencyProperty.Register("Type", typeof(ResourceType), typeof(ResourceControl));

        public static readonly DependencyProperty ResNameProperty = DependencyProperty.Register("ResName", typeof(string), typeof(ResourceControl));


        public LCID Value
        {
            get => (LCID)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public string Thumbnail
        {
            get => (string)GetValue(ThumbnailProperty);
            set => SetValue(ThumbnailProperty, value);
        }


        public Visibility VisResLocate => Value.IsValid ? Visibility.Visible : Visibility.Collapsed;

        public ResourceType Type
        {
            get => (ResourceType)GetValue(TypeProperty);
            set => SetValue(TypeProperty, value);
        }

        public string ResName
        {
            get => (string)GetValue(ResNameProperty);
            set => SetValue(ResNameProperty, value);
        }

        public void OnClick(object sender, MouseButtonEventArgs e)
        {
            var re = new AssetDialog();

            re.ResourceType = Type;
            re.Owner = MainWindow.Instance;

            re.ShowDialog();

            if (re.Resource.rid.IsValid)
            {
                Value = re.Resource.rid;
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            if (!Value.IsZero)
            {
                Socket.Send(new GetResDataReq
                {
                    mode = 0,
                    rid = Value,
                    slot = 1
                });
            }
        }

        void IHandlePaste.OnPaste(object[] copy_source, KeyEventArgs e)
        {
            if (Clipboard.ContainsText())
            {
                string url = Clipboard.GetText();

                if (url?.StartsWith("res://") == true)
                {
                    if (DB.Resource.Query(url, out var r))
                    {
                        if (r.type == Type)
                        {
                            Value = r.rid;
                            e.Handled = true;
                        }
                        else
                        {
                            GlobalLogger.Warning($"Fail.The supported type is {Type}, but the input is {r.type}.");
                        }
                    }
                    else
                    {
                        GlobalLogger.Warning($"{url} not exist");
                    }
                }
            }
        }

        object[] IHandlePaste.OnCopy(KeyEventArgs e)
        {
            return [];
        }

        private void Reset(object sender, RoutedEventArgs e)
        {
            Value = LCID.Zero;
        }

        private void UserControl_PreviewDrop(object sender, DragEventArgs e)
        {
            if (e.Data.TryGetData<RResource>(out var r))
            {
                if (r.type == Type)
                {
                    Value = r.rid;
                }
            }
        }
    }

    /// <summary>
    /// 资源类型到显隐性的转换器
    /// </summary>
    public class ResourceTypeToVisibilityConverter : IValueConverter
    {
        public bool IsInverse { get; set; }

        static readonly ResourceType[] TS = [ResourceType.Texture2D, ResourceType.Image2D, ResourceType.Texture2DArray, ResourceType.CubeMap];

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ResourceType type)
            {
                // 定义属于图像类型的枚举值（可根据需要添加，例如 Texture2D, Image2D 等）
                bool isImage = TS.Contains(type);

                if (IsInverse)
                {
                    return isImage ? Visibility.Collapsed : Visibility.Visible;
                }
                return isImage ? Visibility.Visible : Visibility.Collapsed;
            }
            return IsInverse ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 资源类型到矢量路径数据的转换器
    /// </summary>
    public class ResourceTypeToGeometryConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ResourceType type)
            {
                string key = type switch
                {
                    ResourceType.Mesh => "GeoMesh",
                    ResourceType.Texture1D => "GeoTex2D",
                    ResourceType.Texture2D => "GeoTex2D",
                    ResourceType.Texture3D => "GeoTex3D",
                    ResourceType.CubeMap => "GeoTexCube",
                    ResourceType.Material => "GeoMaterial",
                    ResourceType.Environment => "GeoEnvironment",
                    ResourceType.CSharpScript => "GeoCSharpScript",
                    _ => "GeoDefault"
                };

                if (Application.Current.Resources[key] is System.Windows.Media.Geometry geo)
                {
                    return geo;
                }
            }
            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}