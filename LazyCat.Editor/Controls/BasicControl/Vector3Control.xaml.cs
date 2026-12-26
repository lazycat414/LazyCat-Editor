using LazyCat.Core;
using LazyCat.Editor.ViewModel;
using System.Numerics;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// Vector3Control.xaml 的交互逻辑
    /// </summary>
    public partial class Vector3Control : UserControl,IHandlePaste
    {
        public Vector3Control()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(Vector3Control), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        // 核心属性：整体 Vector
        public static readonly DependencyProperty VectorProperty = DependencyProperty.Register(nameof(Vector), typeof(Vector3), typeof(Vector3Control), new FrameworkPropertyMetadata(new Vector3(), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnVectorChanged));

        public static readonly DependencyProperty ValueXProperty = DependencyProperty.Register(nameof(ValueX), typeof(float), typeof(Vector3Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueYProperty = DependencyProperty.Register(nameof(ValueY), typeof(float), typeof(Vector3Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueZProperty = DependencyProperty.Register(nameof(ValueZ), typeof(float), typeof(Vector3Control), new PropertyMetadata(0f, OnComponentChanged));

        public Vector3 Vector
        {
            get => (Vector3)GetValue(VectorProperty);
            set => SetValue(VectorProperty, value);
        }

        public float ValueX { get => (float)GetValue(ValueXProperty); set => SetValue(ValueXProperty, value); }
        public float ValueY { get => (float)GetValue(ValueYProperty); set => SetValue(ValueYProperty, value); }
        public float ValueZ { get => (float)GetValue(ValueZProperty); set => SetValue(ValueZProperty, value); }

        private bool _isInternalUpdate;

        // 当外部 Vector 改变时，更新 X, Y, Z
        private static void OnVectorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (Vector3Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            var vec = (Vector3)e.NewValue;
            control.ValueX = vec.X;
            control.ValueY = vec.Y;
            control.ValueZ = vec.Z;
            control._isInternalUpdate = false;

        }

        // 当内部 X/Y/Z 改变时，合成新的 Vector
        private static void OnComponentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (Vector3Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            control.Vector = new Vector3(control.ValueX, control.ValueY, control.ValueZ);
            control._isInternalUpdate = false;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is IEPNPTrigger t) t.Snap();

            if (DataContext is EPNP epnp)
            {
                if(epnp.GetDefaultValue() is Vector3 v)
                {
                    Vector = v;
                    return;
                }
            }

            Vector = default;
        }

        void IHandlePaste.OnPaste(object[] copy_source, KeyEventArgs e)
        {
            if (copy_source != null && copy_source.Length > 0)
            {
                object src = copy_source[0];

                if (src is Vector3 V3)
                {
                    if (DataContext is IEPNPTrigger t) t.Snap();

                    Vector = V3;

                    e.Handled = true;

                    ILogger.GlobalLogger.Info($"{V3} Paste");

                    return;
                }
                else if(src is vec3 v3)
                {
                    if (DataContext is IEPNPTrigger t) t.Snap();

                    Vector = v3.ToVector3();

                    e.Handled = true;

                    ILogger.GlobalLogger.Info($"{v3} Paste");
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
