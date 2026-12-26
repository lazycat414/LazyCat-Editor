using LazyCat.Core;
using System.Windows;

namespace LazyCat.Editor.Controls
{

    public partial class YamlControl : UserControl
    {
        public YamlControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty YamlProperty = DependencyProperty.Register(nameof(Yaml), typeof(string), typeof(YamlControl), new PropertyMetadata(null));

        public string Yaml
        {
            get => (string)GetValue(YamlProperty);
            set => SetValue(YamlProperty, value);
        }

        public static readonly DependencyProperty TooBigProperty = DependencyProperty.Register(nameof(TooBig), typeof(bool), typeof(YamlControl), new PropertyMetadata(false, OnTooBigChanged));

        public bool TooBig
        {
            get => (bool)GetValue(TooBigProperty);
            set => SetValue(TooBigProperty, value);
        }

        static private void OnTooBigChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is YamlControl control)
            {
                var newValue = (bool)e.NewValue;
                control.YamlTB.Visibility = !newValue ? Visibility.Visible : Visibility.Collapsed;
                control.BTN.Visibility = !newValue ? Visibility.Visible : Visibility.Collapsed;
                control.TooLongTB.Visibility = newValue ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            Yaml = YamlTB.Text;
        }
    }
}
