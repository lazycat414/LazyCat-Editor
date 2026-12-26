using LazyCat.Base;
using System.Numerics;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    public partial class Vector4Control : UserControl
    {
        public Vector4Control()
        {
            InitializeComponent();
        }


        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(Vector4Control), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }
        public static readonly DependencyProperty VectorProperty = DependencyProperty.Register(nameof(Vector), typeof(Vector4), typeof(Vector4Control), new FrameworkPropertyMetadata(new Vector4(), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnVectorChanged));

        public static readonly DependencyProperty ValueXProperty = DependencyProperty.Register(nameof(ValueX), typeof(float), typeof(Vector4Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueYProperty = DependencyProperty.Register(nameof(ValueY), typeof(float), typeof(Vector4Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueZProperty = DependencyProperty.Register(nameof(ValueZ), typeof(float), typeof(Vector4Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueWProperty = DependencyProperty.Register(nameof(ValueW), typeof(float), typeof(Vector4Control), new PropertyMetadata(0f, OnComponentChanged));

        public Vector4 Vector
        {
            get => (Vector4)GetValue(VectorProperty);
            set => SetValue(VectorProperty, value);
        }

        public float ValueX { get => (float)GetValue(ValueXProperty); set => SetValue(ValueXProperty, value); }
        public float ValueY { get => (float)GetValue(ValueYProperty); set => SetValue(ValueYProperty, value); }
        public float ValueZ { get => (float)GetValue(ValueZProperty); set => SetValue(ValueZProperty, value); }
        public float ValueW { get => (float)GetValue(ValueWProperty); set => SetValue(ValueWProperty, value); }

        private bool _isInternalUpdate;

        private static void OnVectorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (Vector4Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            var vec = (Vector4)e.NewValue;
            control.ValueX = vec.X;
            control.ValueY = vec.Y;
            control.ValueZ = vec.Z;
            control.ValueW = vec.W;
            control._isInternalUpdate = false;
        }

        private static void OnComponentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (Vector4Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            control.Vector = new Vector4(control.ValueX, control.ValueY, control.ValueZ, control.ValueW);
            control._isInternalUpdate = false;
        }
    }
}
