using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// RulerControl.xaml 的交互逻辑
    /// </summary>
    public partial class RulerControl : UserControl
    {
        public RulerControl()
        {
            InitializeComponent();
        }

        public event Action<double> ValueChanged;

        #region 范围选中依赖属性

        public double SelectionStart
        {
            get => (double)GetValue(SelectionStartProperty);
            set => SetValue(SelectionStartProperty, value);
        }
        public static readonly DependencyProperty SelectionStartProperty =
            DependencyProperty.Register("SelectionStart", typeof(double), typeof(RulerControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public double SelectionEnd
        {
            get => (double)GetValue(SelectionEndProperty);
            set => SetValue(SelectionEndProperty, value);
        }
        public static readonly DependencyProperty SelectionEndProperty =
            DependencyProperty.Register("SelectionEnd", typeof(double), typeof(RulerControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        // 选中区域的颜色
        public Brush SelectionBrush
        {
            get => (Brush)GetValue(SelectionBrushProperty);
            set => SetValue(SelectionBrushProperty, value);
        }
        public static readonly DependencyProperty SelectionBrushProperty =
            DependencyProperty.Register("SelectionBrush", typeof(Brush), typeof(RulerControl),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(100, 100, 149, 237)))); // 半透明淡蓝色

        #endregion

        #region 依赖属性


        // 当前值（时间/帧）
        public double Value
        {
            get => (double)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(double), typeof(RulerControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnInternalStateChanged));

        // 缩放比例 (像素/单位)
        public double Scale
        {
            get => (double)GetValue(ScaleProperty);
            set => SetValue(ScaleProperty, value);
        }
        public static readonly DependencyProperty ScaleProperty =
            DependencyProperty.Register("Scale", typeof(double), typeof(RulerControl),
                new FrameworkPropertyMetadata(20.0, FrameworkPropertyMetadataOptions.AffectsRender, OnInternalStateChanged));

        // 动画总长度
        public double Maximum
        {
            get => (double)GetValue(MaximumProperty);
            set => SetValue(MaximumProperty, value);
        }
        public static readonly DependencyProperty MaximumProperty =
            DependencyProperty.Register("Maximum", typeof(double), typeof(RulerControl),
                new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender, OnInternalStateChanged));

        // 当前视图偏移量（由滚动条控制）
        public double ScrollOffset
        {
            get => (double)GetValue(ScrollOffsetProperty);
            set => SetValue(ScrollOffsetProperty, value);
        }
        public static readonly DependencyProperty ScrollOffsetProperty =
            DependencyProperty.Register("ScrollOffset", typeof(double), typeof(RulerControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender, OnInternalStateChanged));

        #endregion

        #region 核心渲染逻辑

        private static void OnInternalStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var ctrl = (RulerControl)d;
            ctrl.UpdateScrollbar();    // 更新滚动条范围
            ctrl.UpdatePlayhead();     // 更新游标位置
            ctrl.InvalidateVisual();   // 强制触发 OnRender 重新绘制刻度
        }

        private void OnRulerSizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateScrollbar();
            UpdatePlayhead();
            InvalidateVisual(); // 确保窗口变大时刻度线能铺满
        }

        protected override void OnRender(DrawingContext dc)
        {
            // 绘制背景
            dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));

            DrawSelection(dc);

            Pen majorPen = new Pen(new SolidColorBrush(Color.FromRgb(200, 200, 200)), 1.0);
            Pen minorPen = new Pen(new SolidColorBrush(Color.FromRgb(100, 100, 100)), 0.5);
            majorPen.Freeze(); minorPen.Freeze();

            // 动态步进计算 (逻辑同之前)
            double step = 1.0;
            if (Scale < 10) step = 5.0;
            if (Scale < 3) step = 10.0;

            double startValue = Math.Floor(ScrollOffset / step) * step;
            double endValue = startValue + (ActualWidth / Scale) + step;

            for (double v = startValue; v <= endValue; v += step)
            {
                double x = (v - ScrollOffset) * Scale;
                if (x < 0 || x > ActualWidth) continue;

                bool isMajor = (int)v % (step * 5) == 0;

                if (isMajor)
                {
                    dc.DrawLine(majorPen, new Point(x, 30), new Point(x, 15));
                    var ft = new FormattedText(v.ToString("F0"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                             new Typeface("Consolas"), 10, Brushes.Silver, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    dc.DrawText(ft, new Point(x + 3, 2));
                }
                else
                {
                    dc.DrawLine(minorPen, new Point(x, 30), new Point(x, 22));
                }
            }
        }

        private void DrawSelection(DrawingContext dc)
        {
            if (Math.Abs(SelectionStart - SelectionEnd) < 0.001) return;

            double start = Math.Min(SelectionStart, SelectionEnd);
            double end = Math.Max(SelectionStart, SelectionEnd);

            // 转换为像素坐标
            double x1 = (start - ScrollOffset) * Scale;
            double x2 = (end - ScrollOffset) * Scale;

            // 裁剪，防止绘制到标尺外面
            if (x2 < 0 || x1 > ActualWidth) return;

            double renderX1 = Math.Max(0, x1);
            double renderX2 = Math.Min(ActualWidth, x2);

            dc.DrawRectangle(SelectionBrush, null, new Rect(renderX1, 0, renderX2 - renderX1, ActualHeight));
        }

        #endregion

        #region 滚动与游标逻辑

        private void UpdateScrollbar()
        {
            // 滚动条的最大值 = (总长度 * 缩放) - 当前可视宽度
            double totalPx = Maximum * Scale;
            double visiblePx = RulerCanvas.ActualWidth;

            if (totalPx > visiblePx)
            {
                HorizontalScrollBar.Visibility = Visibility.Visible;
                HorizontalScrollBar.Maximum = (totalPx - visiblePx) / Scale;
                HorizontalScrollBar.ViewportSize = visiblePx / Scale;
            }
            else
            {
                HorizontalScrollBar.Visibility = Visibility.Collapsed;
                ScrollOffset = 0;
            }
        }

        private void OnScrollBarScroll(object sender, ScrollEventArgs e)
        {
            ScrollOffset = e.NewValue; // 更新偏移量，触发重新渲染
        }

        private void UpdatePlayhead()
        {
            double x = (Value - ScrollOffset) * Scale;
            Canvas.SetLeft(Playhead, x);
            //Canvas.SetLeft(PlayheadLine, x);

            // 游标超出边界时隐藏或变淡
            Playhead.Visibility = (x < 0 || x > RulerCanvas.ActualWidth) ? Visibility.Collapsed : Visibility.Visible;
           // PlayheadLine.Visibility = Playhead.Visibility;
        }

        #endregion

        #region 鼠标点击与拖拽

        private bool _isDragging = false;
        private bool _isSelectingRange = false;

        private void OnRulerMouseDown(object sender, MouseButtonEventArgs e)
        {
            _isDragging = true;
            double mousePos = e.GetPosition(RulerCanvas).X;
            double clickedValue = (int)Math.Clamp((mousePos / Scale) + ScrollOffset, 0, Maximum);

            // 检查 Control 键
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                _isSelectingRange = true;
                SelectionStart = Value; // 从当前游标位置开始
                SelectionEnd = clickedValue;
            }
            else
            {
                _isSelectingRange = false;
                // 普通点击：清除选中范围并移动游标
                SelectionStart = 0;
                SelectionEnd = 0;
                UpdateValueFromMouse(mousePos);
            }

            Mouse.Capture(RulerCanvas);
        }

        private void OnRulerMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;

            double mousePos = e.GetPosition(RulerCanvas).X;
            double currentValue = (int)Math.Clamp((mousePos / Scale) + ScrollOffset, 0, Maximum);

            if (_isSelectingRange)
            {
                // 正在选范围，更新 End 即可
                SelectionEnd =currentValue;
            }
            else
            {
                // 普通拖拽游标
                UpdateValueFromMouse(mousePos);
            }
        }

        private void OnRulerMouseUp(object sender, MouseButtonEventArgs e)
        {
            _isDragging = false;
            _isSelectingRange = false;
            Mouse.Capture(null);
        }

        private void UpdateValueFromMouse(double xPos)
        {
            double newValue = (xPos / Scale) + ScrollOffset;
            Value = (int)Math.Clamp(newValue, 0, Maximum);
            ValueChanged?.Invoke(Value);
        }

        // 支持 Ctrl + 滚轮缩放
        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                double zoom = e.Delta > 0 ? 1.1 : 0.9;
                Scale = Math.Clamp(Scale * zoom, 1, 1000);
                e.Handled = true;
            }
        }

        #endregion
    }
}

