using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Editor.Controls;
using LazyCat.Reqs;
using LazyCat.Services.Reqs;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.ViewModel
{

    public class AddComponentVM : ViewModelBase, IAdaptiveControlCompatible
    {
        public EPNP[] Items { get; private set; }


        public string Header { get; set; }

        public Action<string> OnSelected;

        public Visibility Removeable => Visibility.Collapsed;

        public Visibility Cloneable => Visibility.Collapsed;

        public ICommand RemoveCommand => null;

        public ICommand CopyCommand => null;

        public ComponentWorkOn WorkOn { get; set; }



        public AddComponentVM()
        {
            OpenDialog = new RelayCommand(_OpenDialog);

            Items = [new EPNP(new EPData { eptype = EPType.Btn, name = T(LangKey.Editor_NewComponent) })
            {
                Command= OpenDialog
            }];
        }

        readonly ICommand OpenDialog;

        void _OpenDialog(object _)
        {
            var dialog = new ComponentsDialog(WorkOn);

            if (dialog.ShowDialog() == true)
            {
                var selectedType = dialog.SelectedComponentType;

                OnSelected?.Invoke(selectedType);
            }
        }

    }

    public interface IVMCollection
    {

        void OnNeedUpdate();

        ObservableCollection<ViewModelBase> Children { get; }
    }

    public class NNodeVM : ViewModelBase, IVMCollection, 
        IEventHandler<GetComponentIDSRes>
    {
        public ObservableCollection<ViewModelBase> Children { get; } = [];

        public LCID NodeID { get; private set; }

        public LCID SceneID { get; private set; }

        public NNodeVM(GetNodeRes res)
        {
            NodeID = res.node_id;

            SceneID = res.scene_id;

            Children = new ObservableCollection<ViewModelBase>(res.components.Select(t => new NComponentVM(t)));

            Children.Add(new AddComponentVM { OnSelected = NewComponent, WorkOn= res.is_uinode? ComponentWorkOn.UINode:ComponentWorkOn.Node  });
        }

        void NewComponent(string selectedType)
        {
            Socket.Send(new AddComponentReq
            {
                node_id = NodeID,
                scene_id = SceneID,
                component_type = selectedType
            });
        }


        public override void OnNeedUpdate()
        {
            foreach (var v in Children)
            {
                v.OnNeedUpdate();
            }

            SyncComponent();
        }

        void SyncComponent()
        {
            using var ids = CEM.TempList<LCID>();

            foreach (var c in Children)
            {
                if (c is NComponentVM vm && vm.Type == 0)
                {
                    ids.Add(vm.ComponentID);
                }
            }

            Socket.Send(new GetComponentIDSReq
            {
                node_id = NodeID,
                scene_id = SceneID,
                ids = ids.ToArray()
            });
        }

        void Replace(ComponentDataDto dto)
        {
            for (int i = 0; i < Children.Count; i++)
            {
                if (Children[i] is NComponentVM vm)
                {
                    if (vm.ComponentID == dto.component_id)
                    {
                        Children[i] = new NComponentVM(dto);

                        return;
                    }
                }
            }

            if (Children.Count > 0 && Children.Last() is AddComponentVM)
            {
                Children.Insert(Children.Count - 1, new NComponentVM(dto));
            }
            else
            {
                Children.Add(new NComponentVM(dto));
            }
        }

        void Remove(LCID id)
        {
            for (int i = 0; i < Children.Count; i++)
            {
                if (Children[i] is NComponentVM vm)
                {
                    if (vm.ComponentID == id)
                    {
                        Children.RemoveAt(i);

                        return;
                    }
                }
            }

        }

        void IEventHandler<GetComponentIDSRes>.Handle(GetComponentIDSRes e)
        {
            if (e.miss == null && e.excessive == null) return;

            if (e.miss != null)
            {
                foreach (var dto in e.miss)
                {
                    Replace(dto);
                }
            }

            if (e.excessive != null)
            {
                foreach (var id in e.excessive)
                {
                    Remove(id);
                }
            }
        }
    }
}
