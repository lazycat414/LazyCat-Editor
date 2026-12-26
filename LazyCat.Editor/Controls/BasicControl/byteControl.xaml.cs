using System.Windows;

namespace LazyCat.Editor.Controls
{
    public partial class byteControl : UserControl
    {
        public byteControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(byteControl), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(byte), typeof(byteControl), new FrameworkPropertyMetadata((byte)0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public byte Value
        {
            get => (byte)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }
    }
}