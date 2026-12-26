using LazyCat.Base;
using System.Numerics;
using System.Windows;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{

    public partial class ColorControl : UserControl
    {
        public ColorControl()
        {
            InitializeComponent();
        }

        // 记录当前 Value 的原始类型，以便在 Slider 变化时写回相同类型
        private Type _currentValueType = typeof(Vector4);

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(object), typeof(ColorControl),
                new FrameworkPropertyMetadata(Vector4.One, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public object Value
        {
            get => GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public static readonly DependencyProperty ShowColorProperty =
            DependencyProperty.Register("ShowColor", typeof(Color), typeof(ColorControl));

        public Color ShowColor
        {
            get => (Color)GetValue(ShowColorProperty);
            set => SetValue(ShowColorProperty, value);
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var ctrl = (ColorControl)d;
            if (e.NewValue == null) return;

            ctrl._currentValueType = e.NewValue.GetType();
            ctrl.UpdateUIFromObject(e.NewValue);
        }

        private void UpdateUIFromObject(object val)
        {
            isInternalUpdating = true;

            float r = 0, g = 0, b = 0, a = 1.0f;

            if (val is Vector4 v4)
            {
                r = v4.X; g = v4.Y; b = v4.Z; a = v4.W;
            }
            else if (val is Vector3 v3)
            {
                r = v3.X; g = v3.Y; b = v3.Z; a = 1.0f;
            }
            else if (val is vec3 ve3)
            {
                r = ve3.x; g = ve3.y; b = ve3.z; a = 1.0f;
            }
            else if(val is vec4 ve4)
            {
                r = ve4.x; g = ve4.y; b = ve4.z; a = ve4.w;
            }

            // 更新 UI
            SliderR.Value = r * 255;
            SliderG.Value = g * 255;
            SliderB.Value = b * 255;
            SliderA.Value = a * 255;

            ShowColor = Color.FromArgb(ToByte(a), ToByte(r), ToByte(g), ToByte(b));

            isInternalUpdating = false;
        }

        private bool isInternalUpdating = false;
        private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (isInternalUpdating) return;

            float r = (float)SliderR.Value / 255f;
            float g = (float)SliderG.Value / 255f;
            float b = (float)SliderB.Value / 255f;
            float a = (float)SliderA.Value / 255f;

            // 根据原始类型写回数据
            if (_currentValueType == typeof(Vector3))
            {
                Value = new Vector3(r, g, b);
            }
            else if(_currentValueType==typeof(vec3))
            {
                Value = new vec3(r, g, b);
            }
            else if (_currentValueType == typeof(vec4))
            {
                Value = new vec4(r, g, b, a);
            }
            else // 默认 Vector4
            {
                Value = new Vector4(r, g, b, a);
            }

            ShowColor = Color.FromArgb(ToByte(a), ToByte(r), ToByte(g), ToByte(b));
        }

        static byte ToByte(float norm) => (byte)Math.Clamp(norm * 255, 0, 255);
    }
}
