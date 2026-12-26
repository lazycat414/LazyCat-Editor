using LazyCat.Core;
using LazyCat.Core.UI;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// LVector4Control.xaml 的交互逻辑
    /// </summary>
    public partial class LVector4Control : UserControl, IHandlePaste
    {
        public LVector4Control()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(LVector4Control), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        public static readonly DependencyProperty VectorProperty = DependencyProperty.Register(
            nameof(Vector), typeof(LVector4), typeof(LVector4Control),
            new FrameworkPropertyMetadata(default(LVector4), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnVectorChanged));

        public LVector4 Vector
        {
            get => (LVector4)GetValue(VectorProperty);
            set => SetValue(VectorProperty, value);
        }

        // 内部用于 TextBox 绑定的字符串属性
        public static readonly DependencyProperty TextXProperty = DependencyProperty.Register(nameof(TextX), typeof(string), typeof(LVector4Control), new PropertyMetadata("0", OnTextChanged));
        public static readonly DependencyProperty TextYProperty = DependencyProperty.Register(nameof(TextY), typeof(string), typeof(LVector4Control), new PropertyMetadata("0", OnTextChanged));
        public static readonly DependencyProperty TextZProperty = DependencyProperty.Register(nameof(TextZ), typeof(string), typeof(LVector4Control), new PropertyMetadata("0", OnTextChanged));
        public static readonly DependencyProperty TextWProperty = DependencyProperty.Register(nameof(TextW), typeof(string), typeof(LVector4Control), new PropertyMetadata("0", OnTextChanged));

        public string TextX { get => (string)GetValue(TextXProperty); set => SetValue(TextXProperty, value); }
        public string TextY { get => (string)GetValue(TextYProperty); set => SetValue(TextYProperty, value); }
        public string TextZ { get => (string)GetValue(TextZProperty); set => SetValue(TextZProperty, value); }
        public string TextW { get => (string)GetValue(TextWProperty); set => SetValue(TextWProperty, value); }

        private bool _isInternalUpdate;

        // 1. 当外部 Vector 对象改变时 (数据 -> UI)
        private static void OnVectorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (LVector4Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            var vec = (LVector4)e.NewValue;

            // 根据单位格式化字符串
            control.TextX = FormatLValue(vec.X);
            control.TextY = FormatLValue(vec.Y);
            control.TextZ = FormatLValue(vec.Z);
            control.TextW = FormatLValue(vec.W);

            control._isInternalUpdate = false;
        }

        // 2. 当 TextBox 文本改变时 (UI -> 数据)
        private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (LVector4Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;

            // 解析四个文本框内容，生成新的 LVector4
            control.Vector = new LVector4(
                ParseString(control.TextX),
                ParseString(control.TextY),
                ParseString(control.TextZ),
                ParseString(control.TextW)
            );

            control._isInternalUpdate = false;
        }

        // 辅助方法：将字符串解析为 LValue 结构体
        private static LValue ParseString(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return new LValue(0, UnitType.Point);

            input = input.Trim();
            if (input.EndsWith("%"))
            {
                if (float.TryParse(input.TrimEnd('%'), out float val))
                    return new LValue(val, UnitType.Percent); // 50% 存 50
            }
            else
            {
                // 去掉可能的 px 后缀
                string numPart = input.ToLower().Replace("px", "");
                if (float.TryParse(numPart, out float val))
                    return new LValue(val, UnitType.Point);
            }
            return new LValue(0, UnitType.Point);
        }

        // 辅助方法：根据 LValue 规则生成显示字符串
        private static string FormatLValue(LValue lValue)
        {
            // 如果是百分比，直接显示数值 + % (不进行 0.5 -> 50 的折算，遵循你的 LValue(50, Percent) 需求)
            if (lValue.Unit == UnitType.Percent)
                return $"{lValue.Value}%";

            return lValue.Value.ToString();
        }

        private void ResetY(object sender, RoutedEventArgs e)
        {
            TextY = "NaN";
        }

        private void ResetX(object sender, RoutedEventArgs e)
        {
            TextX = "NaN";
        }

        private void ResetZ(object sender, RoutedEventArgs e)
        {
            TextZ = "NaN";
        }

        private void ResetW(object sender, RoutedEventArgs e)
        {
            TextW = "NaN";
        }

        void IHandlePaste.OnPaste(object[] copy_source, KeyEventArgs e)
        {
            if (copy_source != null && copy_source.Length > 0)
            {
                object src = copy_source[0];

                if (src is LVector4 v)
                {
                    if (DataContext is IEPNPTrigger t) t.Snap();

                    Vector = v;

                    e.Handled = true;

                    ILogger.GlobalLogger.Info($"{v} Paste");

                    return;
                }
            }
        }

        object[] IHandlePaste.OnCopy(KeyEventArgs e)
        {
            return [Vector];
        }
    }
}
