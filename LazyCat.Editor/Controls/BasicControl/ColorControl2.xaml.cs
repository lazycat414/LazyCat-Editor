using LazyCat.Base;
using System;
using System.Collections.ObjectModel;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{
    public partial class ColorControl2 : UserControl,IHandlePaste
    {
        // 静态字段：全局共享的最近使用颜色列表（最大存储10个，不需要持久化）
        private const int MaxRecentColors = 10;
        public static ObservableCollection<Color> RecentColors { get; } = new ObservableCollection<Color>()
        {
            Colors.White, Colors.Black, Colors.Red, Colors.Green, Colors.Blue, Colors.Yellow
        };

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(ColorControl2), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        // 实例属性供 XAML 绑定
        public ObservableCollection<Color> RecentColorsList => RecentColors;

        // 标记当前 Value 的原始类型，以便在 Slider/Canvas 变化时写回相同类型
        private Type _currentValueType = typeof(Vector4);
        private bool _isInternalUpdating = false;
        private bool _isDraggingSv = false;

        #region Dependency Properties

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(object), typeof(ColorControl2),
                new FrameworkPropertyMetadata(Vector4.One, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public object Value
        {
            get => GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public static readonly DependencyProperty ShowColorProperty =
            DependencyProperty.Register(nameof(ShowColor), typeof(Color), typeof(ColorControl2), new PropertyMetadata(Colors.White));

        public Color ShowColor
        {
            get => (Color)GetValue(ShowColorProperty);
            set => SetValue(ShowColorProperty, value);
        }

        // RGBA 滑块绑定属性
        public static readonly DependencyProperty RedProperty =
            DependencyProperty.Register(nameof(Red), typeof(byte), typeof(ColorControl2), new PropertyMetadata((byte)255, OnRGBChanged));

        public byte Red
        {
            get => (byte)GetValue(RedProperty);
            set => SetValue(RedProperty, value);
        }

        public static readonly DependencyProperty GreenProperty =
            DependencyProperty.Register(nameof(Green), typeof(byte), typeof(ColorControl2), new PropertyMetadata((byte)255, OnRGBChanged));

        public byte Green
        {
            get => (byte)GetValue(GreenProperty);
            set => SetValue(GreenProperty, value);
        }

        public static readonly DependencyProperty BlueProperty =
            DependencyProperty.Register(nameof(Blue), typeof(byte), typeof(ColorControl2), new PropertyMetadata((byte)255, OnRGBChanged));

        public byte Blue
        {
            get => (byte)GetValue(BlueProperty);
            set => SetValue(BlueProperty, value);
        }

        public static readonly DependencyProperty AlphaProperty =
            DependencyProperty.Register(nameof(Alpha), typeof(byte), typeof(ColorControl2), new PropertyMetadata((byte)255, OnRGBChanged));

        public byte Alpha
        {
            get => (byte)GetValue(AlphaProperty);
            set => SetValue(AlphaProperty, value);
        }

        // HSV 画布及滑块相关属性
        public static readonly DependencyProperty HueProperty =
            DependencyProperty.Register(nameof(Hue), typeof(double), typeof(ColorControl2), new PropertyMetadata(0.0, OnHSVChanged));

        public double Hue
        {
            get => (double)GetValue(HueProperty);
            set => SetValue(HueProperty, value);
        }

        public static readonly DependencyProperty SaturationProperty =
            DependencyProperty.Register(nameof(Saturation), typeof(double), typeof(ColorControl2), new PropertyMetadata(0.0, OnHSVChanged));

        public double Saturation
        {
            get => (double)GetValue(SaturationProperty);
            set => SetValue(SaturationProperty, value);
        }

        public static readonly DependencyProperty BrightnessProperty =
            DependencyProperty.Register(nameof(Brightness), typeof(double), typeof(ColorControl2), new PropertyMetadata(1.0, OnHSVChanged));

        public double Brightness
        {
            get => (double)GetValue(BrightnessProperty);
            set => SetValue(BrightnessProperty, value);
        }

        public static readonly DependencyProperty HexValueProperty =
            DependencyProperty.Register(nameof(HexValue), typeof(string), typeof(ColorControl2), new PropertyMetadata("#FFFFFFFF", OnHexChanged));

        public string HexValue
        {
            get => (string)GetValue(HexValueProperty);
            set => SetValue(HexValueProperty, value);
        }

        // 仅在面板视觉展现时使用的辅助色属性
        public static readonly DependencyProperty HueColorProperty =
            DependencyProperty.Register(nameof(HueColor), typeof(Color), typeof(ColorControl2), new PropertyMetadata(Colors.Red));

        public Color HueColor
        {
            get => (Color)GetValue(HueColorProperty);
            set => SetValue(HueColorProperty, value);
        }

        public static readonly DependencyProperty OpaqueColorProperty =
            DependencyProperty.Register(nameof(OpaqueColor), typeof(Color), typeof(ColorControl2), new PropertyMetadata(Colors.White));

        public Color OpaqueColor
        {
            get => (Color)GetValue(OpaqueColorProperty);
            set => SetValue(OpaqueColorProperty, value);
        }

        #endregion

        public ColorControl2()
        {
            InitializeComponent();
        }

        #region DP Event Handlers (属性更改回调入口)

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ColorControl2 ctrl && e.NewValue != null)
            {
                ctrl._currentValueType = e.NewValue.GetType();
                ctrl.UpdateUIFromObject(e.NewValue);
            }
        }

        private static void OnRGBChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ColorControl2 ctrl) ctrl.WritebackFromRGBA();
        }

        private static void OnHSVChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ColorControl2 ctrl) ctrl.WritebackFromHSV();
        }

        private static void OnHexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ColorControl2 ctrl) ctrl.WritebackFromHex();
        }

        #endregion

        #region Recent Colors Management (最近颜色管理)

        public static void AddRecentColor(Color color)
        {
            // 如果列表中已存在相同颜色，先移除旧位置
            for (int i = 0; i < RecentColors.Count; i++)
            {
                if (RecentColors[i] == color)
                {
                    RecentColors.RemoveAt(i);
                    break;
                }
            }

            // 插入到最前面
            RecentColors.Insert(0, color);

            // 移除超出容量上限的末尾项
            while (RecentColors.Count > MaxRecentColors)
            {
                RecentColors.RemoveAt(RecentColors.Count - 1);
            }
        }

        // 面板关闭时，将最终选定的颜色记录到最近列表
        private void Popup_Closed(object sender, EventArgs e)
        {
            AddRecentColor(ShowColor);
        }

        // 点击最近颜色块，应用颜色
        private void RecentColorBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is Color color)
            {
                ApplyColor(color);
                AddRecentColor(color); // 移动到最前
            }
        }

        private void ApplyColor(Color color)
        {
            Red = color.R;
            Green = color.G;
            Blue = color.B;
            Alpha = color.A;
            WritebackFromRGBA();
        }

        #endregion

        #region Core Sync Methods (核心状态双向同步逻辑)

        private void UpdateUIFromObject(object val)
        {
            if (_isInternalUpdating) return;
            _isInternalUpdating = true;

            try
            {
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
                else if (val is vec4 ve4)
                {
                    r = ve4.x; g = ve4.y; b = ve4.z; a = ve4.w;
                }

                Red = (byte)Math.Clamp(r * 255.0, 0, 255);
                Green = (byte)Math.Clamp(g * 255.0, 0, 255);
                Blue = (byte)Math.Clamp(b * 255.0, 0, 255);
                Alpha = (byte)Math.Clamp(a * 255.0, 0, 255);

                var color = Color.FromArgb(ToByte(a), ToByte(r), ToByte(g), ToByte(b));
                ShowColor = color;

                ColorToHSV(color, out double h, out double s, out double v);
                Hue = h;
                Saturation = s;
                Brightness = v;

                HueColor = ColorFromHSV(h, 1.0, 1.0);
                OpaqueColor = Color.FromRgb(color.R, color.G, color.B);

                HexValue = ColorToRgbaHex(color);

                UpdateThumbPosition();
            }
            finally
            {
                _isInternalUpdating = false;
            }
        }

        private void WritebackFromRGBA()
        {
            if (_isInternalUpdating) return;
            _isInternalUpdating = true;

            try
            {
                float r = (float)(Red / 255.0);
                float g = (float)(Green / 255.0);
                float b = (float)(Blue / 255.0);
                float a = (float)(Alpha / 255.0);

                WriteToValueProperty(r, g, b, a);

                var color = Color.FromArgb(ToByte(a), ToByte(r), ToByte(g), ToByte(b));
                ShowColor = color;

                ColorToHSV(color, out double h, out double s, out double v);
                Hue = h;
                Saturation = s;
                Brightness = v;

                HueColor = ColorFromHSV(h, 1.0, 1.0);
                OpaqueColor = Color.FromRgb(color.R, color.G, color.B);
                HexValue = ColorToRgbaHex(color);

                UpdateThumbPosition();
            }
            finally
            {
                _isInternalUpdating = false;
            }
        }

        private void WritebackFromHSV()
        {
            if (_isInternalUpdating) return;
            _isInternalUpdating = true;

            try
            {
                Color color = ColorFromHSV(Hue, Saturation, Brightness, (byte)Alpha);
                float r = color.R / 255f;
                float g = color.G / 255f;
                float b = color.B / 255f;
                float a = color.A / 255f;

                WriteToValueProperty(r, g, b, a);

                ShowColor = color;
                Red = color.R;
                Green = color.G;
                Blue = color.B;

                HueColor = ColorFromHSV(Hue, 1.0, 1.0);
                OpaqueColor = Color.FromRgb(color.R, color.G, color.B);
                HexValue = ColorToRgbaHex(color);

                UpdateThumbPosition();
            }
            finally
            {
                _isInternalUpdating = false;
            }
        }

        private void WritebackFromHex()
        {
            if (_isInternalUpdating) return;
            _isInternalUpdating = true;

            try
            {
                if (TryParseRgbaHex(HexValue, out Color color))
                {
                    float r = color.R / 255f;
                    float g = color.G / 255f;
                    float b = color.B / 255f;
                    float a = color.A / 255f;

                    WriteToValueProperty(r, g, b, a);

                    ShowColor = color;
                    Red = color.R;
                    Green = color.G;
                    Blue = color.B;
                    Alpha = color.A;

                    ColorToHSV(color, out double h, out double s, out double v);
                    Hue = h;
                    Saturation = s;
                    Brightness = v;

                    HueColor = ColorFromHSV(h, 1.0, 1.0);
                    OpaqueColor = Color.FromRgb(color.R, color.G, color.B);

                    HexValue = ColorToRgbaHex(color);

                    UpdateThumbPosition();
                }
                else
                {
                    HexValue = ColorToRgbaHex(ShowColor);
                }
            }
            catch
            {
                HexValue = ColorToRgbaHex(ShowColor);
            }
            finally
            {
                _isInternalUpdating = false;
            }
        }

        private void WriteToValueProperty(float r, float g, float b, float a)
        {
            if (_currentValueType == typeof(Vector3))
            {
                Value = new Vector3(r, g, b);
            }
            else if (_currentValueType == typeof(vec3))
            {
                Value = new vec3(r, g, b);
            }
            else if (_currentValueType == typeof(vec4))
            {
                Value = new vec4(r, g, b, a);
            }
            else
            {
                Value = new Vector4(r, g, b, a);
            }
        }

        #endregion

        #region HSV Canvas Interaction (画布鼠标拖动交互)

        private void SvCanvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                _isDraggingSv = true;
                SvCanvas.CaptureMouse();
                UpdateSvFromMouse(e.GetPosition(SvCanvas));
            }
        }

        private void SvCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingSv)
            {
                UpdateSvFromMouse(e.GetPosition(SvCanvas));
            }
        }

        private void SvCanvas_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingSv)
            {
                SvCanvas.ReleaseMouseCapture();
                _isDraggingSv = false;
            }
        }

        private void UpdateSvFromMouse(Point pos)
        {
            double w = SvCanvas.ActualWidth;
            double h = SvCanvas.ActualHeight;

            if (w <= 0 || h <= 0) return;

            double x = Math.Max(0, Math.Min(pos.X, w));
            double y = Math.Max(0, Math.Min(pos.Y, h));

            Saturation = x / w;
            Brightness = 1.0 - (y / h);

            WritebackFromHSV();
        }

        private void UpdateThumbPosition()
        {
            if (SvCanvas == null || SvThumb == null) return;

            double x = Saturation * SvCanvas.ActualWidth;
            double y = (1.0 - Brightness) * SvCanvas.ActualHeight;

            Canvas.SetLeft(SvThumb, x);
            Canvas.SetTop(SvThumb, y);
        }

        private void SvCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateThumbPosition();
        }

        #endregion

        private static string ColorToRgbaHex(Color color)
        {
            return $"#{color.R:X2}{color.G:X2}{color.B:X2}{color.A:X2}";
        }

        private static bool TryParseRgbaHex(string hex, out Color color)
        {
            color = Colors.White;
            if (string.IsNullOrWhiteSpace(hex)) return false;

            hex = hex.Trim().TrimStart('#');

            try
            {
                if (hex.Length == 3)
                {
                    byte r = Convert.ToByte(new string(hex[0], 2), 16);
                    byte g = Convert.ToByte(new string(hex[1], 2), 16);
                    byte b = Convert.ToByte(new string(hex[2], 2), 16);
                    color = Color.FromArgb(255, r, g, b);
                    return true;
                }
                else if (hex.Length == 4)
                {
                    byte r = Convert.ToByte(new string(hex[0], 2), 16);
                    byte g = Convert.ToByte(new string(hex[1], 2), 16);
                    byte b = Convert.ToByte(new string(hex[2], 2), 16);
                    byte a = Convert.ToByte(new string(hex[3], 2), 16);
                    color = Color.FromArgb(a, r, g, b);
                    return true;
                }
                else if (hex.Length == 6)
                {
                    byte r = Convert.ToByte(hex.Substring(0, 2), 16);
                    byte g = Convert.ToByte(hex.Substring(2, 2), 16);
                    byte b = Convert.ToByte(hex.Substring(4, 2), 16);
                    color = Color.FromArgb(255, r, g, b);
                    return true;
                }
                else if (hex.Length == 8)
                {
                    byte r = Convert.ToByte(hex.Substring(0, 2), 16);
                    byte g = Convert.ToByte(hex.Substring(2, 2), 16);
                    byte b = Convert.ToByte(hex.Substring(4, 2), 16);
                    byte a = Convert.ToByte(hex.Substring(6, 2), 16);
                    color = Color.FromArgb(a, r, g, b);
                    return true;
                }
            }
            catch
            {
                return false;
            }

            return false;
        }

        #region Helper Methods (数学运算方法)

        private static void ColorToHSV(Color color, out double hue, out double saturation, out double value)
        {
            double r = color.R / 255.0;
            double g = color.G / 255.0;
            double b = color.B / 255.0;

            double min = Math.Min(r, Math.Min(g, b));
            double max = Math.Max(r, Math.Max(g, b));
            double delta = max - min;

            value = max;

            if (max == 0)
            {
                saturation = 0;
                hue = 0;
                return;
            }

            saturation = delta / max;

            if (delta == 0)
            {
                hue = 0;
            }
            else
            {
                if (r == max)
                    hue = (g - b) / delta;
                else if (g == max)
                    hue = 2 + (b - r) / delta;
                else
                    hue = 4 + (r - g) / delta;

                hue *= 60;
                if (hue < 0)
                    hue += 360;
            }
        }

        private static Color ColorFromHSV(double hue, double saturation, double value, byte alpha = 255)
        {
            int hi = Convert.ToInt32(Math.Floor(hue / 60)) % 6;
            double f = hue / 60 - Math.Floor(hue / 60);

            double v = value * 255;
            byte vByte = Convert.ToByte(Math.Min(255, Math.Max(0, v)));
            byte pByte = Convert.ToByte(Math.Min(255, Math.Max(0, v * (1 - saturation))));
            byte qByte = Convert.ToByte(Math.Min(255, Math.Max(0, v * (1 - f * saturation))));
            byte tByte = Convert.ToByte(Math.Min(255, Math.Max(0, v * (1 - (1 - f) * saturation))));

            if (hi == 0)
                return Color.FromArgb(alpha, vByte, tByte, pByte);
            else if (hi == 1)
                return Color.FromArgb(alpha, qByte, vByte, pByte);
            else if (hi == 2)
                return Color.FromArgb(alpha, pByte, vByte, tByte);
            else if (hi == 3)
                return Color.FromArgb(alpha, pByte, qByte, vByte);
            else if (hi == 4)
                return Color.FromArgb(alpha, tByte, pByte, vByte);
            else
                return Color.FromArgb(alpha, vByte, pByte, qByte);
        }

        private static byte ToByte(float norm)
        {
            float val = norm * 255f;
            if (val < 0) return 0;
            if (val > 255) return 255;
            return (byte)val;
        }



        #endregion

        void IHandlePaste.OnPaste(object[] copy_source, KeyEventArgs e)
        {
            // 1. 优先从内部复制源 (copy_source) 读取颜色/向量对象
            if (copy_source != null && copy_source.Length > 0)
            {
                object src = copy_source[0];

                if (src is Vector4 or Vector3 or vec3 or vec4)
                {
                    UpdateUIFromObject(src);
                    WritebackFromRGBA();
                    AddRecentColor(ShowColor);
                    e.Handled = true;
                    return;
                }
                else if (src is Color color)
                {
                    ApplyColor(color);
                    AddRecentColor(color);
                    e.Handled = true;
                    return;
                }
            }

            // 2. 检查系统剪切板中的文本
            if (Clipboard.ContainsText())
            {
                try
                {
                    string text = Clipboard.GetText().Trim();

                    // 尝试通过 HEX 解析 (例如 "#FF0000", "#FF0000FF", "FF0000" 等)
                    if (TryParseRgbaHex(text, out Color color))
                    {
                        ApplyColor(color);
                        AddRecentColor(color);
                        e.Handled = true;
                        return;
                    }
                }
                catch
                {
                     
                }
            }
        }

        object[] IHandlePaste.OnCopy(KeyEventArgs e)
        {
            float r = (float)(Red / 255.0);
            float g = (float)(Green / 255.0);
            float b = (float)(Blue / 255.0);
            float a = (float)(Alpha / 255.0);

            return [new Vector4(r,g,b,a)];
        }
    }
}