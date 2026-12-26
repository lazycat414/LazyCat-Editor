using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.Resources;
using LazyCat.Shared;
using System;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// MaterialPreviewControl.xaml 的交互逻辑
    /// </summary>
    public partial class MaterialPreviewControl : UserControl
        , IEventHandler<TickEvent>
    {

        public MaterialPreviewControl()
        {
            InitializeComponent();

            this.MouseWheel += OnMouseWheel;
            this.MouseDown += OnMouseDown;
            this.MouseMove += OnMouseMove;
            this.MouseUp += OnMouseUp;

            this.Unloaded += MaterialPreviewControl_Unloaded;

            EditorShared.EventBus.Reg(this);
        }

        private void MaterialPreviewControl_Unloaded(object sender, RoutedEventArgs e)
        {
            EditorShared.EventBus.UnReg(this);

            // 2. 断开与共享资源的连接，释放引用
            D3DRenderTarget.Source = null;

            // 3. 移除事件监听（如果有的话）
            this.MouseWheel -= OnMouseWheel;
            this.MouseDown -= OnMouseDown;
            this.MouseMove -= OnMouseMove;
            this.MouseUp -= OnMouseUp;
        }

        readonly TimeLimitedActionHandler tlah = new(16);

        void IEventHandler<TickEvent>.Handle(TickEvent e)
        {
            if (!tlah) return;

            if (Mesh.IsZero) return;

            if (IsVisible == false) return;

            Matrix4x4 R = Matrix4x4.CreateFromQuaternion(CEM.FromEulerDegrees(roat));
            Matrix4x4 S = Matrix4x4.CreateScale(new Vector3(scaleFactor));

            Matrix4x4 localMatrix = S * R;

            PreviewDto v = Value;
            v.mesh = Mesh;

            if (v.mode == 1)
            {
                // 使用控件输入的 TexIndex，替换原本硬编码的 0
                v.tex_index = TexIndex;
            }

            SharedCom.UpdateResPreview(v, localMatrix);
        }

        public static readonly DependencyProperty ShapeTypeProperty = DependencyProperty.Register(nameof(ShapeType), typeof(int), typeof(MaterialPreviewControl), new PropertyMetadata(1, OnShapeTypeChanged)); // 默认为 1 (Box)

        public int ShapeType
        {
            get => (int)GetValue(ShapeTypeProperty);
            set => SetValue(ShapeTypeProperty, value);
        }

        private void SetShape_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag != null)
            {
                if (int.TryParse(btn.Tag.ToString(), out int type))
                {
                    ShapeType = type;
                }
            }
        }

        private static void OnShapeTypeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            int type = (int)e.NewValue;

            UpdateActiveMesh(type);
        }

        private static void UpdateActiveMesh(int type)
        {
            Mesh = type switch
            {
                0 => BuiltInRes.Meshs.Quad.ResID,
                1 => BuiltInRes.Meshs.Box.ResID,
                2 => BuiltInRes.Meshs.Sphere.ResID,
                _ => BuiltInRes.Meshs.Box.ResID
            };
        }


        static LCID Mesh { get; set; }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value),
            typeof(PreviewDto),
            typeof(MaterialPreviewControl),
            new FrameworkPropertyMetadata(new PreviewDto { mode = 3 }, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public PreviewDto Value
        {
            get => (PreviewDto)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        #region TexIndex 依赖属性与显示控制

        public static readonly DependencyProperty TexIndexProperty =
            DependencyProperty.Register(nameof(TexIndex), typeof(int), typeof(MaterialPreviewControl), new PropertyMetadata(0));

        /// <summary>
        /// 纹理层数索引
        /// </summary>
        public int TexIndex
        {
            get => (int)GetValue(TexIndexProperty);
            set => SetValue(TexIndexProperty, value);
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is MaterialPreviewControl control)
            {
                control.UpdateTexIndexVisibility();
            }
        }

        private void UpdateTexIndexVisibility()
        {
            if (TexIndexPanel != null)
            {
                // 仅在 Value.mode == 1 时显示输入框
                TexIndexPanel.Visibility = (Value.mode == 1) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        // 限制输入框只能输入数字
        private void TexIndexTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            Regex regex = new Regex("[^0-9]+");
            e.Handled = regex.IsMatch(e.Text);
        }

        #endregion

        protected override void OnInitialized(EventArgs e)
        {
            base.OnInitialized(e);

            D3DRenderTarget.Source = EditorShared.res_preview_d3dimage;

            UpdateActiveMesh(ShapeType);
            UpdateTexIndexVisibility();
        }

        #region 鼠标交互逻辑

        // 旋转角度 (欧拉角: X=Pitch, Y=Yaw, Z=Roll)
        Vector3 roat = new Vector3(0, 180, 0);
        // 缩放比例
        float scaleFactor = 1.0f;

        // 鼠标交互记录
        Point lastMousePos;
        bool isRotating = false;

        // 灵敏度设置
        const float RotateSensitivity = 0.5f;
        const float ZoomSensitivity = 0.001f;
        const float MinScale = 0.01f;
        const float MaxScale = 10.0f;

        private void OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // e.Delta 通常是 120 或 -120
            float delta = e.Delta * ZoomSensitivity;
            if (delta > 0)
                scaleFactor *= (1.0f + delta);
            else
                scaleFactor /= (1.0f - delta);

            // 限制缩放范围防止物体消失
            scaleFactor = Math.Clamp(scaleFactor, MinScale, MaxScale);

            e.Handled = true;
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                isRotating = true;
                lastMousePos = e.GetPosition(this);
                this.CaptureMouse(); // 捕获鼠标，保证移出控件范围也能响应
            }
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (isRotating && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                Vector2 delta = new Vector2(
                    (float)(currentPos.X - lastMousePos.X),
                    (float)(currentPos.Y - lastMousePos.Y)
                );

                // 鼠标水平移动 (X) 绕 Y 轴旋转 (Yaw)
                // 鼠标垂直移动 (Y) 绕 X 轴旋转 (Pitch)
                roat.Y += delta.X * RotateSensitivity;
                roat.X += delta.Y * RotateSensitivity;

                lastMousePos = currentPos;
            }
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (isRotating)
            {
                isRotating = false;
                this.ReleaseMouseCapture();
            }
        }

        #endregion
    }
}