using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Editor.Controls;
using LazyCat.Services.Reqs;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.ViewModel
{



    public class NComponentVM : ViewModelBase, IEventHandler<GetComponentDataRes>, IAdaptiveControlCompatible
    {
        public LCID NodeID => dto.node_id;

        public LCID SceneID => dto.scene_id;

        public LCID ComponentID => dto.component_id;

        public byte Type => dto.type;

        ComponentDataDto dto;

        public string Header => dto.Name;


        public Visibility Removeable => dto.removeable ? Visibility.Visible :Visibility.Collapsed;

        public Visibility Cloneable => dto.component_id.IsValid? Visibility.Visible : Visibility.Collapsed;

        public ICommand RemoveCommand { get; private set; }

        public ICommand CopyCommand { get; private set; }


        public NComponentVM(ComponentDataDto pk)
        {
            this.dto = pk;

            Items.CollectionChanged += Items_CollectionChanged;

            Init(pk);

            RemoveCommand = new RelayCommand(_RemoveCommand);
            CopyCommand = new RelayCommand(_CopyCommand);
        }

        void _RemoveCommand(object _)
        {
            Socket.Send(new RemoveComponentReq
            {
                scene_id = dto.scene_id,
                node_id = dto.node_id,
                component_id = dto.component_id
            });
        }

        void _CopyCommand(object _)
        {
            EditorShared.CopySource = [new CopyComInfo
            {
                com_id = dto.component_id,
                node_id = dto.node_id,
                scene_id= dto.scene_id
            }];

            ILogger.GlobalLogger.Info($"Copy s:{dto.scene_id} n:{dto.node_id} c:{dto.component_id}");
        }

        void Init(ComponentDataDto e)
        {
            ClearItems();

            if (e.Properties != null)
            {
                foreach (var kv in e.Properties)
                {
                    var ep = new EPNP(kv);
                    Items.Add(ep);
                }
            }
        }



        void ClearItems()
        {
            foreach (var item in Items)
            {
                item.Dispose();
            }

            Items.Clear();
        }

        private void Items_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null)
            {
                foreach (EPNP item in e.NewItems)
                {
                    item.UpdateRemote.Content = Item_PropertyChanged;
                }
            
            }

            if (e.OldItems != null)
            {
                foreach (EPNP item in e.OldItems)
                    item.Dispose();
            }
        }

        private void Item_PropertyChanged(EPNP kvnp)
        {
            if (kvnp.IsSyncing) return;

            var nodes = !kvnp.Batchable ? [dto.node_id] : MainWindow.Instance.HierarchyTree.SelectedNodes.Select(t => t.node_id).ToArray();

            //节点切换了,数据还没刷新
            if (nodes.Contains(dto.node_id) == false) return;

            Socket.Send(new SetComponentDataReq
            {
                component_type = dto.component_type,
                node_ids = nodes,
                scene_id = dto.scene_id,
                data = kvnp.data.AsValueCarrier(),
                container_name = kvnp.DictName,
                snap = kvnp.Snap,
            });

        }

        public ObservableCollection<EPNP> Items { get; private set; } = [];



        void IEventHandler<GetComponentDataRes>.Handle(GetComponentDataRes e)
        {
            if (e.success == false) return;

            if (dto.IsSameComponent(e.dto)==false) return;

            this.dto = e.dto;

            EEM.SyncEPS(Items, e.dto.Properties);
        }

        public override void OnNeedUpdate()
        {
            Socket.Send(new GetComponentDataReq
            {
                component_id = dto.component_id,
                node_id = dto.node_id,
                scene_id = dto.scene_id
            });
        }
    }


}
