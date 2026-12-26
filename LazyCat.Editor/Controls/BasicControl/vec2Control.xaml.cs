using LazyCat.Base;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// vec2Control.xaml 的交互逻辑
    /// </summary>
    public partial class vec2Control : UserControl
    {
        public vec2Control()
        {
            InitializeComponent();

             
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(vec2Control), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        // 核心属性：整体 Vector
        public static readonly DependencyProperty VectorProperty = DependencyProperty.Register(nameof(Vector), typeof(vec2), typeof(vec2Control), new FrameworkPropertyMetadata(new vec2(), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnVectorChanged));

        public static readonly DependencyProperty ValueXProperty = DependencyProperty.Register(nameof(ValueX), typeof(float), typeof(vec2Control), new PropertyMetadata(0f, OnComponentChanged));

        public static readonly DependencyProperty ValueYProperty = DependencyProperty.Register(nameof(ValueY), typeof(float), typeof(vec2Control), new PropertyMetadata(0f, OnComponentChanged));

        public vec2 Vector
        {
            get => (vec2)GetValue(VectorProperty);
            set => SetValue(VectorProperty, value);
        }


        public float ValueX { get => (float)GetValue(ValueXProperty); set => SetValue(ValueXProperty, value); }
        public float ValueY { get => (float)GetValue(ValueYProperty); set => SetValue(ValueYProperty, value); }

        private bool _isInternalUpdate;

        // 当外部 Vector 改变时，更新 X, Y, Z
        private static void OnVectorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (vec2Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            var vec = (vec2)e.NewValue;
            control.ValueX = vec.x;
            control.ValueY = vec.y;
            control._isInternalUpdate = false;
        }

        // 当内部 X/Y/Z 改变时，合成新的 Vector
        private static void OnComponentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (vec2Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            control.Vector = new vec2(control.ValueX, control.ValueY);
            control._isInternalUpdate = false;
        }

    }
}
