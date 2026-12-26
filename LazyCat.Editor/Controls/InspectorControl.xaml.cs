using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Editor.ViewModel;
using LazyCat.Services.Reqs;
using LazyCat.Shared;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{

    /// <summary>
    /// InspectorControl.xaml 的交互逻辑
    /// </summary>
    public partial class InspectorControl : UserControl
        , IEventHandler<GetResDataRes>
        , IEventHandler<GetNodeRes>
        , IEventHandler<GetComponentDataRes>
        , IEventHandler<TickEvent>
        , IEventHandler<BeginALCUnloadEvent>
        , IEventHandler<AfterALCReloadEvent>
        , IEventHandler<NodeSelectedEvent>
    {
        public InspectorControl()
        {
            InitializeComponent();

            DataContextChanged += InspectorControl_DataContextChanged;

            EditorShared.EventBus.Reg(this);
        }

        internal int Slot;

        private void InspectorControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            // 1.处理旧 Target 的注销
            if (e.OldValue is IVMCollection oldVM)
            {
                UnregisterChildren(oldVM.Children);
                oldVM.Children.CollectionChanged -= OnChildrenCollectionChanged;

                if (e.OldValue is IEventHandler eh)
                {
                    EditorShared.EventBus.UnReg(eh);
                }
            }

            // 2. 处理新 Target 的注册
            if (e.NewValue is IVMCollection newVM)
            {
                RegisterChildren(newVM.Children);
                newVM.Children.CollectionChanged += OnChildrenCollectionChanged;


                if (e.NewValue is IEventHandler eh)
                {
                    EditorShared.EventBus.Reg(eh);
                }
            }
        }

        public IVMCollection Target => DataContext as IVMCollection;

        // 处理动态增删组件时的事件注册
        private void OnChildrenCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null) UnregisterChildren(e.OldItems);

            if (e.NewItems != null) RegisterChildren(e.NewItems);

        }

        static void RegisterChildren(System.Collections.IList children)
        {
            if (children == null) return;

            foreach (var v in children)
                if (v is IEventHandler e) EditorShared.EventBus.Reg(e);
        }

        static void UnregisterChildren(System.Collections.IList children)
        {
            if (children == null) return;

            foreach (var v in children)
                if (v is IEventHandler e) EditorShared.EventBus.UnReg(e);
        }

        // 轮询逻辑
        readonly TimeLimitedActionHandler tlah = new TimeLimitedActionHandler(50);

        public void Update()
        {
            if (Target == null) return;

            if (SharedCom.Building) return;

            Target.OnNeedUpdate();
        }

        readonly CostCounter2 cc = new CostCounter2(4);



        void IEventHandler<GetResDataRes>.Handle(GetResDataRes e)
        {
            if (Slot != 1) return;

            if (e.mode == 0)
            {
                DataContext = null;
                DataContext = new ResVM(e);

                EditorShared.EventBus.Publish(new ShowInspectorEvent { slot = 1 });
            }
        }

        void IEventHandler<GetNodeRes>.Handle(GetNodeRes e)
        {
            if (Slot != 0) return;

            if (e.success)
            {
                DataContext = null;
                DataContext = new NNodeVM(e);

                EditorShared.EventBus.Publish(new ShowInspectorEvent { slot = 0 });
            }
            else
            {
                DataContext = null;
            }
        }

        void IEventHandler<TickEvent>.Handle(TickEvent e)
        {
            if (!tlah) return;

            if (IsVisible == false)
                return;

            Update();
        }


        struct RecoverInfo
        {
            public byte type;

            public LCID id;

            public LCID scene_id;
        }

        RecoverInfo recover;

        void IEventHandler<BeginALCUnloadEvent>.Handle(BeginALCUnloadEvent e)
        {
            if (DataContext is NNodeVM n)
            {
                recover.type = 0;
                recover.id = n.NodeID;
                recover.scene_id = n.SceneID;
            }
            else if (DataContext is ResVM r)
            {
                recover.type = 1;
                recover.id = r.rid;
            }
            else
            {
                recover = new();
            }

            DataContext = null;
        }

        void IEventHandler<AfterALCReloadEvent>.Handle(AfterALCReloadEvent e)
        {
            if (recover.id.IsValid)
            {
                if (recover.type == 0)
                {
                    // Socket.Send(new GetNodeReq { scene_id = recover.scene_id, node_id = recover.id });
                    EditorShared.EventBus.Publish(new NodeSelectedEvent { scene_id = recover.scene_id, node_id = recover.id });
                }
                else if (recover.type == 1)
                {
                    Socket.Send(new GetResDataReq { mode = 0, rid = recover.id, slot = Slot });
                }
            }

            recover = new();
        }

        private void Root_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.V && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (DataContext is NNodeVM vm)
                {
                    if (EditorShared.CopySource?.Length > 0)
                        foreach (var c in EditorShared.CopySource)
                        {
                            if (c is CopyComInfo sor)
                            {
                                Socket.Send(new CopyComponentReq
                                {
                                    node_id = vm.NodeID,
                                    scene_id = vm.SceneID,
                                    copy_source = sor
                                });

                                e.Handled = true;
                            }
                        }
                }
            }
        }

        void IEventHandler<GetComponentDataRes>.Handle(GetComponentDataRes e)
        {
            if (!e.success)
            {
                if (DataContext is NNodeVM nvm && nvm.NodeID == e.node_id)
                {
                    DataContext = null;
                }
            }
        }

        void IEventHandler<NodeSelectedEvent>.Handle(NodeSelectedEvent e)
        {
            if (Slot == 0)
            {
                if (e.node_id.IsValid)
                    Socket.Send(new GetNodeReq { scene_id = e.scene_id, node_id = e.node_id });
                else
                    DataContext = null;
            }
        }

    }
}
