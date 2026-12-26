using LazyCat.Core;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Key = System.Windows.Input.Key;

namespace LazyCat.Editor.Controls
{

    internal interface IEPNPTrigger
    {
        bool Snap { get; set; }

        bool Save { get; set; }

        void CallChanged();
    }

    /// <summary>
    /// FloatSliderControl.xaml 的交互逻辑
    /// </summary>
    public partial class FloatSliderControl : UserControl
    {
        public FloatSliderControl()
        {
            InitializeComponent();

            DataContextChanged += FloatSliderControl_DataContextChanged;
        }

        private void FloatSliderControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (DataContext is IEPNPTrigger t) t.Init();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(FloatSliderControl), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }


        // 当前值
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(float), typeof(FloatSliderControl),
                new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public float Value
        {
            get => (float)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        // 最小值
        public static readonly DependencyProperty MinimumProperty =
            DependencyProperty.Register("Minimum", typeof(float), typeof(FloatSliderControl), new PropertyMetadata(0f));

        public float Minimum
        {
            get => (float)GetValue(MinimumProperty);
            set => SetValue(MinimumProperty, value);
        }

        // 最大值
        public static readonly DependencyProperty MaximumProperty =
            DependencyProperty.Register("Maximum", typeof(float), typeof(FloatSliderControl), new PropertyMetadata(1f));

        public float Maximum
        {
            get => (float)GetValue(MaximumProperty);
            set => SetValue(MaximumProperty, value);
        }

        private void Slider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is IEPNPTrigger t) t.Save();
        }
        private void Slider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is IEPNPTrigger t) t.Snap();
        }

        private void Slider_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Up || e.Key == Key.Down)
            {
                if (DataContext is IEPNPTrigger t) t.SnapAndSave();
            }
        }

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            //if (e.Key == Key.Enter)
            //{
            //    DependencyObject parent = VisualTreeHelper.GetParent(this);
            //    while (parent != null && !(parent is FocusManager))
            //    {
            //        if (parent is UIElement element && element.Focusable)
            //        {
            //            element.Focus();
            //            break;
            //        }
            //        parent = VisualTreeHelper.GetParent(parent);
            //    }
            //    Keyboard.ClearFocus();
            //}
            //base.OnKeyDown(e);
        }



        private void TextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (DataContext is IEPNPTrigger t) t.Snap();
        }
    }
}
