using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using LazyCat.Editor.ViewModel;
using LazyCat.Services.Reqs;
using System.Collections.ObjectModel;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Point = System.Windows.Point;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// SceneEditorControl.xaml 的交互逻辑
    /// </summary>
    public partial class SceneEditorControl : UserControl
        , IEventHandler<SceneActivedNote>
        , IEventHandler<GetOpenedSceneRes>
        , IEventHandler<RaycastRes>
        , IEventHandler<LookAtReq>
        , IEventHandler<EditorCameraViewEvent>
        , IEventHandler<EditorCameraNote>
        , IEventHandler<NodeSelectedEvent>
        , IEventHandler<TickEvent>
        , IEventHandler<RemoteDisconnected>
    {
        public SceneEditorControl()
        {
            InitializeComponent();

            ViewportTabs.ItemsSource = ViewportList;
            ViewportTabs.SelectionChanged += ViewportTabs_SelectionChanged;

            EditorShared.EventBus.Reg(this);
        }

        private Point _lastMousePosition; // 上一次鼠标的位置
        private bool _isLeftDragging = false;
        private bool _isRightDragging = false;

        readonly TimeLimitedActionHandler tlah = new TimeLimitedActionHandler(16);


        private void D3DRenderTarget_MouseLeave(object sender, MouseEventArgs e)
        {
            SceneViewModel.mouse_data.screen_uv = new Vector2(-1, -1);
            SelectedViewport?.UVChanged();
        }

        private void D3DRenderTarget_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!tlah) return;

            if (sender is Image img)
            {
                SceneViewModel.mouse_data.screen_uv = EEM.GetUV(img, e);
                SelectedViewport?.UVChanged();
            }

            if (!_isLeftDragging && !_isRightDragging) return;

            Point currentPosition = e.GetPosition(D3DRenderTarget);

            // 计算当前帧与上一帧的像素偏移
            double deltaX = currentPosition.X - _lastMousePosition.X;
            double deltaY = currentPosition.Y - _lastMousePosition.Y;

            // 将偏移量转为 Vector3 (这里 Z 通常传 0，或者根据需要映射)
            Vector3 offset = new Vector3((float)deltaX, (float)deltaY, 0);

            if (_isLeftDragging)
            {
                // 左键移动 (这里的 offset 可以乘以一个灵敏度系数)
                SelectedViewport?.Move(offset * 0.1f, offset);
            }
            else if (_isRightDragging)
            {
                // 右键旋转 (X 偏移通常对应偏航角 Yaw，Y 对应俯仰角 Pitch)
                SelectedViewport?.Rotate(offset * 0.5f);
            }

            //Debug.WriteLine(offset);

            // 重要：更新位置，以便下一帧计算增量
            _lastMousePosition = currentPosition;

        }

        readonly ClickDeterminer determiner = new();
        private void D3DRenderTarget_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SceneViewModel.mouse_data.leftbtn_pressed = true;

            // 获取点击位置（相对于 Image 控件）
            _lastMousePosition = e.GetPosition(D3DRenderTarget);

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                _isLeftDragging = true;
                // 捕获鼠标，确保鼠标移出控件范围后依然能收到事件
                D3DRenderTarget.CaptureMouse();
            }
            else if (e.RightButton == MouseButtonState.Pressed)
            {
                _isRightDragging = true;
                D3DRenderTarget.CaptureMouse();
            }

            determiner.OnMouseDown(e.GetPosition(D3DRenderTarget).ToVector2());

            SelectedViewport?.UpdateRemote();

            e.Handled = true;
        }

        private void D3DRenderTarget_MouseUp(object sender, MouseButtonEventArgs e)
        {
            SceneViewModel.mouse_data.leftbtn_pressed = false;

            _isLeftDragging = false;
            _isRightDragging = false;

            // 释放鼠标捕获
            D3DRenderTarget.ReleaseMouseCapture();

            if (determiner.OnMouseUp(e.GetPosition(D3DRenderTarget).ToVector2()) == 0)
            {
                //逻辑碎片 , 不应该在这里硬编码的 
                //if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                {
                    if (sender is Image img && SelectedViewport != null)
                    {
                        var uv = EEM.GetUV(img, e);

                        Socket.Send(new RaycastReq { scene_id = SelectedViewport.SceneID, uv = uv });
                    }
                }
            }


            SelectedViewport?.UpdateRemote();

            e.Handled = true;
        }

        private void ViewportTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_from_remote_note)
            {
                if (e.RemovedItems.Count > 0 && e.RemovedItems[0] is SceneViewModel old)
                {
                    EditorStateHandler.Instance.UpdateLocalState(old.SceneID, old.local_state);
                }

                if (ViewportTabs.SelectedValue is SceneViewModel selectedVM)
                {
                    if (EditorShared.Mode == 0)
                    {
                        // SharedCom.CMD(new SceneCMD { mode = 3, scene_id = selectedVM.SceneID });
                        EEM.LocalRPC(new SceneReq { mode = 3, scene_id = selectedVM.SceneID });
                    }

                }
            }
        }

        bool _from_remote_note;

        ObservableCollection<SceneViewModel> ViewportList { get; set; } = [];

        public SceneViewModel SelectedViewport => ViewportTabs.SelectedValue as SceneViewModel;

        private void D3DRenderTarget_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (SelectedViewport == null) return;

            float delta = e.Delta;

            float zoomSpeed = 0.01f;

            Vector3 moveStep = new Vector3(0, 0, delta * zoomSpeed);

            SelectedViewport.Move(moveStep, moveStep);
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(RResource)))
            {
                if (e.Data.TryGetData<RResource>(out var r))
                {
                    if (SelectedViewport != null)
                    {
                        SceneViewModel.mouse_data.screen_uv = EEM.GetUV(D3DRenderTarget, e.GetPosition(D3DRenderTarget));
                        SelectedViewport?.UVChanged();

                        EEM.HandleResDrop([r], SelectedViewport.SceneID, LCID.Zero, true, LCID.Zero, 0);

                        e.Handled = true;

                        return;
                    }
                }
            }
        }

        void IEventHandler<GetOpenedSceneRes>.Handle(GetOpenedSceneRes e)
        {
            if (e.scenes == null)
            {
                return;
            }

            var old_count = ViewportList.Count;

            // 1. 收集响应中的所有 scene_id
            var incomingIds = new HashSet<LCID>(e.scenes.Select(s => s.scene_id));

            // 2. 清理：本地有、但响应列表里已经不存在的场景（倒序遍历避免边删边遍历越界）
            for (int i = ViewportList.Count - 1; i >= 0; i--)
            {
                var vm = ViewportList[i];
                if (!incomingIds.Contains(vm.SceneID))
                {
                    EditorStateHandler.Instance.OnSceneClosed(vm.SceneID, vm.local_state);
                    ViewportList.RemoveAt(i);
                }
            }

            // 3. 同步：在响应列表里的场景，不存在则新增，存在则更新
            foreach (var sceneInfo in e.scenes)
            {
                var vm = ViewportList.FirstOrDefault(t => t.SceneID == sceneInfo.scene_id);

                if (vm == null)
                {
                    vm = new SceneViewModel
                    {
                        SceneID = sceneInfo.scene_id,
                        Name = $"{sceneInfo.name}({sceneInfo.scene_id.ShortName})",
                        AnyChanged = sceneInfo.AnyChanged
                    };

                    ViewportList.Add(vm);
                }
                else
                {
                    // 已存在则同步状态与名称
                    vm.Name = $"{sceneInfo.name}({sceneInfo.scene_id.ShortName})";
                    vm.AnyChanged = sceneInfo.AnyChanged;
                }

                // 同步当前选中项的状态
                if (SelectedViewport?.SceneID == sceneInfo.scene_id)
                {
                    SelectedViewport.AnyChanged = sceneInfo.AnyChanged;
                }
            }

            _from_remote_note = true;

            if (e.active_scene_id.IsValid)
            {
                var vm = ViewportList.FirstOrDefault(t => t.SceneID == e.active_scene_id);

                if (vm != null)
                    ViewportTabs.SelectedValue = vm;
            }

            _from_remote_note = false;

            if (old_count > 0 && ViewportList.Count == 0)
            {
                EditorShared.EventBus.Publish(new AllSceneClosed());
            }
        }

        void IEventHandler<RaycastRes>.Handle(RaycastRes e)
        {
            if (SelectedViewport == null) return;

            if (e.node_ids?.Length > 0)
            {
                EditorShared.EventBus.Publish(new SelectNodeEvent { node_id = e.node_ids[0], scene_id = SelectedViewport.SceneID });
            }
            else
            {
                EditorShared.EventBus.Publish(new SelectNodeEvent { node_id = LCID.Zero, scene_id = SelectedViewport.SceneID });
            }
        }

        void IEventHandler<LookAtReq>.Handle(LookAtReq e)
        {
            Socket.Send(e);
        }

        void IEventHandler<EditorCameraViewEvent>.Handle(EditorCameraViewEvent e)
        {
            if (this.IsMouseOver == false) return;

            if (SelectedViewport == null) return;

            if (e.view == 1)
            {
                SelectedViewport.RotateTo(Vector3.Zero);
            }
            else if (e.view == 2)
            {
                SelectedViewport.RotateTo(new Vector3(0, -90, 0));
            }
            else if (e.view == 3)
            {
                SelectedViewport.RotateTo(new Vector3(0, 90, 0));
            }
            else if (e.view == 4)
            {
                SelectedViewport.RotateTo(new Vector3(0, 180, 0));
            }
            else if (e.view == 5)
            {
                SelectedViewport.RotateTo(new Vector3(-90, 0, 0));
            }
            else if (e.view == 6)
            {
                SelectedViewport.RotateTo(new Vector3(90, 0, 0));
            }
        }

        public void OnClose()
        {
            foreach (var v in ViewportList)
            {
                EditorStateHandler.Instance.UpdateLocalState(v.SceneID, v.local_state);
            }

            if (SelectedViewport != null)
            {
                EditorStateHandler.Instance.ActiveScene = SelectedViewport.SceneID;
            }

            EditorStateHandler.Instance.Save();
        }

        private void CloseTabButton_Click(object sender, RoutedEventArgs e)
        {
            if (e.Source is FrameworkElement fe)
            {
                if (fe.Tag is SceneViewModel v)
                {
                    if (EditorShared.Mode == 0)
                    {
                        // SharedCom.CMD(new SceneCMD { mode = 2, scene_id = v.SceneID });
                        EEM.LocalRPC(new SceneReq { mode = 2, scene_id = v.SceneID });
                    }

                }
            }
        }

        void IEventHandler<EditorCameraNote>.Handle(EditorCameraNote e)
        {
            if (SelectedViewport?.SceneID == e.scene_id)
            {
                SelectedViewport.local_state.camera = e.data;
            }
        }

        void IEventHandler<NodeSelectedEvent>.Handle(NodeSelectedEvent e)
        {
            if (!(SelectedViewport?.SceneID == e.scene_id)) return;

            SelectedViewport.local_state.selected_node = e.node_id;
        }

        TimeLimitedActionHandler tlah_tick = new(500);

        void IEventHandler<TickEvent>.Handle(TickEvent e)
        {
            if (!tlah_tick) return;

            Socket.Send(new GetOpenedSceneReq { });
        }

        void IEventHandler<RemoteDisconnected>.Handle(RemoteDisconnected e)
        {
            ViewportList.Clear();

            EditorStateHandler.Instance.Load();

            EEM.LoadEditorState();

            if (EditorStateHandler.Instance.ActiveScene.IsValid)
            {
                Socket.Send(new GetHierarchyTreeFlatReq { scene_id = EditorStateHandler.Instance.ActiveScene });
            }

        }

        void IEventHandler<SceneActivedNote>.Handle(SceneActivedNote e)
        {
            var vm = ViewportList.FirstOrDefault(t => t.SceneID == e.scene_id);

            if (vm == null)
            {
                vm = new SceneViewModel { SceneID = e.scene_id, Name = $"{e.name}({e.scene_id.ShortName})" };

                ViewportList.Add(vm);
            }

            _from_remote_note = true;

            ViewportTabs.SelectedValue = vm;

            _from_remote_note = false;

            if (EditorStateHandler.Instance.OnSceneOpened(vm.SceneID, out var cameraData))
            {
                vm.Init(cameraData);
            }
        }


        //void IEventHandler<LoadSceneRes>.Handle(LoadSceneRes e)
        //{
        //    if (e.success == false || e.scene_id == 0) return;

        //    var vm = ViewportList.FirstOrDefault(t => t.SceneID == e.scene_id);

        //    if (vm == null)
        //    {
        //        vm = new SceneViewModel { SceneID = e.scene_id, Name = $"{e.name}({e.scene_id})" };

        //        ViewportList.Add(vm);
        //    }
        //}
    }
}
