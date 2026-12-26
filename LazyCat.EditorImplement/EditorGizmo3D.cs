using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Dto;
using LazyCat.Core.Graphic.Shader.RSS;
using LazyCat.Core.Resources;
using LazyCat.Core.Settings;
using System.Numerics;

namespace LazyCat.EditorImplement
{
    internal enum GizmoControlMode
    {
        Local,
        World,
    }

    internal class EditorGizmo3D : IDisposable
    {
        private const float ALPHA = 0.8f;

        private Node ControlRoot;

        private Node MoveX, MoveY, MoveZ;
        private Node RotatorX, RotatorY, RotatorZ;
        private Node ScaleX, ScaleY, ScaleZ;

        private GizmoControlMode controlMode = GizmoControlMode.Local;

        // ==========================================
        // 拖拽状态缓存（用于处理纯数学无物理的平稳滑移）
        // ==========================================
        private Node activeDraggingNode = null; // 当前按住并拖拽的子轴向
        private Vector3 dragStartTargetPos;     // 拖拽开始时物体的 Position (World)
        private Quaternion dragStartTargetRot;  // 拖拽开始时物体的 Rotation (World)
        private Vector3 dragStartTargetScale;   // 拖拽开始时物体的 LocalScale
        private Vector3 dragStartHitPos;        // 拖拽开始时在平面上的交点坐标
        private Vector3 dragAxisDir;            // 拖拽当前轴向的世界空间向量
        private float dragStartOffset;          // 拖拽开始在轴线上的初始投影偏移量
        private Vector3 dragPlaneNormal;        // 投射面法线
        private Vector3 dragStartVector;        // 旋转求夹角时的初始向量方向

        private Material gizmoMaterial;

        public bool IsActive => ControlRoot != null && ControlRoot.ActiveSelf;

        public GizmoControlMode ControlMode
        {
            get => controlMode;
            set => SetControlMode(value);
        }

        public void Init(SceneBase scene, Material material)
        {
            gizmoMaterial = material;

            ControlRoot = scene.NewEditorOnlyNode();
            ControlRoot.Name = "EditorControlRoot";

            Create3DRotateGizmo(ControlRoot);
            Create3DMoveGizmo(ControlRoot);
            Create3DScaleGizmo(ControlRoot);

            UpdateScaleGizmoVisibility();
            ControlRoot.ActiveSelf = false;
        }

        public void SetActive(bool active)
        {
            if (ControlRoot != null)
            {
                ControlRoot.ActiveSelf = active;
            }
        }

        public void SetControlMode(GizmoControlMode mode)
        {
            if (controlMode == mode) return;

            controlMode = mode;
            activeDraggingNode = null;
            UpdateScaleGizmoVisibility();
        }

        private void UpdateScaleGizmoVisibility()
        {
            bool showScale = controlMode == GizmoControlMode.Local;
            if (ScaleX != null) ScaleX.ActiveSelf = showScale;
            if (ScaleY != null) ScaleY.ActiveSelf = showScale;
            if (ScaleZ != null) ScaleZ.ActiveSelf = showScale;
        }

        public void UpdateGizmo(Camera camera, Node selectedNode)
        {
            if (ControlRoot == null) return;

            ControlRoot.ActiveSelf = selectedNode != null && selectedNode.Active;

            if (!MDB.Instance.Settings.Get<EditorMarkSetting>().NodeController)
            {
                ControlRoot.ActiveSelf = false;
            }

            if (!ControlRoot.ActiveSelf) return;

            float s = 0f;
            if (camera != null)
            {
                var dis = Vector3.Distance(selectedNode.Position, camera.Node.Position);
                s = dis / 5f;
            }

            ControlRoot.LocalScale = new Vector3(s);
            ControlRoot.Position = selectedNode.Position;
            ControlRoot.Rotation = controlMode == GizmoControlMode.World
                ? Quaternion.Identity
                : selectedNode.Rotation;

            UpdateScaleGizmoVisibility();
        }

        KeyState node_controler_type;

        public void HandleInput(Camera camera, Node selectedNode)
        {
            if (camera == null || selectedNode == null) return;

            var ss = MDB.Instance.Settings.Get<ShortcutSetting>();

            if(ss.Other.NodeControllerType.IsValid(ref node_controler_type))
            {
                ControlMode = ControlMode == GizmoControlMode.World ? GizmoControlMode.Local : GizmoControlMode.World;
            }

            //state_r.pressed = IEditorKeyBoard.Instance.IsKeyPressed(ss.Other.NodeControlerType.Key);
            //state_r.UpdateKeyState();

            //if (state_r.keyup && IEditorKeyBoard.Instance.IsKeyPressed(Key.ControlLeft))
            //{
            //    ControlMode = ControlMode == GizmoControlMode.World ? GizmoControlMode.Local : GizmoControlMode.World;
            //}

            Ray ray = camera.GetRayFromScreenUV(EngineShared.editor_state.mouse_screen_uv);
            Node hitNode = null;

            if (activeDraggingNode != null)
            {
                hitNode = activeDraggingNode;
            }
            else
            {
                if (ControlRoot != null && ControlRoot.ActiveSelf)
                {
                    var mouseNodeId = EngineShared.editor_state.mouse_node_id;
                    if (mouseNodeId == RotatorX.ObjectID) hitNode = RotatorX;
                    else if (mouseNodeId == RotatorY.ObjectID) hitNode = RotatorY;
                    else if (mouseNodeId == RotatorZ.ObjectID) hitNode = RotatorZ;
                    else if (mouseNodeId == MoveX.ObjectID) hitNode = MoveX;
                    else if (mouseNodeId == MoveY.ObjectID) hitNode = MoveY;
                    else if (mouseNodeId == MoveZ.ObjectID) hitNode = MoveZ;
                    else if (controlMode == GizmoControlMode.Local)
                    {
                        if (mouseNodeId == ScaleX.ObjectID) hitNode = ScaleX;
                        else if (mouseNodeId == ScaleY.ObjectID) hitNode = ScaleY;
                        else if (mouseNodeId == ScaleZ.ObjectID) hitNode = ScaleZ;
                    }
                }
            }

            // 更新高亮渲染
            SetHighlight(MoveX, hitNode == MoveX);
            SetHighlight(MoveY, hitNode == MoveY);
            SetHighlight(MoveZ, hitNode == MoveZ);

            SetHighlight(RotatorX, hitNode == RotatorX);
            SetHighlight(RotatorY, hitNode == RotatorY);
            SetHighlight(RotatorZ, hitNode == RotatorZ);

            SetHighlight(ScaleX, hitNode == ScaleX);
            SetHighlight(ScaleY, hitNode == ScaleY);
            SetHighlight(ScaleZ, hitNode == ScaleZ);

            Control3D(camera, selectedNode, hitNode, ray.Origin, ray.Direction);
        }

        private void Control3D(Camera camera, Node target, Node hitNode, Vector3 rayOrigin, Vector3 rayDirection)
        {
            if (EngineShared.editor_state.ctrl_key.pressed) return;

            var left_btn = EngineShared.editor_state.left_btn;

            if (left_btn.keydown)
            {
                if (hitNode != null && target != null)
                {
                    activeDraggingNode = hitNode;

                    // 1. 记录初态
                    dragStartTargetPos = target.Position;
                    dragStartTargetRot = target.Rotation;
                    dragStartTargetScale = target.LocalScale;

                    bool isTranslation = activeDraggingNode == MoveX || activeDraggingNode == MoveY || activeDraggingNode == MoveZ;
                    bool isRotation = activeDraggingNode == RotatorX || activeDraggingNode == RotatorY || activeDraggingNode == RotatorZ;
                    bool isScaling = activeDraggingNode == ScaleX || activeDraggingNode == ScaleY || activeDraggingNode == ScaleZ;

                    // 2. 提取基础轴向
                    Vector3 axis = Vector3.Zero;
                    if (activeDraggingNode == MoveX || activeDraggingNode == RotatorX || activeDraggingNode == ScaleX)
                        axis = Vector3.UnitX;
                    else if (activeDraggingNode == MoveY || activeDraggingNode == RotatorY || activeDraggingNode == ScaleY)
                        axis = Vector3.UnitY;
                    else if (activeDraggingNode == MoveZ || activeDraggingNode == RotatorZ || activeDraggingNode == ScaleZ)
                        axis = Vector3.UnitZ;

                    // 3. 根据控制模式确定世界空间轴向
                    dragAxisDir = controlMode == GizmoControlMode.World
                        ? axis
                        : Vector3.Normalize(Vector3.Transform(axis, dragStartTargetRot));

                    if (isTranslation || isScaling)
                    {
                        Vector3 camForward = Vector3.Normalize(Vector3.Transform(Vector3.UnitZ, camera.Node.Rotation));
                        Vector3 tangent = Vector3.Cross(camForward, dragAxisDir);

                        if (tangent.LengthSquared() < 1e-4f)
                        {
                            Vector3 camUp = Vector3.Normalize(Vector3.Transform(Vector3.UnitY, camera.Node.Rotation));
                            tangent = Vector3.Cross(camUp, dragAxisDir);
                        }

                        tangent = Vector3.Normalize(tangent);
                        dragPlaneNormal = Vector3.Normalize(Vector3.Cross(dragAxisDir, tangent));

                        if (RayIntersectsPlane(rayOrigin, rayDirection, dragStartTargetPos, dragPlaneNormal, out Vector3 hitPoint))
                        {
                            dragStartHitPos = hitPoint;
                            dragStartOffset = Vector3.Dot(hitPoint - dragStartTargetPos, dragAxisDir);
                        }
                    }
                    else if (isRotation)
                    {
                        dragPlaneNormal = dragAxisDir;

                        if (RayIntersectsPlane(rayOrigin, rayDirection, dragStartTargetPos, dragPlaneNormal, out Vector3 hitPoint))
                        {
                            dragStartHitPos = hitPoint;
                            dragStartVector = Vector3.Normalize(hitPoint - dragStartTargetPos);
                        }
                    }
                }
            }
            else if (left_btn.keyup)
            {
                activeDraggingNode = null;
            }

            if (left_btn.pressed && activeDraggingNode != null && target != null)
            {
                bool isTranslation = activeDraggingNode == MoveX || activeDraggingNode == MoveY || activeDraggingNode == MoveZ;
                bool isRotation = activeDraggingNode == RotatorX || activeDraggingNode == RotatorY || activeDraggingNode == RotatorZ;
                bool isScaling = activeDraggingNode == ScaleX || activeDraggingNode == ScaleY || activeDraggingNode == ScaleZ;

                if (isTranslation)
                {
                    if (RayIntersectsPlane(rayOrigin, rayDirection, dragStartTargetPos, dragPlaneNormal, out Vector3 hitPoint))
                    {
                        float currentOffset = Vector3.Dot(hitPoint - dragStartTargetPos, dragAxisDir);
                        float delta = currentOffset - dragStartOffset;
                        var new_pos = dragStartTargetPos + dragAxisDir * delta;

                        EngineShared.EventBus.Publish(new SetTranEvent
                        {
                            scene_id = target.SceneID,
                            node_id = target.ObjectID,
                            type = 0,
                            p = new_pos,
                            snap = left_btn.keydown
                        });
                    }
                }
                else if (isRotation)
                {
                    if (RayIntersectsPlane(rayOrigin, rayDirection, dragStartTargetPos, dragPlaneNormal, out Vector3 hitPoint))
                    {
                        Vector3 currentVector = Vector3.Normalize(hitPoint - dragStartTargetPos);

                        float cosTheta = Math.Clamp(Vector3.Dot(dragStartVector, currentVector), -1f, 1f);
                        float sinTheta = Vector3.Dot(Vector3.Cross(dragStartVector, currentVector), dragPlaneNormal);
                        float angle = MathF.Atan2(sinTheta, cosTheta);

                        Quaternion deltaRot = Quaternion.CreateFromAxisAngle(dragAxisDir, angle);
                        var new_q = Quaternion.Normalize(deltaRot * dragStartTargetRot);

                        EngineShared.EventBus.Publish(new SetTranEvent
                        {
                            scene_id = target.SceneID,
                            node_id = target.ObjectID,
                            type = 1,
                            q = new_q,
                            snap = left_btn.keydown
                        });
                    }
                }
                else if (isScaling)
                {
                    if (RayIntersectsPlane(rayOrigin, rayDirection, dragStartTargetPos, dragPlaneNormal, out Vector3 hitPoint))
                    {
                        float currentOffset = Vector3.Dot(hitPoint - dragStartTargetPos, dragAxisDir);
                        float deltaWorld = currentOffset - dragStartOffset;

                        Vector3 parentScale = target.Parent != null ? target.Parent.Scale : Vector3.One;
                        float parentAxisScale = 1f;
                        if (activeDraggingNode == ScaleX) parentAxisScale = MathF.Abs(parentScale.X) > 1e-5f ? parentScale.X : 1f;
                        else if (activeDraggingNode == ScaleY) parentAxisScale = MathF.Abs(parentScale.Y) > 1e-5f ? parentScale.Y : 1f;
                        else if (activeDraggingNode == ScaleZ) parentAxisScale = MathF.Abs(parentScale.Z) > 1e-5f ? parentScale.Z : 1f;

                        float deltaLocalScale = deltaWorld / parentAxisScale;
                        Vector3 new_local_scale = dragStartTargetScale;
                        float actualDeltaLocal = 0f;

                        if (activeDraggingNode == ScaleX)
                        {
                            new_local_scale.X = MathF.Max(0.001f, dragStartTargetScale.X + deltaLocalScale);
                            actualDeltaLocal = new_local_scale.X - dragStartTargetScale.X;
                        }
                        else if (activeDraggingNode == ScaleY)
                        {
                            new_local_scale.Y = MathF.Max(0.001f, dragStartTargetScale.Y + deltaLocalScale);
                            actualDeltaLocal = new_local_scale.Y - dragStartTargetScale.Y;
                        }
                        else if (activeDraggingNode == ScaleZ)
                        {
                            new_local_scale.Z = MathF.Max(0.001f, dragStartTargetScale.Z + deltaLocalScale);
                            actualDeltaLocal = new_local_scale.Z - dragStartTargetScale.Z;
                        }

                        float actualDeltaWorld = actualDeltaLocal * parentAxisScale;
                        var new_world_pos = dragStartTargetPos + dragAxisDir * (actualDeltaWorld * 0.5f);

                        EngineShared.EventBus.Publish(new SetTranEvent
                        {
                            scene_id = target.SceneID,
                            node_id = target.ObjectID,
                            type = 0,
                            p = new_world_pos,
                            snap = left_btn.keydown
                        });

                        EngineShared.EventBus.Publish(new SetTranEvent
                        {
                            scene_id = target.SceneID,
                            node_id = target.ObjectID,
                            type = 2,
                            s = new_local_scale,
                            snap = left_btn.keydown
                        });
                    }
                }
            }
        }

        private static bool RayIntersectsPlane(Vector3 rayOrigin, Vector3 rayDirection, Vector3 planePoint, Vector3 planeNormal, out Vector3 intersectionPoint)
        {
            intersectionPoint = Vector3.Zero;
            float denom = Vector3.Dot(planeNormal, rayDirection);

            if (MathF.Abs(denom) > 1e-6f)
            {
                float t = Vector3.Dot(planePoint - rayOrigin, planeNormal) / denom;
                if (t >= 0f)
                {
                    intersectionPoint = rayOrigin + rayDirection * t;
                    return true;
                }
            }
            return false;
        }

        private static void SetHighlight(Node node, bool highlight)
        {
            node?.GetComponent<MeshRender>()?.SetInstanceData(nameof(RSS_BlendTran.HIGH_LIGHT), highlight ? 1 : 0);
        }

        private void Create3DMoveGizmo(Node par)
        {
            var arrowMesh = BuiltInRes.Meshs.Arrow;

            // X 轴正方向 (红)
            MoveX = par.NewChildNode();
            MoveX.Name = "MoveX";
            MoveX.LocalEuler = new Vector3(0, 90, 0);
            MoveX.LocalScale = Vector3.One;
            var mrX = MoveX.AddComponent<MeshRender>();
            mrX.Mesh = arrowMesh;
            mrX.CastShadow = mrX.ReceiveShadow = false;
            mrX.Material = gizmoMaterial;
            mrX.SetInstanceData(nameof(RSS_BlendTran.COLOR), new vec4(1f, 0f, 0f, ALPHA));

            // Y 轴正方向 (绿)
            MoveY = par.NewChildNode();
            MoveY.Name = "MoveY";
            MoveY.LocalEuler = new Vector3(-90, 0, 0);
            MoveY.LocalScale = Vector3.One;
            var mrY = MoveY.AddComponent<MeshRender>();
            mrY.Mesh = arrowMesh;
            mrY.CastShadow = mrY.ReceiveShadow = false;
            mrY.Material = gizmoMaterial;
            mrY.SetInstanceData(nameof(RSS_BlendTran.COLOR), new vec4(0f, 1f, 0f, ALPHA));

            // Z 轴正方向 (蓝)
            MoveZ = par.NewChildNode();
            MoveZ.Name = "MoveZ";
            MoveZ.LocalEuler = Vector3.Zero;
            MoveZ.LocalScale = Vector3.One;
            var mrZ = MoveZ.AddComponent<MeshRender>();
            mrZ.Mesh = arrowMesh;
            mrZ.CastShadow = mrZ.ReceiveShadow = false;
            mrZ.Material = gizmoMaterial;
            mrZ.SetInstanceData(nameof(RSS_BlendTran.COLOR), new vec4(0f, 0f, 1f, ALPHA));
        }

        private void Create3DScaleGizmo(Node par)
        {
            var boxMesh = BuiltInRes.Meshs.Box;
            const float offset = 1.2f;
            const float boxSize = 0.15f;

            // X 轴缩放 (红)
            ScaleX = par.NewChildNode();
            ScaleX.Name = "ScaleX";
            ScaleX.LocalPosition = new Vector3(offset, 0, 0);
            ScaleX.LocalScale = new Vector3(boxSize);
            var mrX = ScaleX.AddComponent<MeshRender>();
            mrX.Mesh = boxMesh;
            mrX.CastShadow = mrX.ReceiveShadow = false;
            mrX.Material = gizmoMaterial;
            mrX.SetInstanceData(nameof(RSS_BlendTran.COLOR), new vec4(1f, 0f, 0f, ALPHA));

            // Y 轴缩放 (绿)
            ScaleY = par.NewChildNode();
            ScaleY.Name = "ScaleY";
            ScaleY.LocalPosition = new Vector3(0, offset, 0);
            ScaleY.LocalScale = new Vector3(boxSize);
            var mrY = ScaleY.AddComponent<MeshRender>();
            mrY.Mesh = boxMesh;
            mrY.CastShadow = mrY.ReceiveShadow = false;
            mrY.Material = gizmoMaterial;
            mrY.SetInstanceData(nameof(RSS_BlendTran.COLOR), new vec4(0f, 1f, 0f, ALPHA));

            // Z 轴缩放 (蓝)
            ScaleZ = par.NewChildNode();
            ScaleZ.Name = "ScaleZ";
            ScaleZ.LocalPosition = new Vector3(0, 0, offset);
            ScaleZ.LocalScale = new Vector3(boxSize);
            var mrZ = ScaleZ.AddComponent<MeshRender>();
            mrZ.Mesh = boxMesh;
            mrZ.CastShadow = mrZ.ReceiveShadow = false;
            mrZ.Material = gizmoMaterial;
            mrZ.SetInstanceData(nameof(RSS_BlendTran.COLOR), new vec4(0f, 0f, 1f, ALPHA));
        }

        private void Create3DRotateGizmo(Node par)
        {
            var torusMesh = BuiltInRes.Meshs.QuarterCircle;

            // X 轴旋转 (红)
            RotatorX = par.NewChildNode();
            RotatorX.Name = "RotatorX";
            RotatorX.LocalEuler = new Vector3(0, -90, 0);
            RotatorX.LocalScale = Vector3.One;
            var mrX = RotatorX.AddComponent<MeshRender>();
            mrX.Mesh = torusMesh;
            mrX.CastShadow = mrX.ReceiveShadow = false;
            mrX.Material = gizmoMaterial;
            mrX.SetInstanceData(nameof(RSS_BlendTran.COLOR), new vec4(1f, 0f, 0f, 0.3f));

            // Y 轴旋转 (绿)
            RotatorY = par.NewChildNode();
            RotatorY.Name = "RotatorY";
            RotatorY.LocalEuler = new Vector3(90, 0, 0);
            RotatorY.LocalScale = Vector3.One;
            var mrY = RotatorY.AddComponent<MeshRender>();
            mrY.Mesh = torusMesh;
            mrY.CastShadow = mrY.ReceiveShadow = false;
            mrY.Material = gizmoMaterial;
            mrY.SetInstanceData(nameof(RSS_BlendTran.COLOR), new vec4(0f, 1f, 0f, 0.3f));

            // Z 轴旋转 (蓝)
            RotatorZ = par.NewChildNode();
            RotatorZ.Name = "RotatorZ";
            RotatorZ.LocalEuler = Vector3.Zero;
            RotatorZ.LocalScale = Vector3.One;
            var mrZ = RotatorZ.AddComponent<MeshRender>();
            mrZ.Mesh = torusMesh;
            mrZ.CastShadow = mrZ.ReceiveShadow = false;
            mrZ.Material = gizmoMaterial;
            mrZ.SetInstanceData(nameof(RSS_BlendTran.COLOR), new vec4(0f, 0f, 1f, 0.3f));
        }

        public void Dispose()
        {
            MoveX = null;
            MoveY = null;
            MoveZ = null;

            RotatorX = null;
            RotatorY = null;
            RotatorZ = null;

            ScaleX = null;
            ScaleY = null;
            ScaleZ = null;

            ControlRoot = null;
        }
    }
}