using LazyCat.Core;
using LazyCat.Editor.ViewModel;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    public partial class EnumControl2 : UserControl
    {
        public EnumControl2()
        {
            InitializeComponent();

            this.DataContextChanged += EnumControl_DataContextChanged;
        }

        private void EnumControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            InitEnumOptions();
        }

        private void InitEnumOptions()
        {
            // 避免重复初始化 ItemsSource，只有当 EnumOptions 为 null 时才加载一次
            if (DataContext is EPNP epnp)
            {
                if (curr_type != epnp.data.to.Type)
                {
                    EnumOptions = EEM.UpdateOptions(TypeMapper.Map(epnp.data.to.Type));
                    curr_type = epnp.data.to.Type;
                }
            }
        }

        string curr_type;

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(object), typeof(EnumControl2),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public object Value
        {
            get => GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        // 修改为依赖属性，以便 XAML 绑定
        public static readonly DependencyProperty EnumOptionsProperty =
            DependencyProperty.Register("EnumOptions", typeof(IEnumerable<EnumMember>), typeof(EnumControl2), new PropertyMetadata(null));

        public IEnumerable<EnumMember> EnumOptions
        {
            get => (IEnumerable<EnumMember>)GetValue(EnumOptionsProperty);
            set => SetValue(EnumOptionsProperty, value);
        }


        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (EnumControl2)d;

            // 如果 DataContext 加载较慢，尝试补救初始化一次
            if (e.NewValue != null)
            {
                control.InitEnumOptions();
            }
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(EnumControl2), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

    }

}