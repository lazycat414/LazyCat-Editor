using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using LazyCat.Core.Graphic.Shader.RSS;
using LazyCat.Core.SceneSystems;
using LazyCat.Core.UI;
using LazyCat.Graphic;
using System.Numerics;

namespace LazyCat.EditorImplement
{
    [ManagedSystem(work = RunningMode.DevPlay | RunningMode.Editor, work_on_prefab = true)]
    internal class EditorControlSystem : SceneSystemBase
        , IEventHandler<EditorSelectNodeEvent>
        , IEventHandler<EditorDataEvent>
    {
        protected override bool Disable => false;

        public LCID SelectedNode;       // 3D 选中节点
        public LCID SelectedUINode;     // UI 选中节点
        public readonly HashSet<LCID> SelectedNodes=[];

        private readonly EditorGizmo3D gizmo3D = new();
        private readonly EditorGizmo2D gizmo2D = new();

        private static Material MAT;
        private bool ini;

        public EditorControlSystem(SceneBase scene) : base(scene) { }

        class Context
        {
            public Camera editor_camera;
            public Node selected_node;
            public UIElement selected_uie;

            public void Clear()
            {
                editor_camera = null;
                selected_node = null;
                selected_uie = null;
            }
        }

        readonly Context context = new();


        public override void Update()
        {
            if (Disable) return;

            if (EngineShared.editor_state.Zoom <= 0.001f)
            {
                EngineShared.editor_state.Zoom = 1.0f;
            }

            EngineShared.editor_state.left_btn.UpdateKeyState();
            EngineShared.editor_state.shift_key.UpdateKeyState();
            EngineShared.editor_state.alt_key.UpdateKeyState();
            EngineShared.editor_state.ctrl_key.UpdateKeyState();
            EngineShared.editor_state.active_scene_id = SceneManager.Instance.ActiveScene?.SceneID ?? LCID.Zero;
            EngineShared.editor_state.selected_node_id = SelectedNode;
            EngineShared.editor_state.selected_node_ids ??= [];
            EngineShared.editor_state.selected_node_ids.Clear();
            EngineShared.editor_state.selected_node_ids.AddRange(SelectedNodes);


            // 1. 计算 UI 鼠标画布坐标与拾取
            Vector2 viewportSize = CEM.GetWindowsSize();
            Vector2 screenPos = viewportSize * EngineShared.editor_state.mouse_screen_uv;
            float zoom = MathF.Max(EngineShared.editor_state.Zoom, EditorState.MinZoom);
            Vector2 uiCanvasPos = (screenPos - EngineShared.editor_state.Pan) / zoom;

            var uisid = Scene.Context.UISystem.Query(uiCanvasPos, ray_target_only: false, render_only: true, ignore_layer: NodeLayers.DISABLE_PICK);
            var hoveredUIE = Scene.Context.UISystem.GetUIElement(uisid);

            //ILogger.GlobalLogger.Info($"screenPos:{screenPos}");

            if (screenPos.X >= 0 && hoveredUIE != null && !hoveredUIE.is_uiroot && hoveredUIE.node.Active)
            {
                EngineShared.editor_state.mouse_ui_node_id = hoveredUIE.node.redirect_node_id.IsValid ? hoveredUIE.node.redirect_node_id : hoveredUIE.node.ObjectID;
            }
            else
            {
                EngineShared.editor_state.mouse_ui_node_id = LCID.Zero;
            }

            Init(Scene);

            context.editor_camera = Scene.Nodes.FirstOrDefault(t => t.IsEditorOnly && t.Name == "EditorCamera")?.GetComponent<Camera>();
            context.selected_node = Scene.GetNode(SelectedNode);
            context.selected_uie = Scene.GetNode(SelectedUINode)?.uie;

            //// 2. 检查是否在 Pivot 范围内按下
            //bool hitPivot = gizmo2D.IsInPivot(uiCanvasPos, context.selected_uie);

            //// 点击 UI 切换选中：如果鼠标在 Pivot 上，绝不覆盖当前选中，保证正常进入拖拽
            //if (EngineShared.editor_state.left_btn.keydown && !hitPivot && !gizmo2D.IsDragging)
            //{
            //    if (EngineShared.editor_state.mouse_ui_node_id > 0)
            //    {
            //        SelectedUINode = EngineShared.editor_state.mouse_ui_node_id;
            //    }
            //}

            //context.selected_uie = Scene.GetNode(SelectedUINode)?.uie;

            // 3. 调度 2D / 3D Gizmo
            bool isEditingUI = hoveredUIE != null || context.selected_uie != null;

            if (isEditingUI)
            {
                gizmo3D.SetActive(false);

                // 输入拖拽与位置更新
                gizmo2D.HandleInput(context.selected_uie, uiCanvasPos, EngineShared.editor_state.left_btn);
                gizmo2D.UpdateGizmo(context.selected_uie);
            }
            else
            {
                gizmo2D.SetActive(false);

                gizmo3D.UpdateGizmo(context.editor_camera, context.selected_node);
                On3DInput();
            }

            CmdCenter.Instance.Add(new EditorCameraNote { scene_id = Scene.SceneID, data = cameraData });

            if (context.editor_camera != null)
            {
                EngineShared.editor_state.camear_pos = context.editor_camera.Node.Position;
                EngineShared.editor_state.cam_v = context.editor_camera.V;
                EngineShared.editor_state.cam_p = context.editor_camera.P;
                EngineShared.editor_state.mouse_ray = new Ray { Origin = context.editor_camera.Node.Position, Direction = Vector3.Normalize(EngineShared.editor_state.mouse_pos - context.editor_camera.Node.Position) };
            }

            context.Clear();
        }

        private void On3DInput()
        {
            if (context.editor_camera == null) return;

            context.editor_camera.Node.LocalEuler = cameraData.LocalEuler;
            context.editor_camera.Node.LocalPosition = cameraData.LocalPosition;

            gizmo3D.HandleInput(context.editor_camera, context.selected_node);
        }

        private void Init(SceneBase scene)
        {
            if (ini) return;

            MAT ??= new Material
            {
                Shader = ResourceManager.Instance.LoadShader<RSS_BlendTran>(),
                DepthTest = DepthTest.Always,
                Cull = CullMode.Off,
                RenderingMode = RenderingMode.Transparent
            };

            gizmo3D.Init(scene, MAT);
            gizmo2D.Init(scene);

            ini = true;
        }

        public override void Dispose()
        {
            gizmo3D.Dispose();
            gizmo2D.Dispose();
            base.Dispose();
        }

        void IEventHandler<EditorSelectNodeEvent>.Handle(EditorSelectNodeEvent e)
        {
            if (e.scene_id != Scene.SceneID)
            {
                SelectedNode = LCID.Zero;
                SelectedUINode = LCID.Zero;
                SelectedNodes.Clear();
                return;
            }

            var node = Scene.Context.NodeSystem.GetNode(e.node_id);

            if (node == null || node.IsEditorOnly || !node.Active)
            {
                SelectedNode = LCID.Zero;
                SelectedUINode = LCID.Zero;
            }
            else if (node.IsUINode)
            {
                SelectedNode = LCID.Zero;
                SelectedUINode = node.ObjectID;
            }
            else
            {
                SelectedNode = node.ObjectID;
                SelectedUINode = LCID.Zero;
            }

            SelectedNodes.Clear();

            if(node!=null)
            {
                SelectedNodes.Add(node.ObjectID);
            }

            if (e.nodes != null)
                foreach (var n in e.nodes)
                {
                    SelectedNodes.Add(n);
                }
        }

        EditorCameraData cameraData;

        private static Vector2 ClampPan(Vector2 pan, float zoom, Vector2 viewportSize)
        {
            if (zoom <= 1.0001f) return Vector2.Zero;

            float minX = viewportSize.X * (1.0f - zoom);
            float minY = viewportSize.Y * (1.0f - zoom);

            return new Vector2(Math.Clamp(pan.X, minX, 0f), Math.Clamp(pan.Y, minY, 0f));
        }

        private void FocusUI(Vector3 targetPos)
        {
            ref var state = ref EngineShared.editor_state;
            Vector2 viewportSize = CEM.GetWindowsSize();
            if (viewportSize.X <= 1f || viewportSize.Y <= 1f) return;

            var targetNode = Scene.Context.NodeSystem.GetNode(SelectedUINode);
            var uie = targetNode?.uie;

            Vector2 size = uie != null ? uie.ActualSize * targetNode.Scale.XY() : Vector2.Zero;
            Vector2 pos = targetNode != null ? targetNode.Position.XY() : targetPos.XY();

            // 如果目标有实际尺寸，自适应缩放（让元素占据视口约 60%）
            if (size.X > 1f && size.Y > 1f)
            {
                float zoomX = (viewportSize.X * 0.6f) / size.X;
                float zoomY = (viewportSize.Y * 0.6f) / size.Y;
                state.Zoom = Math.Clamp(MathF.Min(zoomX, zoomY), EditorState.MinZoom, EditorState.MaxZoom);
            }
            else
            {
                state.Zoom = 1.0f;
            }

            // 把目标中心对齐到当前视口中心
            Vector2 center = pos + size * 0.5f;
            Vector2 viewCenter = viewportSize * 0.5f;
            Vector2 targetPan = viewCenter - center * state.Zoom;

            // 应用系统自带的边界限制
            state.Pan = ClampPan(targetPan, state.Zoom, viewportSize);
        }

        void IEventHandler<EditorDataEvent>.Handle(EditorDataEvent e)
        {
            if (e.scene_id != Scene.SceneID) return;

            // 拖动 Pivot 时拦截视口平移
            if (gizmo2D.IsDragging) return;

            bool isEditingUI = SelectedUINode.IsValid || EngineShared.editor_state.mouse_ui_node_id.IsValid;

            if (isEditingUI)
            {
                ref var state = ref EngineShared.editor_state;
                Vector2 viewportSize = CEM.GetWindowsSize();

                // 相对滚轮缩放
                float scrollDelta = e.move_data.delta.Z;
                if (MathF.Abs(scrollDelta) > 0.001f)
                {
                    float oldZoom = state.Zoom;
                    float factor = scrollDelta > 0 ? 1.15f : (1.0f / 1.15f);
                    float newZoom = Math.Clamp(oldZoom * factor, EditorState.MinZoom, EditorState.MaxZoom);

                    if (MathF.Abs(newZoom - oldZoom) > 1e-4f)
                    {
                        Vector2 viewCenter = viewportSize * 0.5f;
                        Vector2 newPan = viewCenter - (viewCenter - state.Pan) * (newZoom / oldZoom);
                        state.Zoom = newZoom;
                        state.Pan = ClampPan(newPan, newZoom, viewportSize);
                    }
                }

                if (e.move_data.mode == 0)
                {
                    // 鼠标相对平移
                    Vector2 newPan = state.Pan + new Vector2(e.move_data.delta.X, e.move_data.delta.Y);
                    state.Pan = ClampPan(newPan, state.Zoom, viewportSize);
                }
                else if (e.move_data.mode == 1)
                {
                    // 收到 mode = 1 时，控制系统内部自适应拉视野过去
                    FocusUI(e.move_data.move);
                }

                return;
            }

            // 3D 相机处理保持不变
            if (e.move_data.mode == 0)
            {
                cameraData.LocalEuler += e.move_data.roat;
                if (e.move_data.modifier.HasFlag(LModifierKeys.Control))
                {
                    cameraData.LocalPosition += e.move_data.move;
                }
            }
            else if (e.move_data.mode == 1)
            {
                cameraData.LocalPosition = e.move_data.move;
                cameraData.LocalEuler = e.move_data.roat;
            }
        }
    }
}