using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Editor.Controls;
using LazyCat.Services.Reqs;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.ViewModel
{
    public class ResVM : ViewModelBase, IVMCollection, IEventHandler<GetResDataRes>, IAdaptiveControlCompatible
    {

        public readonly LCID rid;

        public readonly int slot;

        public ObservableCollection<ViewModelBase> Children { get; } = [];

        public Visibility Removeable => Visibility.Collapsed;

        public Visibility Cloneable => Visibility.Collapsed;

        public ICommand RemoveCommand => null;

        public ICommand CopyCommand => null;

        public string Header { get; set; }

        public Core.ResourceType Type { get; private set; }

        public ResVM(GetResDataRes res)
        {
            this.rid = res.rid;
            this.slot= res.slot;
            Type = res.type;

            OpenGlobalParaDialog = new RelayCommand(OpenDialog);

            Items.CollectionChanged += Items_CollectionChanged;

            Header = res.name;

            Init(res);

            Children = [this];
        }

        void OpenDialog(object obj)
        {
            GlobalParaDialog dia = new GlobalParaDialog();
            dia.ShowDialog();
        }

        void Init(GetResDataRes e)
        {
            ClearItems();

            if (e.Properties != null)
            {
                foreach (var kv in e.Properties)
                {
                    Items.Add(new EPNP(kv));
                }
            }
        }

        private void Items_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            // 处理新加入的项
            if (e.NewItems != null)
            {
                foreach (EPNP item in e.NewItems)
                    item.UpdateRemote.Content = Item_PropertyChanged;
            }

            // 处理移除的项（解除监听防止内存泄漏）
            if (e.OldItems != null)
            {
                foreach (EPNP item in e.OldItems)
                    item.Dispose();
            }
        }

        private void Item_PropertyChanged(EPNP kvnp)
        {
            if (kvnp.IsSyncing) return;

            Socket.Send(new SetResDataReq
            {
                rid = rid,
                container_name = kvnp.DictName,
                para = kvnp.data,
                snap = kvnp.Snap,
                save = kvnp.Save
            });
        }

        public ObservableCollection<EPNP> Items
        {
            get => _Items;
        }

        readonly ObservableCollection<EPNP> _Items = [];

        public ICommand OpenGlobalParaDialog { get; set; }

        void ClearItems()
        {
            foreach (var item in Items)
            {
                item.Dispose();
            }

            Items.Clear();
        }

        public override void OnNeedUpdate()
        {
            Socket.Send(new GetResDataReq { rid = rid, mode = 1 , slot=slot });
        }

        void IEventHandler<GetResDataRes>.Handle(GetResDataRes e)
        {


            if (e.mode != 1) return;

            if (e.slot != slot) return;

            if (e.success == false) return;

            if (!(e.rid == rid)) return;

            //using SimpleLost s = new(1000);

            Type = e.type;

            EEM.SyncEPS(Items, e.Properties);
        }
    }
}
