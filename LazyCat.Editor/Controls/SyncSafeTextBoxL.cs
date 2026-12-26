using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{
    public class SyncSafeTextBoxL : TextBox
    {
        public SyncSafeTextBoxL()
        {
            IsUndoEnabled = false; //
            this.CommandBindings.Add(new CommandBinding(ApplicationCommands.Undo, ExecuteCustomUndo, CanExecuteCustomUndo));

            DataContextChanged += SyncSafeTextBoxL_DataContextChanged;
        }

        private void SyncSafeTextBoxL_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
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
            DependencyProperty.Register("Value", typeof(string), typeof(SyncSafeTextBoxL),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public static readonly DependencyProperty IsScrollEnabledProperty =
            DependencyProperty.Register(nameof(IsScrollEnabled), typeof(bool), typeof(SyncSafeTextBoxL), new PropertyMetadata(true));

        public bool IsScrollEnabled
        {
            get => (bool)GetValue(IsScrollEnabledProperty);
            set => SetValue(IsScrollEnabledProperty, value);
        }

        // 默认步进，如果是百分比建议 1，如果是像素建议 1
        public double ScrollStep { get; set; } = 0.1;

        public string Value
        {
            get => (string)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        // --- 拖动状态变量 ---
        private bool _isDragging = false;
        private Point _startMousePosition;
        private double _startValue;
        private bool _isPercent = false; // 记录拖动开始时是否包含百分号


        protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
        {
            if (IsScrollEnabled && Keyboard.Modifiers == ModifierKeys.Control && e.ChangedButton == MouseButton.Left)
            {
                string currentText = this.Text.Trim();
                if (string.IsNullOrEmpty(currentText)) currentText = "0";

                _isPercent = currentText.EndsWith("%");
                string numericPart = _isPercent ? currentText.TrimEnd('%') : currentText;

                // 尝试解析纯数字部分
                if (double.TryParse(numericPart, out double numericValue))
                {
                    _isDragging = true;
                    _startValue = numericValue;
                    _startMousePosition = e.GetPosition(this);

                    this.CaptureMouse();
                    this.Focus();
                    this.SelectAll();

                    e.Handled = true;

                   // if (DataContext is IEPNPTrigger t) t.Snap();

                }
            }
            base.OnPreviewMouseDown(e);
        }

        protected override void OnPreviewMouseMove(MouseEventArgs e)
        {
            if (_isDragging)
            {
                Point currentMousePosition = e.GetPosition(this);

                // 左右滑动 (X轴)
                double deltaX = currentMousePosition.X - _startMousePosition.X;

                // 上下滑动 (Y轴) - 向上移动 Y 变小，因此用 初始Y - 当前Y 作为正向增量
                double deltaY = _startMousePosition.Y - currentMousePosition.Y;

                // 左右滑动为基准变化，上下滑动为基准变化的 0.1 倍
                double changeX = deltaX * ScrollStep;
                double changeY = 0;

                double newValue = _startValue + changeX + changeY;

                // 重新组装字符串：数值 + (如果是百分比就加%，否则不加)
                string newText = newValue.ToString("F2");
                if (_isPercent)
                {
                    newText += "%";
                }

                this.Text = newText;

                // 拖动过程中保持全选状态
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
                e.Handled = true;

                if (DataContext is IEPNPTrigger t) t.Save();

            }
            base.OnPreviewMouseUp(e);

        }

        // --- 数据同步逻辑 ---

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var tb = (SyncSafeTextBoxL)d;
            // 仅当没有焦点且未在拖动时，接受外部更新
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

        protected override void OnGotFocus(RoutedEventArgs e)
        {
            base.OnGotFocus(e);

            if (DataContext is IEPNPTrigger t)
            {
                t.Snap();
            }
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

            if (DataContext is IEPNPTrigger t) t.Save();

        }

        // 处理回车键失去焦点，触发 LostFocus 同步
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