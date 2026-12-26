using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{
    public class SyncSafeTextBox : TextBox
    {
        // --- 依赖属性定义 ---

        public SyncSafeTextBox()
        {
            IsUndoEnabled = false; //
            this.CommandBindings.Add(new CommandBinding(ApplicationCommands.Undo, ExecuteCustomUndo, CanExecuteCustomUndo));

            DataContextChanged += SyncSafeTextBox_DataContextChanged;
        }

        private void SyncSafeTextBox_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (DataContext is IEPNPTrigger t) t.Init();
        }

        private void CanExecuteCustomUndo(object sender, CanExecuteRoutedEventArgs e)
        {
            // 判断你的自定义阶段撤销管理器是否可以撤销
            e.CanExecute = true; // 例如：YourUndoManager.CanUndo();
            e.Handled = true;
        }

        private void ExecuteCustomUndo(object sender, ExecutedRoutedEventArgs e)
        {
            e.Handled = true;

            //var focusScope = FocusManager.GetFocusScope(this);
            //FocusManager.SetFocusedElement(focusScope, null);

            //// 2. 将键盘焦点转移到父级窗口，确保底层键盘事件依然能被响应
            //var parentWindow = Window.GetWindow(this);
            //if (parentWindow != null)
            //{
            //    parentWindow.Focus();
            //}
        }

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(string), typeof(SyncSafeTextBox),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public static readonly DependencyProperty IsScrollEnabledProperty =
            DependencyProperty.Register(nameof(IsScrollEnabled), typeof(bool), typeof(SyncSafeTextBox), new PropertyMetadata(true));

        public bool IsScrollEnabled
        {
            get => (bool)GetValue(IsScrollEnabledProperty);
            set => SetValue(IsScrollEnabledProperty, value);
        }

        // 这里的 ScrollStep 作为基础缩放系数。由于使用了非线性，该值可以适当调小一些（例如 0.01 或 0.05）
        public double ScrollStep { get; set; } = 0.001;

        // 非线性指数：1.0 为线性，大于 1.0 时，拖拽越远，数值变化越快。推荐 1.5 到 2.0 之间。
        public double AccelerationExponent { get; set; } = 1.8;

        public string Value
        {
            get => (string)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        // --- 拖动状态变量 ---
        private bool _isDragging = false;
        private Point _startMousePosition;
        private double _startValue;

        // --- 核心逻辑：Ctrl + 鼠标左键拖动修改数值 ---

        protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
        {
            if (IsScrollEnabled && Keyboard.Modifiers == ModifierKeys.Control && e.ChangedButton == MouseButton.Left)
            {
                if (double.TryParse(this.Text, out double currentValue))
                {
                    _isDragging = true;
                    _startValue = currentValue;
                    _startMousePosition = e.GetPosition(this);

                    this.CaptureMouse();
                    this.Focus();
                    this.SelectAll();

                    //if (DataContext is IEPNPTrigger t) t.Snap();

                    e.Handled = true;
                }
            }
            base.OnPreviewMouseDown(e);
        }

        protected override void OnPreviewMouseMove(MouseEventArgs e)
        {
            if (_isDragging)
            {
                Point currentMousePosition = e.GetPosition(this);

                // 计算横向偏移量
                double deltaX = currentMousePosition.X - _startMousePosition.X;

                // 引入非线性计算：
                // 1. 保留符号（确定是增加还是减少）
                double direction = Math.Sign(deltaX);
                // 2. 取绝对值
                double absDeltaX = Math.Abs(deltaX);
                // 3. 进行幂运算，从而实现距离越远，变化越快的效果
                double nonLinearDelta = direction * Math.Pow(absDeltaX, AccelerationExponent);

                // 根据非线性偏移量和基础步长计算新数值
                double newValue = _startValue + nonLinearDelta * ScrollStep;

                // 更新文本（保留两位小数）
                this.Text = newValue.ToString("F2");

                this.SelectAll();

                e.Handled = true;
            }
            base.OnPreviewMouseMove(e);
        }

        protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
        {
            if (_isDragging && e.ChangedButton == MouseButton.Left)
            {
                _isDragging = false;
                this.ReleaseMouseCapture();

                if (DataContext is IEPNPTrigger t) t.Save();

                e.Handled = true;
            }

            base.OnPreviewMouseUp(e);

 
        }

        // --- 数据同步逻辑 ---

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var tb = (SyncSafeTextBox)d;

            if (!tb.IsFocused && !tb._isDragging)
            {
                tb.Text = e.NewValue?.ToString();
            }
        }

        protected override void OnTextChanged(TextChangedEventArgs e)
        {
            base.OnTextChanged(e);
            Value = this.Text;
        }

        protected override void OnLostFocus(RoutedEventArgs e)
        {
            base.OnLostFocus(e);

            if (_isDragging)
            {
                _isDragging = false;
                this.ReleaseMouseCapture();
            }

            this.Text = Value;

            if (DataContext is IEPNPTrigger t)
            {
                t.Save();
            }
        }

        protected override void OnGotFocus(RoutedEventArgs e)
        {
            base.OnGotFocus(e);

            if (DataContext is IEPNPTrigger t)
            {
                t.Snap();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                DependencyObject parent = VisualTreeHelper.GetParent(this);

                while (parent != null && !(parent is FocusManager))
                {
                    if (parent is UIElement element && element.Focusable)
                    {
                        element.Focus();
                        break;
                    }
                    parent = VisualTreeHelper.GetParent(parent);
                }
                Keyboard.ClearFocus();
            }
            base.OnKeyDown(e);
        }
    }
}