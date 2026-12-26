using LazyCat.Base;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// vec3Control.xaml 的交互逻辑
    /// </summary>
    public partial class vec3Control : UserControl
    {
        public vec3Control()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(vec3Control), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        // 核心属性：整体 Vector
        public static readonly DependencyProperty VectorProperty = DependencyProperty.Register(nameof(Vector), typeof(vec3), typeof(vec3Control), new FrameworkPropertyMetadata(new vec3(), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnVectorChanged));

        public static readonly DependencyProperty ValueXProperty = DependencyProperty.Register(nameof(ValueX), typeof(float), typeof(vec3Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueYProperty = DependencyProperty.Register(nameof(ValueY), typeof(float), typeof(vec3Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueZProperty = DependencyProperty.Register(nameof(ValueZ), typeof(float), typeof(vec3Control), new PropertyMetadata(0f, OnComponentChanged));

        public vec3 Vector
        {
            get => (vec3)GetValue(VectorProperty);
            set => SetValue(VectorProperty, value);
        }

        public float ValueX { get => (float)GetValue(ValueXProperty); set => SetValue(ValueXProperty, value); }
        public float ValueY { get => (float)GetValue(ValueYProperty); set => SetValue(ValueYProperty, value); }
        public float ValueZ { get => (float)GetValue(ValueZProperty); set => SetValue(ValueZProperty, value); }

        private bool _isInternalUpdate;

        // 当外部 Vector 改变时，更新 X, Y, Z
        private static void OnVectorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (vec3Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            var vec = (vec3)e.NewValue;
            control.ValueX = vec.x;
            control.ValueY = vec.y;
            control.ValueZ = vec.z;
            control._isInternalUpdate = false;
        }

        // 当内部 X/Y/Z 改变时，合成新的 Vector
        private static void OnComponentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (vec3Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            control.Vector = new vec3(control.ValueX, control.ValueY, control.ValueZ);
            control._isInternalUpdate = false;
        }
    }
}
