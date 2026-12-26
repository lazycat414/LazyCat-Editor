using System.Windows;

namespace LazyCat.Editor.Controls
{

    public partial class NJsonControl : UserControl
    {
        public NJsonControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty JsonProperty = DependencyProperty.Register(nameof(Json), typeof(string), typeof(NJsonControl), new PropertyMetadata(null));

        public string Json
        {
            get => (string)GetValue(JsonProperty);
            set => SetValue(JsonProperty, value);
        }


        public static readonly DependencyProperty TooBigProperty = DependencyProperty.Register(nameof(TooBig), typeof(bool), typeof(NJsonControl), new PropertyMetadata(false, OnTooBigChanged));

        public bool TooBig
        {
            get => (bool)GetValue(TooBigProperty);
            set => SetValue(TooBigProperty, value);
        }

        static private void OnTooBigChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is NJsonControl control)
            {
                var newValue = (bool)e.NewValue;
                control.JsonTB.Visibility = !newValue ? Visibility.Visible : Visibility.Collapsed;
                control.BTN.Visibility = !newValue ? Visibility.Visible : Visibility.Collapsed;
                control.TooLongTB.Visibility = newValue ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            Json = JsonTB.Text;
        }
    }
}
