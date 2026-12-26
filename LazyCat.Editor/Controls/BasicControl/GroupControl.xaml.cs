using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// GroupControl.xaml 的交互逻辑
    /// </summary>
    public partial class GroupControl : UserControl
    {

        static bool is_internal = false;

        static readonly Dictionary<string,bool> dict= [];

        public GroupControl()
        {
            InitializeComponent();

            expander.Expanded += Expander_Expanded;
            expander.Collapsed += Expander_Collapsed;
        }

        void Expander_Collapsed(object sender, RoutedEventArgs e)
        {
            e.Handled = true;

            if (!is_internal)
            {
                if (Header == null) return;
                dict[Header] = false;
            }
        }

        void Expander_Expanded(object sender, RoutedEventArgs e)
        {
            e.Handled = true;

            if (!is_internal)
            {
                if (Header == null) return;
                dict[Header] = true;
            }
        }

        private static void OnComponentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (GroupControl)d;
            if (control.Header == null) return;

            if (dict.TryGetValue(control.Header, out var v))
            {
                is_internal = true;
                control.expander.IsExpanded = v;
                is_internal = false;
            }  
        }


        public static readonly DependencyProperty HeaderProperty =
              DependencyProperty.Register("Header", typeof(string), typeof(GroupControl), new PropertyMetadata("Header", OnComponentChanged));

        public string Header
        {
            get => (string)GetValue(HeaderProperty);
            set => SetValue(HeaderProperty, value);
        }

    }
}
