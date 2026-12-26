using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// MediaControl.xaml 的交互逻辑
    /// </summary>
    public partial class MediaControl : UserControl
    {
        public MediaControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(string), typeof(MediaControl));

        public string Value
        {
            get => (string)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            audioPlayer.Stop();
            audioPlayer.Play();
        }

        private void Pause_Click(object sender, RoutedEventArgs e)
        {
            audioPlayer.Pause();
        }

        private void Stop_Click(object sender, RoutedEventArgs e)
        {
            audioPlayer.Stop();
        }

    }
}
