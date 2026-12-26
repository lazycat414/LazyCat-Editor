using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace LazyCat.Services
{
    /// <summary>
    /// 编辑器视口相机与空间几何交互服务
    /// 统一管理相机聚焦定位（LookAt / Focus）、视口包围盒估算与相机重定向
    /// </summary>
    internal static class EditorViewportService
    {
        #region 1. 视口相机聚焦 (Focus / LookAt)

        /// <summary>
        /// 将编辑器主相机对准指定 3D 节点，并根据其包围盒大小自适应调整观察视距
        /// </summary>
        /// <param name="sceneId">目标场景 ID</param>
        /// <param name="nodeId">目标节点 ID（优先）</param>
        /// <param name="nodePath">目标节点路径（回退）</param>
        /// <param name="dis">观察距离</param>
        /// <param name="view">观察视角  0 front 1 left 2 right 3 back 4 top 5 bottom</param>
        /// <returns>计算出的相机目标世界坐标</returns>
        public static Vector3 FocusOnNode(LCID sceneId, LCID? nodeId = null, string nodePath = null, float? dis = null, byte? view = null)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);

            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found: {sceneId}");
            }

            var node = NodeService.FindNode(scene, nodeId, nodePath, required: true);

            // ==========================================
            // UI 节点分支：仅选中并请求拉视角
            // ==========================================
            if (node.IsUINode)
            {
                // 1. 选中该 UI 节点
                EngineShared.EventBus.Publish(new EditorSelectNodeEvent
                {
                    scene_id = scene.SceneID,
                    node_id = node.ObjectID
                });

                // 2. 派发 mode = 1 (abs)，带上位置，让控制系统自己拉视角
                EngineShared.EventBus.Publish(new EditorDataEvent
                {
                    move_data = new EditorMoveData
                    {
                        move = node.Position,
                        mode = 1 // 1: 绝对模式，通知系统拉视野过去
                    },
                    scene_id = scene.SceneID
                });

                return node.Position;
            }

            // ==========================================
            // 3D 节点分支
            // ==========================================
            float focusDistance = dis ?? CEM.CalculateOptimalFocusDistance(node);

            var editorCamera = CEM.GetEditorCamera(scene);
            if (editorCamera == null)
            {
                throw new InvalidOperationException($"EditorCamera not found in scene {scene.SceneID}.");
            }

            // 如果指定了视角，则使用对应视角的欧拉角；否则保持当前相机旋转
            Vector3 targetEuler = editorCamera.Node.LocalEuler;

            if (view.HasValue)
            {
                switch (view.Value)
                {
                    case 0: // front
                        targetEuler = Vector3.Zero;
                        break;
                    case 1: // left
                        targetEuler = new Vector3(0, -90, 0);
                        break;
                    case 2: // right
                        targetEuler = new Vector3(0, 90, 0);
                        break;
                    case 3: // back
                        targetEuler = new Vector3(0, 180, 0);
                        break;
                    case 4: // top
                        targetEuler = new Vector3(-90, 0, 0);
                        break;
                    case 5: // bottom
                        targetEuler = new Vector3(90, 0, 0);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(view), view, "Invalid view value. Expected 0 (front) to 5 (bottom).");
                }
            }

            var targetCameraPos = CEM.CalculateCameraPosition(node.Position, targetEuler, focusDistance);

            EngineShared.EventBus.Publish(new EditorDataEvent
            {
                move_data = new EditorMoveData
                {
                    move = targetCameraPos,
                    roat = targetEuler,
                    mode = 1
                },
                scene_id = scene.SceneID
            });

            return targetCameraPos;
        }

        #endregion

        #region 2. 内部几何与视口计算

    

 

        #endregion


        // 在 EditorViewportService.cs 中追加以下代码：

        #region 3. 视口射线拾取 (Raycast & Pick)

        /// <summary>
        /// 在视口中根据归一化坐标 (UV [0..1]) 执行射线拾取
        /// 拾取策略：优先检测 UI 控件（过滤 UI 根节点），回退检测 3D 实体模型
        /// </summary>
        /// <param name="sceneId">场景 ID（0 自动回退为当前激活场景）</param>
        /// <param name="uv">视口归一化坐标，左上角 (0,0) ~ 右下角 (1,1)</param>
        /// <returns>命中的节点 ID 列表（无命中则返回空数组）</returns>
        public static LCID[] Raycast(LCID sceneId, Vector2 uv)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found: {sceneId}");
            }

            Vector2 viewportSize = CEM.GetWindowsSize();
            Vector2 screenPos = viewportSize * EngineShared.editor_state.mouse_screen_uv;
            float zoom = MathF.Max(EngineShared.editor_state.Zoom, EditorState.MinZoom);
            Vector2 uiCanvasPos = (screenPos - EngineShared.editor_state.Pan) / zoom;

            // 2. 第一优先级：UI 系统拾取
            if (scene.Context?.UISystem != null)
            {
                var sid = scene.Context.UISystem.Query(uiCanvasPos, false, true, NodeLayers.DISABLE_PICK);
                var uie = scene.Context.UISystem.GetUIElement(sid);

                // 命中了有效 UI 元素且不是 UI Root
                if (uie != null && uie.node != null)
                {
                    return [uie.node.ObjectID];
                }
            }

            // 3. 第二优先级：3D 场景物体拾取（仅在激活场景且有有效悬停节点时有效）
            var activeScene = SceneService.GetActiveScene();
            if (activeScene != null && scene.SceneID == activeScene.SceneID)
            {
                var mouseNodeId = EngineShared.editor_state.mouse_node_id;
                if (mouseNodeId.IsValid)
                {
                    return [mouseNodeId];
                }
            }

            // 未拾取到任何有效目标
            return [];
        }

        #endregion

        #region 4. 节点选中与 UI 焦点同步 (Select & Focus)

        /// <summary>
        /// 选中指定节点（自动同步 UI 焦点状态并广播 EditorSelectNodeEvent）
        /// </summary>
        /// <param name="sceneId">场景 ID（0 自动回退为当前激活场景）</param>
        /// <param name="nodeId">节点 ID（传 0 表示清空选中）</param>
        /// <param name="nodePath">节点路径（可选，当 nodeId 为 0 时支持按路径寻址）</param>
        /// <returns>当前实际选中的节点对象（清空选中或未找到时返回 null）</returns>
        public static Node SelectNodeAtSUV(LCID sceneId, Vector2 screen_uv)
        {
            var hitNodes = EditorViewportService.Raycast(sceneId, screen_uv);

            if (hitNodes == null || hitNodes.Length == 0)
            {
                return null;
            }

            return SelectNode(sceneId, hitNodes[0]);
        }

        /// <summary>
        /// 选中指定节点（自动同步 UI 焦点状态并广播 EditorSelectNodeEvent）
        /// </summary>
        /// <param name="sceneId">场景 ID（0 自动回退为当前激活场景）</param>
        /// <param name="nodeId">节点 ID（传 0 表示清空选中）</param>
        /// <param name="nodePath">节点路径（可选，当 nodeId 为 0 时支持按路径寻址）</param>
        /// <returns>当前实际选中的节点对象（清空选中或未找到时返回 null）</returns>
        public static Node SelectNode(LCID sceneId, LCID? nodeId = null, string nodePath = null, LCID[] nodes=null)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found: {sceneId}");
            }

            Node node = null;
            if (nodeId.IsValid() || !string.IsNullOrEmpty(nodePath))
            {
                node = NodeService.FindNode(scene, nodeId, nodePath, required: false);
            }

            // 1. 同步 UI 系统编辑焦点
            if (scene.Context?.UISystem != null)
            {
                if (node != null && node.IsUINode && node.UIElement != null)
                {
                    scene.Context.UISystem.editor_focus = node.UIElement.usid;
                }
                else
                {
                    scene.Context.UISystem.editor_focus = Core.UI.UISysID.Null;
                }
            }

            var actualNodeId = node?.ObjectID ?? LCID.Zero;

            // 2. 发布全局选中广播通知
            EngineShared.EventBus.Publish(new EditorSelectNodeEvent
            {
                scene_id = scene.SceneID,
                node_id = actualNodeId,
                nodes= nodes
            });

            return node;
        }


        #endregion

        #region 5. 视口输入状态同步 (Input State Sync)

        /// <summary>
        /// 同步视口鼠标位置、按键状态及修饰键（Shift/Alt/Ctrl），并向引擎广播 EditorDataEvent
        /// </summary>
        /// <param name="sceneId">场景 ID（0 自动回退为激活场景）</param>
        /// <param name="mouseData">当前帧视口鼠标与按键快照</param>
        public static void UpdateInputState(LCID sceneId, EditorMoveData mouseData)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null) return;
     
            // 1. 同步底层引擎全局输入状态机
            EngineShared.editor_state.left_btn.pressed = mouseData.leftbtn_pressed;
            EngineShared.editor_state.mouse_screen_uv = mouseData.screen_uv;

            EngineShared.editor_state.shift_key.pressed = mouseData.modifier.HasFlag(LModifierKeys.Shift);
            EngineShared.editor_state.alt_key.pressed = mouseData.modifier.HasFlag(LModifierKeys.Alt);
            EngineShared.editor_state.ctrl_key.pressed = mouseData.modifier.HasFlag(LModifierKeys.Control);

            EngineShared.editor_state.data_time = Time.TickBegin;

            // 2. 广播视口数据事件（供 Gizmo 变换手柄、视口漫游相机等系统消费）
            EngineShared.EventBus.Publish(new EditorDataEvent
            {
                scene_id = scene.SceneID,
                move_data = mouseData
            });
        }

        #endregion
    }
}
