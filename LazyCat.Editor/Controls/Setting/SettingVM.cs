using LazyCat.Core;
using LazyCat.Core.Settings;
using LazyCat.Editor.ViewModel;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.Controls.Setting
{
    public class SettingVM : ViewModelBase, IVMCollection, IAdaptiveControlCompatible
    {
        LazyCat.Core.DB.Setting setting;

        public Visibility Removeable => Visibility.Collapsed;

        public Visibility Cloneable => Visibility.Collapsed;

        public ICommand RemoveCommand => null;

        public ICommand CopyCommand => null;

        public string Header { get; set; } = "";

        internal SettingVM(LazyCat.Core.DB.Setting setting)
        {
            this.setting = setting;

            Children = [this];

            var obj = CEM.DeSerialize(setting.json, setting.type);

            Header = T($"T:{obj.GetType().FullName}");

            Refresh(obj);
        }

        void Update(EPNP epnp)
        {
            var obj = CEM.DeSerialize(setting.json, setting.type);

            if(string.IsNullOrEmpty(epnp.DictName))
            {
                CEM.SetValue(obj, epnp.data);
            }
            else
            {
                CEM.SetValue(obj, epnp.DictName, epnp.data);
            }

            setting.json = CEM.Serialize(obj);

            DB.Settings.Set(obj, true);

            if (obj is ISetting s)
            {
                s.OnUpdate();
            }

           Refresh(obj);
        }

        void Refresh(object obj)
        {
            var Properties = CEM.GetEPS(obj);

            EEM.SyncEPS(Items, Properties);

            foreach (var i in Items)
            {
                i.UpdateRemote.Content = Update;
            }
        }

        public ObservableCollection<ViewModelBase> Children { get; } = [];

        public ObservableCollection<EPNP> Items
        {
            get => _Items;
        }

        readonly ObservableCollection<EPNP> _Items=[];
    }

    internal class SettingDto
    {
        public LazyCat.Core.DB.Setting setting;
    }
}
