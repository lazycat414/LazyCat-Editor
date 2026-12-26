using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// BtnControl.xaml 的交互逻辑
    /// </summary>
    public partial class BtnControl : UserControl
    {
        public BtnControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BtnTextProperty = DependencyProperty.Register(nameof(BtnText), typeof(string), typeof(BtnControl), new PropertyMetadata("Click"));

        public string BtnText
        {
            get => (string)GetValue(BtnTextProperty);
            set => SetValue(BtnTextProperty, value);
        }

        public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(BtnControl));

        public ICommand Command
        {
            get => (ICommand)GetValue(CommandProperty);
            set => SetValue(CommandProperty, value);
        }

    }
}
