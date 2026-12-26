using LazyCat.Core.Animations;
using System.Windows;
using System.Windows.Markup;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// InterpolationSelector.xaml 的交互逻辑
    /// </summary>
    public partial class InterpolationSelector : UserControl
    {
        public InterpolationSelector()
        {
            Values = Enum.GetValues<AnimInterpolation>();

            InitializeComponent();
       
        }

        public AnimInterpolation[] Values { get; private set;  }

        public static readonly DependencyProperty SelectedInterpolationProperty =
            DependencyProperty.Register("SelectedInterpolation", typeof(AnimInterpolation), typeof(InterpolationSelector),
                new FrameworkPropertyMetadata(AnimInterpolation.Linear, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedInterpolationChanged));

        public AnimInterpolation SelectedInterpolation
        {
            get => (AnimInterpolation)GetValue(SelectedInterpolationProperty);
            set => SetValue(SelectedInterpolationProperty,value);
        }

        public static readonly RoutedEvent InterpolationChangedEvent =
            EventManager.RegisterRoutedEvent(
                "InterpolationChanged",
                RoutingStrategy.Bubble,
                typeof(RoutedPropertyChangedEventHandler<AnimInterpolation>),
                typeof(InterpolationSelector));

        public event RoutedPropertyChangedEventHandler<AnimInterpolation> InterpolationChanged
        {
            add => AddHandler(InterpolationChangedEvent, value);
            remove => RemoveHandler(InterpolationChangedEvent, value);
        }

        private static void OnSelectedInterpolationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (InterpolationSelector)d;

            // 创建事件参数，包含旧值和新值
            var args = new RoutedPropertyChangedEventArgs<AnimInterpolation>(
                (AnimInterpolation)e.OldValue,
                (AnimInterpolation)e.NewValue,
                InterpolationChangedEvent);

            // 引发事件
            control.RaiseEvent(args);
        }

    }

    // 辅助类：用于在 XAML 中直接绑定 Enum 列表
    public class EnumBindingSourceExtension : MarkupExtension
    {
        public Type EnumType { get; set; }
        public EnumBindingSourceExtension(Type enumType) => EnumType = enumType;
        public override object ProvideValue(IServiceProvider serviceProvider) => Enum.GetValues(EnumType);
    }

}
