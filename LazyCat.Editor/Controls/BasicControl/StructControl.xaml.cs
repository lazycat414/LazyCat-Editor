using LazyCat.Core;
using LazyCat.Editor.ViewModel;
using System.Collections.ObjectModel;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// StructControl.xaml 的交互逻辑
    /// </summary>
    public partial class StructControl : UserControl
    {
        // 引入标志位，用于区分是内部 UI 修改引起的 Value 改变，还是外部传入的新 Value
        private bool _isInternalUpdate = false;

        static bool is_internal = false;

        static readonly Dictionary<string, bool> dict = [];

        public StructControl()
        {
            InitializeComponent();

            expander.Expanded += Expander_Expanded;
            expander.Collapsed += Expander_Collapsed;

            UpdateRemote.Content = OnUpdateRemote;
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
            var control = (StructControl)d;
            if (control.Header == null) return;

            if (dict.TryGetValue(control.Header, out var v))
            {
                is_internal = true;
                control.expander.IsExpanded = v;
                is_internal = false;
            }
        }

        public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register("Header", typeof(string), typeof(StructControl), new PropertyMetadata("Header", OnComponentChanged));

        public string Header
        {
            get => (string)GetValue(HeaderProperty);
            set => SetValue(HeaderProperty, value);
        }
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(EP),
                typeof(EPNP),
                typeof(StructControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public EPNP EP
        {
            get => (EPNP)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public ObservableCollection<EPNP> InnerItems { get; } = [];

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (StructControl)d;

            // 如果是内部 Items 触发的修改，则不需要重新生成/更新 Items，直接返回
            if (control._isInternalUpdate) return;

            if (control.EP == null) return;

            var obj = control.EP.data.GetValue();

            if (obj == null) return;

            var eps = CEM.GetEPS(obj, 1);

            EEM.UpdateItem(control.InnerItems, control.EP.data, eps, control.UpdateRemote);
        }

        readonly Wrapper<UpdateRemoteAction> UpdateRemote = new();

        void OnUpdateRemote(EPNP inner_epnp)
        {
            // 开启标志位，表明接下来的 Value 变化是内部发起的
            _isInternalUpdate = true;

            try
            {
                if (EP == null) return;

                var obj = EP.data.GetValue();

                if (obj == null) return;

                var type = obj.GetType();

                var fi = type.GetField(inner_epnp.data.name);

                if (fi == null) return;

                EP.Save = inner_epnp.Save;
                EP.Snap = inner_epnp.Snap;

                fi.SetValue(obj, inner_epnp.data.GetValue());

                EP.data.SetValue(obj, EP.data.to.Type);

                EP.CallChanged();
            }
            finally
            {
                // 无论更新成功与否，最后都要重置标志位
                _isInternalUpdate = false;
            }
        }
    }
}
