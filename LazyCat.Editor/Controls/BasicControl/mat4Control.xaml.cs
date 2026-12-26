using LazyCat.Base;
using System;
using System.Windows;
using System.Windows.Controls;

namespace LazyCat.Editor.Controls
{
    public partial class mat4Control : UserControl
    {
        public mat4Control()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty MatrixProperty = DependencyProperty.Register(
            nameof(Matrix), typeof(mat4), typeof(mat4Control),
            new FrameworkPropertyMetadata(new mat4(1.0f), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnMatrixChanged));


        public mat4 Matrix
        {
            get => (mat4)GetValue(MatrixProperty);
            set => SetValue(MatrixProperty, value);
        }

        private bool _isInternalUpdate = false;

        // 当外部 Matrix 数据改变时，更新 16 个 TextBox
        private static void OnMatrixChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (mat4Control)d;
            if (control._isInternalUpdate) return;

            control._isInternalUpdate = true;
            var m = (mat4)e.NewValue;

            // 映射：m[列][行]
            control.M00.Text = m[0].x.ToString("F3");
            control.M01.Text = m[0].y.ToString("F3");
            control.M02.Text = m[0].z.ToString("F3");
            control.M03.Text = m[0].w.ToString("F3");

            control.M10.Text = m[1].x.ToString("F3");
            control.M11.Text = m[1].y.ToString("F3");
            control.M12.Text = m[1].z.ToString("F3");
            control.M13.Text = m[1].w.ToString("F3");

            control.M20.Text = m[2].x.ToString("F3");
            control.M21.Text = m[2].y.ToString("F3");
            control.M22.Text = m[2].z.ToString("F3");
            control.M23.Text = m[2].w.ToString("F3");

            control.M30.Text = m[3].x.ToString("F3");
            control.M31.Text = m[3].y.ToString("F3");
            control.M32.Text = m[3].z.ToString("F3");
            control.M33.Text = m[3].w.ToString("F3");

            control._isInternalUpdate = false;
        }

        // 当用户在任何一个输入框打字时，触发更新
        private void OnTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isInternalUpdate) return;

            UpdateMatrixFromUI();
        }

        private void UpdateMatrixFromUI()
        {
            _isInternalUpdate = true;

            try
            {
                // 从 UI 重新构建 vec4 列
                vec4 c0 = new vec4(GetF(M00), GetF(M01), GetF(M02), GetF(M03));
                vec4 c1 = new vec4(GetF(M10), GetF(M11), GetF(M12), GetF(M13));
                vec4 c2 = new vec4(GetF(M20), GetF(M21), GetF(M22), GetF(M23));
                vec4 c3 = new vec4(GetF(M30), GetF(M31), GetF(M32), GetF(M33));

                Matrix = new mat4(c0, c1, c2, c3);
            }
            catch { /* 忽略格式化错误 */ }

            _isInternalUpdate = false;
        }

        private float GetF(TextBox tb)
        {
            if (float.TryParse(tb.Text, out float result))
                return result;

            return 0;
        }
    }
}