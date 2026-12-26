using System.Windows;
using System.Windows.Input;
namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// ShaderControl.xaml 的交互逻辑
    /// </summary>
    public partial class ShaderControl : UserControl
    {
        public ShaderControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(string), typeof(ShaderControl), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public string Value
        {
            get => (string)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public void OnClick(object sender, MouseButtonEventArgs e)
        {
            var re = new ShaderDialog();

            re.Owner = MainWindow.Instance;

            re.ShowDialog();

            Value = re.Type;
        }

    }
}
