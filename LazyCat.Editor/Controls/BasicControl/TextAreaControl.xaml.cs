using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// TextAreaControl.xaml 的交互逻辑
    /// </summary>
    public partial class TextAreaControl : UserControl
    {
        public TextAreaControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(String), typeof(TextAreaControl), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public String Value
        {
            get => (String)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }
    }
}
