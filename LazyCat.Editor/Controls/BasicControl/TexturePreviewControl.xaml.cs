using LazyCat.Core;
using System.Windows;
using System.Windows.Controls;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// TexturePreviewControl.xaml 的交互逻辑
    /// </summary>
    public partial class TexturePreviewControl : UserControl
    {
   
        public TexturePreviewControl()
        {
            InitializeComponent();

            Unloaded += TexturePreviewControl_Unloaded;
        }


        public static readonly DependencyProperty ValueProperty =
         DependencyProperty.Register(nameof(Value), typeof(LCID), typeof(TexturePreviewControl), new FrameworkPropertyMetadata(LCID.Zero, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public LCID Value
        {
            get => (LCID)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public static readonly DependencyProperty ThumbnailProperty = DependencyProperty.Register("Thumbnail", typeof(string), typeof(TexturePreviewControl));

        public string Thumbnail
        {
            get => (string)GetValue(ThumbnailProperty);
            set => SetValue(ThumbnailProperty, value);
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var ctrl = (TexturePreviewControl)d;
            if (e.NewValue == null) return;

            if (DB.Resource.Query(t => t.rid == ctrl.Value, out var r))
            {
                if (r.thum != null)
                {
                    ctrl.Thumbnail = CEM.ToFilePath(r.thum);
                    return;

                }
            }

            ctrl.Thumbnail = null;
        }


        private void TexturePreviewControl_Unloaded(object sender, RoutedEventArgs e)
        {
            ImageC.Source = null;
        }

    }
}
