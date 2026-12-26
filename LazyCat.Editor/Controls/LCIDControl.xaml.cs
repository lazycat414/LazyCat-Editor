using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Editor.ViewModel;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    public partial class LCIDControl : UserControl, IHandlePaste
    {
        public LCIDControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(LCIDControl), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(LCID), typeof(LCIDControl), new FrameworkPropertyMetadata(LCID.Zero, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public LCID Value
        {
            get => (LCID)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public void OnPaste(object[] copy_source, KeyEventArgs e)
        {
            if (copy_source.Length > 0 && copy_source[0] is LCID id)
            {
                if (DataContext is EPNP ep)
                {
                    if (ep.IsEnabled)
                    {
                        Value = id;
                    }
                }
            }  
        }


        public object[] OnCopy(KeyEventArgs e)
        {
            return [Value];
        }
    }
}
