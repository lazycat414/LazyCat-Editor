using LazyCat.Base;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    public partial class StringControl : UserControl
    {
        public StringControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(StringControl), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(String), typeof(StringControl), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public String Value
        {
            get => (String)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

    }
}
