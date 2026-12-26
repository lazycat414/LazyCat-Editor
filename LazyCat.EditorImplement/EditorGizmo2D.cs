using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Dto;
using LazyCat.Core.Graphic.Shader.UISS;
using LazyCat.Core.Settings;
using LazyCat.Core.UI;
using LazyCat.Core.UI.Yoga;
using System.Numerics;

namespace LazyCat.EditorImplement
{
    internal class EditorGizmo2D : IDisposable
    {
        private const float PIVOT_SIZE = 20f; // Pivot 屏幕显示像素大小

        private Node UIControlRoot;
        private Node UIBoundRect;
        private Node Pivot;

        private Node UIEditorRoot;
         

        // 拖拽状态
        private bool isDragging;
        private Vector2 dragStartMouseCanvas;
        private Vector2 dragStartTargetPos;

        public bool IsDragging => isDragging;

        private Material mat_pivot;

        public void Init(SceneBase scene)
        {
            UIControlRoot = scene.NewEditorOnlyNode(ui: true);
            UIControlRoot.Name = "UIControlRoot";
            UIControlRoot.SetLayersNoLimit(UIControlRoot.Layer | NodeLayers.DISABLE_PICK);
           // UIControlRoot.uie.Top = 200;

            // 1. 包围盒
            UIBoundRect = UIControlRoot.NewChildNode();
            UIBoundRect.SetLayersNoLimit(UIBoundRect.Layer | NodeLayers.DISABLE_PICK);
            UIBoundRect.uie.PositionType = YGPositionType.Absolute;
            UIBoundRect.ActiveSelf = true;


            var rectImg = UIBoundRect.AddComponent<UIImage>();
            rectImg.Color = Vector4.Zero;
            rectImg.OutlineColor = new Vector4(1f, 0f, 0f, 0.8f);
            rectImg.OutlineWidth = 2;
            

            mat_pivot = new Material
            {
                Shader = ResourceManager.Instance.LoadShader<UISS_Pivot>(),
                RenderingMode = Graphic.RenderingMode.Transparent,
                Cull = Graphic.CullMode.Off,
            };

            // 2. Pivot (黄色准星)
            Pivot = UIControlRoot.NewChildNode();
            Pivot.SetLayersNoLimit(Pivot.Layer | NodeLayers.DISABLE_PICK);
            Pivot.uie.Size = new LVector2(LValue.Point(PIVOT_SIZE), LValue.Point(PIVOT_SIZE));
            Pivot.uie.PositionType = YGPositionType.Absolute;

            var pivotImg = Pivot.AddComponent<UIImage>();
            pivotImg.Color = Colors.Yellow;
            pivotImg.OutlineColor = new Vector4(0, 0, 0, 0.85f); // 对比黑边
            pivotImg.OutlineWidth = 1.3f;
            pivotImg.Material = mat_pivot;

            UIControlRoot.ActiveSelf = false;

            UIEditorRoot = scene.GetNode("UIEditorRoot");
        }

        public void SetActive(bool active)
        {
            if (UIControlRoot != null)
            {
                UIControlRoot.ActiveSelf = active;
                if (!active) isDragging = false;
            }
        }

        /// <summary>
        /// 依据 UpdateWorldMatrix 逻辑，计算 Pivot 在世界空间中的真实坐标
        /// </summary>
        public static Vector2 GetPivotWorldPos(UIElement target)
        {
            float w = target.ActualSize.X;
            float h = target.ActualSize.Y;
            Vector2 pivot = target.Pivot;
            float pX = w * pivot.X;
            float pY = h * pivot.Y;

            // 控件自身世界缩放与旋转
            Vector3 scale = target.node.Scale;
            Quaternion rot = target.node.Rotation;

            // Pivot 相对左上角的实际几何偏移量
            Vector3 offset = Vector3.Transform(new Vector3(pX * scale.X, pY * scale.Y, 0), rot);

            return target.node.Position.XY() + offset.XY();
        }

        /// <summary>
        /// 判断鼠标是否在 Pivot 的有效点击范围内
        /// </summary>
        public bool IsInPivot(Vector2 uiCanvasPos, UIElement target)
        {
            if (target == null || target.node == null || !UIControlRoot.ActiveSelf) return false;

            // 取真实的 Pivot 世界中心
            Vector2 pivotWorld = GetPivotWorldPos(target);
            Vector2 pivotTopLeft = pivotWorld - new Vector2(PIVOT_SIZE * 0.5f);

            // 判定范围向外放宽 2px 便于点击
            return uiCanvasPos.X >= pivotTopLeft.X - 2f && uiCanvasPos.X <= pivotTopLeft.X + PIVOT_SIZE + 2f &&
                   uiCanvasPos.Y >= pivotTopLeft.Y - 2f && uiCanvasPos.Y <= pivotTopLeft.Y + PIVOT_SIZE + 2f;
        }

        public void HandleInput(UIElement target, Vector2 uiCanvasPos, KeyState leftBtn)
        {
            if (target == null || target.node == null) return;

            // 1. keydown: 在 pivot 范围内按下，进入拖拽模式
            if (leftBtn.keydown)
            {
                if (IsInPivot(uiCanvasPos, target))
                {
                    isDragging = true;
                    dragStartMouseCanvas = uiCanvasPos;
                    dragStartTargetPos = target.node.Position.XY();

                    EngineShared.EventBus.Publish(new SetUIPosEvent
                    {
                        scene_id = target.node.SceneID,
                        node_id = target.node.ObjectID,
                        snap = true,
                        pt = target.PositionType,
                        type = 0
                    });

                    EngineShared.EventBus.Publish(new SetUIPosEvent
                    {
                        scene_id = target.node.SceneID,
                        node_id = target.node.ObjectID,
                        snap = true,
                        p = target.Poistion,
                        type = 1
                    });
                }

            }
            // 2. keyup: 抬起结束拖拽
            else if (leftBtn.keyup)
            {
                isDragging = false;
            }

            // 3. pressed: 拖拽中，移动选中的 uie
            if (leftBtn.pressed && isDragging)
            {
                Vector2 delta = uiCanvasPos - dragStartMouseCanvas;
                Vector2 newWorldPos = dragStartTargetPos + delta;

                // 计算当前帧期望达到的 Parent 本地坐标 (即 UpdateWorldMatrix 最终计算出的 localPosition)
                Vector3 localPos = target.node.Parent != null
                    ? CEM.WorldPosToLocal(target.node.Parent, new Vector3(newWorldPos.X, newWorldPos.Y, target.node.Position.Z))
                    : new Vector3(newWorldPos.X, newWorldPos.Y, target.node.Position.Z);

                // =========================================================================
                // 核心：依据 UpdateWorldMatrix 逆推 Layout Position (x, y)
                //
                // 正向公式：
                // localPos = Transform((-pX * S.X, -pY * S.Y, 0), R) + (pX + x, pY + y, 0)
                //
                // 逆解 x, y：
                // r = Transform((-pX * S.X, -pY * S.Y, 0), R)
                // x = localPos.X - r.X - pX
                // y = localPos.Y - r.Y - pY
                // =========================================================================
                float w = target.ActualSize.X;
                float h = target.ActualSize.Y;
                Vector2 pivot = target.Pivot;
                float pX = w * pivot.X;
                float pY = h * pivot.Y;

                Vector3 S = target.node.LocalScale;
                Quaternion R = target.node.LocalRotation;

                Vector3 r = Vector3.Transform(new Vector3(-pX * S.X, -pY * S.Y, 0), R);

                float x = localPos.X - r.X - pX;
                float y = localPos.Y - r.Y - pY;

                //// 强制绝对定位并写入消除缩放偏移后的 (x, y)
                //target.PositionType = YGPositionType.Absolute;
                //target.Postion = new LVector4(LValue.Point(x), LValue.Point(y), LValue.Point(0), LValue.Point(0));
                //target.node.Scene.AnyChaned = true;

                var new_pos = new LVector4(LValue.Point(x), LValue.Point(y), LValue.Point(0), LValue.Point(0));

                if (target.PositionType != YGPositionType.Absolute)
                {
                    EngineShared.EventBus.Publish(new SetUIPosEvent
                    {
                        scene_id = target.node.SceneID,
                        node_id = target.node.ObjectID,
                        snap = false,
                        pt = YGPositionType.Absolute,
                        type = 0
                    });
                }

                EngineShared.EventBus.Publish(new SetUIPosEvent
                {
                    scene_id = target.node.SceneID,
                    node_id = target.node.ObjectID,
                    snap = false,
                    p = new_pos,
                    type = 1
                });
            }
        }

        public void UpdateGizmo(UIElement target)
        {
            if (UIControlRoot == null || target == null || target.node == null)
            {
                SetActive(false);
                return;
            }

            UIControlRoot.ActiveSelf = target.node.Active;
            if (!UIControlRoot.ActiveSelf) return;

            Vector2 pos = target.node.Position.XY();
            Vector2 size = target.ActualSize * target.node.Scale.XY();

            // 1. 包围盒对齐目标元素渲染大小
            UIBoundRect.uie.Poistion = new LVector4(LValue.Point(pos.X), LValue.Point(pos.Y), LValue.Point(0), LValue.Point(0));
            UIBoundRect.uie.Size = new LVector2(LValue.Point(size.X), LValue.Point(size.Y));

            // 2. Pivot 准星对齐真实缩放后的 Pivot 世界坐标
            Vector2 pivotWorld = GetPivotWorldPos(target);
            Pivot.uie.Poistion = new LVector4(LValue.Point(pivotWorld.X - PIVOT_SIZE * 0.5f), LValue.Point(pivotWorld.Y - PIVOT_SIZE * 0.5f), LValue.Point(0), LValue.Point(0));
            Pivot.uie.Size = new LVector2(LValue.Point(PIVOT_SIZE), LValue.Point(PIVOT_SIZE));

            var set = MDB.Instance.Settings.Get<EditorMarkSetting>();

            UIBoundRect.ActiveSelf = set.UIFocus;
        }

        public void Dispose()
        {
            UIEditorRoot = null;
            UIControlRoot = null;
            UIBoundRect = null;
            Pivot = null;
            isDragging = false;
        }
    }
}