using LazyCat.Base;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    public partial class vec4Control : UserControl
    {
        public vec4Control()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(vec4Control), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        public static readonly DependencyProperty VectorProperty = DependencyProperty.Register(nameof(Vector), typeof(vec4), typeof(vec4Control), new FrameworkPropertyMetadata(new vec4(), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnVectorChanged));

        public static readonly DependencyProperty ValueXProperty = DependencyProperty.Register(nameof(ValueX), typeof(float), typeof(vec4Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueYProperty = DependencyProperty.Register(nameof(ValueY), typeof(float), typeof(vec4Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueZProperty = DependencyProperty.Register(nameof(ValueZ), typeof(float), typeof(vec4Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueWProperty = DependencyProperty.Register(nameof(ValueW), typeof(float), typeof(vec4Control), new PropertyMetadata(0f, OnComponentChanged));

        public vec4 Vector
        {
            get => (vec4)GetValue(VectorProperty);
            set => SetValue(VectorProperty, value);
        }

        public float ValueX { get => (float)GetValue(ValueXProperty); set => SetValue(ValueXProperty, value); }
        public float ValueY { get => (float)GetValue(ValueYProperty); set => SetValue(ValueYProperty, value); }
        public float ValueZ { get => (float)GetValue(ValueZProperty); set => SetValue(ValueZProperty, value); }
        public float ValueW { get => (float)GetValue(ValueWProperty); set => SetValue(ValueWProperty, value); }

        private bool _isInternalUpdate;

        private static void OnVectorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (vec4Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            var vec = (vec4)e.NewValue;
            control.ValueX = vec.x;
            control.ValueY = vec.y;
            control.ValueZ = vec.z;
            control.ValueW = vec.w;
            control._isInternalUpdate = false;
        }

        private static void OnComponentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (vec4Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            control.Vector = new vec4(control.ValueX, control.ValueY, control.ValueZ, control.ValueW);
            control._isInternalUpdate = false;
        }
    }
}
