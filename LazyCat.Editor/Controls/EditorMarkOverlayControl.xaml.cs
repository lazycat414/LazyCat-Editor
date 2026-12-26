using LazyCat.Core.Event;
using LazyCat.Core.Settings;
using LazyCat.Services.Reqs;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// EditorMarkOverlayControl.xaml 的交互逻辑
    /// </summary>
    public partial class EditorMarkOverlayControl : UserControl
        ,IEventHandler<TickEvent>
    {
        public EditorMarkOverlayControl()
        {
            InitializeComponent();

            EditorShared.EventBus.Reg(this);
        }

        #region Dependency Properties

        // 1. Collider
        public static readonly DependencyProperty IsColliderEnabledProperty =
            DependencyProperty.Register(nameof(IsColliderEnabled), typeof(bool), typeof(EditorMarkOverlayControl),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSettingPropertyChanged));

        public bool IsColliderEnabled
        {
            get => (bool)GetValue(IsColliderEnabledProperty);
            set => SetValue(IsColliderEnabledProperty, value);
        }

        // 2. Sensor
        public static readonly DependencyProperty IsSensorEnabledProperty =
            DependencyProperty.Register(nameof(IsSensorEnabled), typeof(bool), typeof(EditorMarkOverlayControl),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSettingPropertyChanged));

        public bool IsSensorEnabled
        {
            get => (bool)GetValue(IsSensorEnabledProperty);
            set => SetValue(IsSensorEnabledProperty, value);
        }

        // 3. UIFocus
        public static readonly DependencyProperty IsUIFocusEnabledProperty =
            DependencyProperty.Register(nameof(IsUIFocusEnabled), typeof(bool), typeof(EditorMarkOverlayControl),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSettingPropertyChanged));

        public bool IsUIFocusEnabled
        {
            get => (bool)GetValue(IsUIFocusEnabledProperty);
            set => SetValue(IsUIFocusEnabledProperty, value);
        }

        #endregion

        #region 回调处理（留空供您后续填充具体逻辑）

        static void OnSettingPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (EditorMarkOverlayControl)d;

            if (control._is_inter_update) return;

            var newSetting = DB.Settings.Get<EditorMarkSetting>();
            newSetting.Collider = control.IsColliderEnabled;
            newSetting.Sensor = control.IsSensorEnabled;
            newSetting.UIFocus = control.IsUIFocusEnabled;

            DB.Settings.Set(newSetting,true);        

            if (EEM.IsRemoteMode())
            {
                Socket.Send(new ReloadSettingReq { ms = newSetting });
            }
        }

        bool _is_inter_update;

        void IEventHandler<TickEvent>.Handle(TickEvent e)
        {
            _is_inter_update = true;

            var newSetting = DB.Settings.Get<EditorMarkSetting>();

            IsColliderEnabled = newSetting.Collider;
            IsSensorEnabled = newSetting.Sensor;
            IsUIFocusEnabled = newSetting.UIFocus;

            _is_inter_update = false;
        }

        #endregion
    }
}

