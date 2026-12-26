using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.Resources;
using LazyCat.Shared;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    public partial class MeshPreviewContorl : UserControl
                , IEventHandler<TickEvent>
    {

        public MeshPreviewContorl()
        {
            InitializeComponent();

            this.MouseWheel += OnMouseWheel;
            this.MouseDown += OnMouseDown;
            this.MouseMove += OnMouseMove;
            this.MouseUp += OnMouseUp;

            this.Unloaded += MeshPreviewContorl_Unloaded;

            EditorShared.EventBus.Reg(this);
        }


        private void MeshPreviewContorl_Unloaded(object sender, RoutedEventArgs e)
        {
            EditorShared.EventBus.UnReg(this);

            D3DRenderTarget.Source = null; 
                                           
            this.MouseWheel -= OnMouseWheel;
            this.MouseDown -= OnMouseDown;
            this.MouseMove -= OnMouseMove;
            this.MouseUp -= OnMouseUp;
        }

        // 材质类型属性 (0:灰模, 1:Normal, 2:UV)
        public static readonly DependencyProperty MatTypeProperty =
            DependencyProperty.Register(nameof(MatType), typeof(int), typeof(MeshPreviewContorl), new PropertyMetadata(0));

        public int MatType
        {
            get => (int)GetValue(MatTypeProperty);
            set => SetValue(MatTypeProperty, value);
        }

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(PreviewDto), typeof(MeshPreviewContorl), new FrameworkPropertyMetadata(new PreviewDto { mode = 4 }, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public PreviewDto Value
        {
            get => (PreviewDto)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        protected override void OnInitialized(EventArgs e)
        {
            base.OnInitialized(e);
            D3DRenderTarget.Source = EditorShared.res_preview_d3dimage;
        }

        readonly TimeLimitedActionHandler tlah = new(16);

        void IEventHandler<TickEvent>.Handle(TickEvent e)
        {
            if (!tlah) return;

            if (IsVisible == false || Value.mesh.IsZero) return;

            // 构建变换矩阵
            Matrix4x4 R = Matrix4x4.CreateFromQuaternion(CEM.FromEulerDegrees(roat));
            Matrix4x4 S = Matrix4x4.CreateScale(new Vector3(scaleFactor));
            Matrix4x4 localMatrix = S * R;

            var mat_id = MatType switch
            {
                0 => BuiltInRes.Materials.Clay.ResID,
                1 => BuiltInRes.Materials.NormalView.ResID,
                2 => BuiltInRes.Materials.UVView.ResID,
                _ => BuiltInRes.Materials.Clay.ResID
            };

            PreviewDto v = Value;
            v.mat = mat_id;
            v.mode = 4;

            SharedCom.UpdateResPreview(v, localMatrix);
        }

        private void SetMat_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag != null)
            {
                if (int.TryParse(btn.Tag.ToString(), out int type))
                {
                    MatType = type;
                }
            }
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