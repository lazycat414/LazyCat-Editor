using LazyCat.Core;
using LazyCat.Editor.ViewModel;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    public partial class EnumControl : UserControl
    {
        public EnumControl()
        {
            InitializeComponent();
            // 监听 DataContext 变化，用来初始化下拉框数据源
            this.DataContextChanged += EnumControl_DataContextChanged;
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(EnumControl), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        // 核心属性：绑定的枚举值
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(object), typeof(EnumControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public object Value
        {
            get => GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public string DisplayName { get; set; }

        // 提供给 ComboBox 的选项列表
        public IEnumerable<EnumMember> EnumOptions { get; private set; }

        private void EnumControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            InitEnumOptions();
        }

        string curr_type;

        private void InitEnumOptions()
        {
            // 避免重复初始化 ItemsSource，只有当 EnumOptions 为 null 时才加载一次
            if (DataContext is EPNP epnp)
            {
                if (curr_type != epnp.data.to.Type)
                {
                    DisplayName = EEM.GetDisplayName(epnp.data.to);

                    // 关键修复 1：给 EnumOptions 赋值！
                    EnumOptions = EEM.UpdateOptions(TypeMapper.Map(epnp.data.to.Type));

                    // 赋值给 ComboBox 的 ItemsSource
                    cmbEnum.ItemsSource = EnumOptions;

                    curr_type = epnp.data.to.Type;
                }
            }
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (EnumControl)d;

            // 如果 DataContext 加载较慢，尝试补救初始化一次
            if (e.NewValue != null && control.EnumOptions == null)
            {
                control.InitEnumOptions();
            }

        }
    }

    public class EnumMember
    {
        public WeaktypeObject to;

        public object Value
        {
            get => to?.Value;
            set
            {
                if (to == null) return;
                to.SetValue(value, to.Type);
            }
        }

        public string DisplayName { get; set; }
    }
}