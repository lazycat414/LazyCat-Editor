using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// ulongControl.xaml 的交互逻辑
    /// </summary>
    public partial class ulongControl : UserControl
    {
        public ulongControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(ulongControl), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(ulong), typeof(ulongControl), new FrameworkPropertyMetadata((ulong)0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public ulong Value
        {
            get => (ulong)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }
    }
}

