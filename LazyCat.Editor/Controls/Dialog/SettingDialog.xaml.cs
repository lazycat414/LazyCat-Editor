using LazyCat.Core;
using LazyCat.Core.Settings;
using LazyCat.Editor.Controls.Setting;
using System.Collections.ObjectModel;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// SettingDialog.xaml 的交互逻辑
    /// </summary>
    public partial class SettingDialog : Window
    {
        public SettingDialog()
        {
            InitializeComponent();

            Loaded += SettingDialog_Loaded;
        }

        public ObservableCollection<SettingNode> Children { get; set; }= [];

        SettingVM Selected;

        private void SettingDialog_Loaded(object sender, RoutedEventArgs e)
        {
            Children.Clear();

            foreach (var n in DB.Settings.GetAll().OrderBy(t=>t.name))
            {
                var type = TypeMapper.Map(n.type);

                if (type == null) continue;

                if (type == typeof(PluginSetting)) continue;
                if (type == typeof(ShortcutSetting)) continue;

                if (type.IsAssignableTo(typeof(ISetting)) == false) continue;

                var show_name = T(n.GetLangKeyName());

                Children.Add(new SettingNode { Name = n.name, ShowName= show_name, id=n.ID });
            }
        }

        private void tv_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (tv.SelectedValue is SettingNode n)
            {
                if (DB.Settings.Query(n.id,out var s))
                {
                    Selected = new SettingVM(s);

                    ic.ItemsSource = Selected.Children;
                }         
            }
        }
    }

    public class SettingNode
    {
        public string Name { get; set; }

        public string ShowName { get; set; }


        public LCID id;

        public ObservableCollection<SettingNode> Children { get; set; } = [];
    }
}
