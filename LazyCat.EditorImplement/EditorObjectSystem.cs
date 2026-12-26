using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using LazyCat.Core.Graphic.Shader.RSS;
using LazyCat.Core.Resources;
using LazyCat.Core.SceneSystems;
using LazyCat.Core.Settings;
using LazyCat.Graphic;
using System.Numerics;
using System.Reflection;

namespace LazyCat.EditorImplement
{



    [ManagedSystem(work = RunningMode.DevPlay | RunningMode.Editor, work_on_prefab = true)]
    internal class EditorObjectSystem : SceneSystemBase,
    IEventHandler<EditorSelectNodeEvent>
    {
        Node EditorOnly;

        Node UIEditorOnly;

        Node EditorCamera;
        Node XYGrid;

        Material mat_XYGrid;

        Node CoordinateAxis;
        Node Particle;
        Node Light;
        Node Camera;

        Node Audio;

        Node Colliders;

        Node Sensors;
        Node Bones; // 新增骨骼根节点

        Node Frustum;

        Node BoundBox;

        // protected override bool Disable => !IsEditorMode;

        protected override bool Disable => RunningMode == RunningMode.Release;

        static readonly Dictionary<string, Material> mats = new();

        public EditorObjectSystem(SceneBase scene) : base(scene)
        {
            InitMat();
        }

        void InitMat()
        {
            if (mats.ContainsKey(nameof(Camera)) == false)
            {
                var mat = new Material
                {
                    Shader = ResourceManager.Instance.LoadShader<RSS_CutoutIcon>(),
                    RenderingMode = RenderingMode.Cutout,
                    Cull = CullMode.Off,
                    SSR = false
                };

                mat.SetPara(nameof(RSS_CutoutIcon.ALBEDO_TEX), BuiltInRes.Textures.ICON_Camera);

                mats.Add(nameof(Camera), mat);
            }

            if (mats.ContainsKey(nameof(Particle)) == false)
            {
                var mat = new Material
                {
                    Shader = ResourceManager.Instance.LoadShader<RSS_CutoutIcon>(),
                    RenderingMode = RenderingMode.Cutout,
                    Cull = CullMode.Off,
                    SSR = false
                };

                mat.SetPara(nameof(RSS_CutoutIcon.ALBEDO_TEX), BuiltInRes.Textures.ICON_ParticleEmitter);

                mats.Add(nameof(Particle), mat);
            }

            if (mats.ContainsKey(nameof(DirectionalLight)) == false)
            {
                var mat = new Material
                {
                    Shader = ResourceManager.Instance.LoadShader<RSS_CutoutIcon>(),
                    RenderingMode = RenderingMode.Cutout,
                    Cull = CullMode.Off,
                    SSR = false
                };

                mat.SetPara(nameof(RSS_CutoutIcon.ALBEDO_TEX), BuiltInRes.Textures.ICON_DirectionalLight);

                mats.Add(nameof(DirectionalLight), mat);
            }

            if (mats.ContainsKey(nameof(PointLight)) == false)
            {
                var mat = new Material
                {
                    Shader = ResourceManager.Instance.LoadShader<RSS_CutoutIcon>(),
                    RenderingMode = RenderingMode.Cutout,
                    Cull = CullMode.Off,
                    SSR = false
                };

                mat.SetPara(nameof(RSS_CutoutIcon.ALBEDO_TEX), BuiltInRes.Textures.ICON_PointLight);

                mats.Add(nameof(PointLight), mat);
            }

            if (mats.ContainsKey(nameof(SpotLight)) == false)
            {
                var mat = new Material
                {
                    Shader = ResourceManager.Instance.LoadShader<RSS_CutoutIcon>(),
                    RenderingMode = RenderingMode.Cutout,
                    Cull = CullMode.Off,
                    SSR = false
                };

                mat.SetPara(nameof(RSS_CutoutIcon.ALBEDO_TEX), BuiltInRes.Textures.ICON_SpotLight);

                mats.Add(nameof(SpotLight), mat);
            }

            if (mats.ContainsKey(nameof(AudioSource)) == false)
            {
                var mat = new Material
                {
                    Shader = ResourceManager.Instance.LoadShader<RSS_CutoutIcon>(),
                    RenderingMode = RenderingMode.Cutout,
                    Cull = CullMode.Off,
                    SSR = false
                };

                mat.SetPara(nameof(RSS_CutoutIcon.ALBEDO_TEX), BuiltInRes.Textures.ICON_AudioSource);

                mats.Add(nameof(AudioSource), mat);
            }


        }

        public override void Update()
        {
            if (Disable) return;

            Init(Scene);

            var set = MDB.Instance.Settings.Get<EditorMarkSetting>();

            bool is_uiscene = IsUIScene();

            XYGrid.ActiveSelf = !is_uiscene && set.Grid;
            if (set.Grid)
            {
                mat_XYGrid.SetPara(nameof(RSS_XYGrid.GRID_SIZE), Math.Clamp(set.GridSize, 0.1f, 1000));
            }

            CoordinateAxis.ActiveSelf = !is_uiscene && set.CoordinateAxis;

            DrawLights(!is_uiscene && set.LightIcon);

            DrawCamera(!is_uiscene && set.CameraIcon);

            DrawParticle(!is_uiscene && set.ParticleIcon);

            DrawFrustum(!is_uiscene && set.Frustum);

            DrawCollider(!is_uiscene && set.Collider);

            DrawSensor(!is_uiscene && set.Sensor);

            DrawAudio(!is_uiscene && set.Audio);

            DrawBone(!is_uiscene && set.Bone);

            DrawBroundBox(!is_uiscene && set.BoundBox);
        }

        readonly List<Node> bone_nodes = new List<Node>();





        void DrawBroundBox(bool draw)
        {
            if (SelectedNode.IsZero)
            {
                draw = false;
            }

            BoundBox.ActiveSelf = draw;

            if (!draw) return;

            var node = Scene.GetNode(SelectedNode);

            if (!(node?.GetComponent<Render>() is Render r))
            {
                BoundBox.ActiveSelf = false;
                return;
            }

            var b = Scene.Context.RenderSystem.world_boundbox[r.rsid];

            Span<Vector3> ps = stackalloc Vector3[8];

            ps[0] = b.Min;                                                    // (0, 0, 0) 底面左下
            ps[1] = new Vector3(b.Max.X, b.Min.Y, b.Min.Z);          // (1, 0, 0) 底面右下
            ps[2] = new Vector3(b.Min.X, b.Max.Y, b.Min.Z);          // (0, 1, 0) 底面左上
            ps[3] = new Vector3(b.Max.X, b.Max.Y, b.Min.Z);                  // (1, 1, 0) 底面右上

            ps[4] = new Vector3(b.Min.X, b.Min.Y, b.Max.Z);                  // (0, 0, 1) 顶面左下
            ps[5] = new Vector3(b.Max.X, b.Min.Y, b.Max.Z);                  // (1, 0, 1) 顶面右下
            ps[6] = new Vector3(b.Min.X, b.Max.Y, b.Max.Z);                  // (0, 1, 1) 顶面左上
            ps[7] = b.Max;                                                    // (1, 1, 1) 顶面右上

            Span<Vector3> vs = stackalloc Vector3[24];
            vs[0] = ps[0]; vs[1] = ps[1];
            vs[2] = ps[1]; vs[3] = ps[3];
            vs[4] = ps[3]; vs[5] = ps[2];
            vs[6] = ps[2]; vs[7] = ps[0];

            // 顶面 4 条边
            vs[8] = ps[4]; vs[9] = ps[5];
            vs[10] = ps[5]; vs[11] = ps[7];
            vs[12] = ps[7]; vs[13] = ps[6];
            vs[14] = ps[6]; vs[15] = ps[4];

            // 垂直侧边 4 条边
            vs[16] = ps[0]; vs[17] = ps[4];
            vs[18] = ps[1]; vs[19] = ps[5];
            vs[20] = ps[2]; vs[21] = ps[6];
            vs[22] = ps[3]; vs[23] = ps[7];

            BoundBox.GetComponent<LineRender>().Line.Update(vs);




        }

        void DrawBone(bool draw)
        {
            Bones.ActiveSelf = draw;

            if (!draw) return;

            var sys = Scene.Context.GetSystem2<IBoneViewer>();
            if (sys == null || sys.Bones == null) return;

            var bones = sys.Bones;
            var len = bones.Length;

            vec4 color = new vec4(1, 1, 0, 0.5f);

            int activeCount = 0;

            for (int i = 0; i < len; i++)
            {
                var bone = bones[i];
                if (bone?.Node == null) continue;

                Node targetNode;
                MeshRender mr;

                if (activeCount < bone_nodes.Count)
                {
                    const float SACLE = 0.12f;

                    targetNode = bone_nodes[activeCount];
                    targetNode.ActiveSelf = true;
                    targetNode.Scale = new Vector3(SACLE);
                    mr = targetNode.GetComponent<MeshRender>();
                }
                else
                {
                    targetNode = Bones.NewChildNode();
                    mr = targetNode.AddComponent<MeshRender>();
                    mr.Material = BuiltInRes.Materials.DebugBlendMaterial;
                    mr.Mesh = BuiltInRes.Meshs.TriangularBipyramid; // 默认使用球体表示关节

                    mr.SetInstanceData(nameof(RSS_BlendTran.COLOR), color);
                    bone_nodes.Add(targetNode);
                }

                targetNode.redirect_node_id = bone.Node.ObjectID;
                targetNode.Position = bone.Node.Position;
                targetNode.Rotation = bone.Node.Rotation;

                activeCount++;
            }

            // 隐藏多余的缓存节点
            for (int i = activeCount; i < bone_nodes.Count; i++)
            {
                bone_nodes[i].ActiveSelf = false;
            }
        }

        bool IsUIScene()
        {
            return Scene is Prefab pre && pre.Root.IsUINode;
        }

        readonly List<Node> collider_nodes = new List<Node>();
        readonly List<Node> sensor_nodes = new List<Node>();

        void DrawCollider(bool draw)
            => DrawDebugShapes(draw, Colliders, collider_nodes, isSensor: false, new vec4(1, 0, 0, 0.3f));

        void DrawSensor(bool draw)
            => DrawDebugShapes(draw, Sensors, sensor_nodes, isSensor: true, new vec4(1, 1, 0, 0.3f));

        void DrawDebugShapes(bool draw, Node root, List<Node> cache, bool isSensor, vec4 color)
        {
            root.ActiveSelf = draw;
            if (!draw) return;

            int nodeIndex = 0;
            var physics = Scene.Context.PhysicsSystem;

            for (int i = 0; i < physics.Top; i++)
            {
                var collider = physics.acolliders[i];
                if (collider == null) continue;
                if (!(collider.IsEnabled && collider.Active)) continue;
                if (collider.IsSensor != isSensor) continue;

                // 建议提前过滤掉无 Mesh 的情况，避免白白创建/获取节点（见下方说明）
                if (collider is ConvexHullCollider c && c.Mesh == null) continue;
                if (collider is MeshCollider m && m.Mesh == null) continue;

                Node t;
                MeshRender mr;

                // 1. 获取或创建用于 Debug 渲染的 Node 与 MeshRender
                if (nodeIndex < cache.Count)
                {
                    t = cache[nodeIndex];
                    t.ActiveSelf = true;
                    mr = t.GetComponent<MeshRender>();
                }
                else
                {
                    t = root.NewChildNode();
                    t.SetLayersNoLimit(t.Layer | NodeLayers.DISABLE_PICK);
                    mr = t.AddComponent<MeshRender>();
                    mr.Material = BuiltInRes.Materials.DebugBlendMaterial;
                    mr.ReceiveShadow = false;
                    mr.CastShadow = false;

                    cache.Add(t);
                }

                mr.SetInstanceData(nameof(RSS_BlendTran.COLOR), color);

                // 2. 根据不同的碰撞体类型，绑定对应的 Mesh 几何体
                if (collider is BoxCollider)
                {
                    mr.Mesh = BuiltInRes.Meshs.Box;
                    t.Scale = collider.Node.Scale * 1.01f;
                }
                else if (collider is CapsuleCollider cc)
                {
                    mr.Mesh = BuiltInRes.Meshs.Capsule;
                    var scale = collider.Node.Scale;
                    var min = CEM.Min([scale[0], scale[1], scale[2]]);
                    float height = cc.Height * min;
                    float radius = cc.Radius * min;
                    t.Scale = new Vector3(radius * 2, height * 0.5f, radius * 2);
                }
                else if (collider is SphereCollider sc)
                {
                    mr.Mesh = BuiltInRes.Meshs.Sphere;
                    var scale = sc.Node.Scale;
                    var min = CEM.Min([scale[0], scale[1], scale[2]]);
                    float radius = sc.Radius * min;
                    t.Scale = new Vector3(radius * 2, radius * 2, radius * 2);
                }
                else if (collider is ConvexHullCollider chc)
                {
                    mr.Mesh = chc.Mesh.GetConvexHullMesh();
                    t.Scale = collider.Node.Scale * 1.01f;
                }
                else if (collider is MeshCollider mc)
                {
                    mc.Mesh.Apply();
                    mr.Mesh = mc.Mesh;
                    t.Scale = collider.Node.Scale * 1.01f;
                }

                // 3. 同步碰撞体的空间变换
                t.Position = collider.Node.Position + Vector3.Transform(collider.ILocalOffset * collider.Node.Scale, collider.Node.Rotation);
                t.Rotation = collider.Node.Rotation;
                t.redirect_node_id = collider.Node.ObjectID;

                nodeIndex++;
            }

            // 4. 隐藏当前帧未被使用的多余缓存节点
            for (int i = nodeIndex; i < cache.Count; i++)
            {
                cache[i].ActiveSelf = false;
            }
        }


        bool ini = false;

        void Init(SceneBase scene)
        {
            if (ini) return;

            var root = scene.NewEditorOnlyNode();
            root.Name = "EditorMarksRoot";

            EditorOnly = root;

            var uiroot = scene.NewEditorOnlyNode(true);
            uiroot.Name = "UIEditorMarksRoot";
            uiroot.SetLayersNoLimit(uiroot.Layer | NodeLayers.DISABLE_PICK);

            UIEditorOnly = uiroot;

            EditorCamera = CreateEditorCaemrea(root);
            
            var (node, mat) = CreateXYGrid(root);

            XYGrid = node;
            mat_XYGrid = mat;

            CoordinateAxis = CreateCoordinateAxis(root);

            BoundBox = CreateBoundBox(root);

            Particle = EditorOnly.NewChildNode();
            Particle.Name = "Particle";
            Light = EditorOnly.NewChildNode();
            Light.Name = "Light";
            Camera = EditorOnly.NewChildNode();
            Camera.Name = "Camera";
            Frustum = EditorOnly.NewChildNode();
            Frustum.Name = "Frustum";

            Audio = EditorOnly.NewChildNode();
            Audio.Name = "Audio";

            Colliders = EditorOnly.NewChildNode();
            Colliders.Name = "Colliders";

            Sensors = EditorOnly.NewChildNode();
            Sensors.Name = "Sensors";

            Bones = EditorOnly.NewChildNode();
            Bones.Name = "Bones";



            ini = true;
        }

        static Node CreateBoundBox(Node root)
        {
            var node = root.NewChildNode();

            var lr = node.AddComponent<LineRender>();

            lr.Material = BuiltInRes.Materials.SimpleLine;
            lr.LineColor = Colors.Orange;

            Line line = new Line();
            lr.Line = line;

            return node;
        }


        static Node CreateEditorCaemrea(Node root)
        {
            var node = root.NewChildNode();
            node.Name = "EditorCamera";

            var camera = node.AddComponent<Camera>();
            camera.Far = 10000f;
            var ws = CEM.GetWindowsSize();
            camera.Aspect = ws.X / ws.Y;
            camera.Fov = 60;
            camera.SetLayersNoLimit(uint.MaxValue);

            return node;
        }

        static Node CreateCoordinateAxis(Node root)
        {
            Node cr = root.NewChildNode();

            var mat = BuiltInRes.Materials.SimpleLine;

            const float MIN = -10000;
            const float MAX = 10000;

            {
                Line line = new Line();
                line.Update([new Vector3(MIN, 0, 0), new Vector3(MAX, 0, 0)]);

                var node = cr.NewChildNode();
                node.Name = "X";

                var lr = node.AddComponent<LineRender>();
                lr.Geometry = line;
                lr.Material = mat;
                lr.LineColor = Colors.Red;

                //   lr.CastShadow = false;
                //   lr.ReceiveShadow = false;
            }

            {
                Line line = new Line();
                line.Update([new Vector3(0, MIN, 0), new Vector3(0, MAX, 0)]);

                var node = cr.NewChildNode();
                node.Name = "Y";

                var lr = node.AddComponent<LineRender>();
                lr.Geometry = line;
                lr.Material = mat;
                lr.LineColor = Colors.Green;
                //   lr.CastShadow = false;
                //   lr.ReceiveShadow = false;
            }

            {
                Line line = new Line();
                line.Update([new Vector3(0, 0, MIN), new Vector3(0, 0, MAX)]);

                var node = cr.NewChildNode();
                node.Name = "Z";

                var lr = node.AddComponent<LineRender>();
                lr.Geometry = line;
                lr.Material = mat;
                lr.LineColor = Colors.Blue;
                //   lr.CastShadow = false;
                //   lr.ReceiveShadow = false;
            }

            return cr;
        }


        static (Node node,Material mat) CreateXYGrid(Node root)
        {
            var node = root.NewChildNode();
            node.Name = "XYGrid";

            node.LocalPosition = new Vector3(0, -0.01f, 0);
            node.LocalEuler = new Vector3(-90, 0, 0);
            node.LocalScale = new Vector3(10000, 10000, 1);
            node.SetLayersNoLimit(node.Layer | NodeLayers.DISABLE_PICK);

            var mr = node.AddComponent<MeshRender>();
            mr.Geometry = BuiltInRes.Meshs.Quad;
            mr.CastShadow = false;
            mr.ReceiveShadow = false;

            var mat = new Material();
            mat.Shader = ResourceManager.Instance.LoadShader<RSS_XYGrid>();
            mat.RenderingMode = RenderingMode.Transparent;
            mat.Cull = CullMode.Off;


            mr.Material = mat;

            return (node,mat);
        }

        readonly List<Node> LightIconNodes = new();

        void DrawLights(bool draw)
        {
            Light.ActiveSelf = draw;

            if (!draw) return;

            var lights = EditorOnly.Scene.Context.LightSystem.lights;

            for (int i = 0; i < lights.Count; i++)
            {
                if (i >= LightIconNodes.Count)
                {
                    var n = NewLightIcon(lights[i]);
                    LightIconNodes.Add(n);
                }

                LightIconNodes[i].ActiveSelf = true;
                LightIconNodes[i].Position = lights[i].Node.Position;
                LightIconNodes[i].Rotation = lights[i].Node.Rotation;
                LightIconNodes[i].redirect_node_id = lights[i].Node.ObjectID;

                var l = lights[i];

                if (l is DirectionalLight)
                {
                    LightIconNodes[i].GetComponent<MeshRender>().Mesh = BuiltInRes.Meshs.DirLight;
                }
                else if (l is SpotLight)
                {
                    LightIconNodes[i].GetComponent<MeshRender>().Mesh = BuiltInRes.Meshs.SpotLight;
                }
                else
                {
                    LightIconNodes[i].GetComponent<MeshRender>().Mesh = BuiltInRes.Meshs.PointLight;
                }
            }

            for (int i = lights.Count; i < LightIconNodes.Count; i++)
            {
                LightIconNodes[i].ActiveSelf = false;
            }
        }

        Node NewLightIcon(LightSource light)
        {
            var node = Light.NewChildNode();

            //var lr = node.AddComponent<MeshRender>();
            //lr.Geometry = BuiltInRes.Meshs.Quad;
            //lr.Material = mats[light.GetType().Name];

            var lr = node.AddComponent<MeshRender>();
            lr.Geometry = BuiltInRes.Meshs.DirLight;
            lr.Material = BuiltInRes.Materials.DebugBlendMaterial;
            lr.SetInstanceData(nameof(RSS_BlendTran.COLOR), LightYellow);

            lr.CastShadow = false;
            lr.ReceiveShadow = false;

            return node;
        }

        readonly List<Node> CameraIconNodes = new();

        void DrawCamera(bool draw)
        {
            Camera.ActiveSelf = draw;

            if (!draw) return;

            using var ts = EditorOnly.Scene.Context.CameraSystem.cameras.Where(t => t.Node.IsEditorOnly == false).TempList();

            for (int i = 0; i < ts.Count; i++)
            {
                if (i >= CameraIconNodes.Count)
                {
                    var n = NewCameraIcon();
                    CameraIconNodes.Add(n);
                }

                CameraIconNodes[i].ActiveSelf = true;
                CameraIconNodes[i].Position = ts[i].Node.Position;
                CameraIconNodes[i].Rotation = ts[i].Node.Rotation;
                CameraIconNodes[i].redirect_node_id = ts[i].Node.ObjectID;
            }

            for (int i = ts.Count; i < CameraIconNodes.Count; i++)
            {
                CameraIconNodes[i].ActiveSelf = false;
            }
        }

        readonly List<Node> AudioIconNodes = new();

        void DrawAudio(bool draw)
        {
            Audio.ActiveSelf = draw;

            if (!draw) return;

            var ts = EditorOnly.Scene.Context.AudioSystem.sources;

            for (int i = 0; i < ts.Count; i++)
            {
                if (i >= AudioIconNodes.Count)
                {
                    var n = NewAudioIcon();
                    AudioIconNodes.Add(n);
                }

                AudioIconNodes[i].ActiveSelf = true;
                AudioIconNodes[i].Position = ts[i].Node.Position;
                AudioIconNodes[i].Rotation = ts[i].Node.Rotation;
                AudioIconNodes[i].redirect_node_id = ts[i].Node.ObjectID;
            }

            for (int i = ts.Count; i < AudioIconNodes.Count; i++)
            {
                AudioIconNodes[i].ActiveSelf = false;
            }
        }

        Node NewAudioIcon()
        {
            var node = Audio.NewChildNode();

            var lr = node.AddComponent<MeshRender>();
            lr.Geometry = BuiltInRes.Meshs.Quad;
            lr.Material = mats[nameof(AudioSource)];

            lr.CastShadow = false;
            lr.ReceiveShadow = false;

            return node;
        }

        static readonly vec4 LightYellow = new(0, 1, 1, 0.5f);

        Node NewCameraIcon()
        {
            var node = Camera.NewChildNode();

            //var lr = node.AddComponent<MeshRender>();
            //lr.Geometry = BuiltInRes.Meshs.Quad;
            //lr.Material = mats[nameof(Camera)];

            var lr = node.AddComponent<MeshRender>();
            lr.Geometry = BuiltInRes.Meshs.Camera;
            lr.Material = BuiltInRes.Materials.DebugBlendMaterial;
            lr.SetInstanceData(nameof(RSS_BlendTran.COLOR), LightYellow);

            lr.CastShadow = false;
            lr.ReceiveShadow = false;


            return node;
        }

        LineRender NewFrustumIcon()
        {
            var node = Frustum.NewChildNode();

            var lr = node.AddComponent<LineRender>();
            lr.Geometry = BuiltInRes.Lines.Light;
            lr.Material = BuiltInRes.Materials.SimpleLine;
            lr.LineColor = LightYellow.ToVector4();


            Line line = new Line();
            lr.Line = line;
            

            return lr;
        }

        readonly List<LineRender> FrustumIconNodes = new();

        void DrawFrustum(bool draw)
        {
            Frustum.ActiveSelf = draw;

            if (!draw) return;

            using var ts = EditorOnly.Scene.Context.CameraSystem.cameras.Where(t => t.Node.IsEditorOnly == false).TempList();

            for (int i = 0; i < ts.Count; i++)
            {
                if (i >= FrustumIconNodes.Count)
                {
                    var n = NewFrustumIcon();
                    FrustumIconNodes.Add(n);
                }

                ts[i].Update();

                using var ps = IconGeometry.GetFrustumSegments(ts[i].Frustum);

                FrustumIconNodes[i].Line.Update(ps.AsSpan());
                FrustumIconNodes[i].IsEnabled = true;
            }

            for (int i = ts.Count; i < FrustumIconNodes.Count; i++)
            {
                FrustumIconNodes[i].IsEnabled = false;
            }
        }

        readonly List<Node> ParticleIconNodes = new();

        void DrawParticle(bool draw)
        {
            Particle.ActiveSelf = draw;

            if (!draw) return;

            var ts = Particle.Scene.Context.ParticleSystem.ParticleEmitters;

            for (int i = 0; i < ts.Count; i++)
            {
                if (i >= ParticleIconNodes.Count)
                {
                    var n = NewParticleIcon();
                    ParticleIconNodes.Add(n);
                }

                ParticleIconNodes[i].ActiveSelf = true;
                ParticleIconNodes[i].Position = ts[i].Node.Position;
                ParticleIconNodes[i].Rotation = ts[i].Node.Rotation;
                ParticleIconNodes[i].redirect_node_id = ts[i].Node.ObjectID;
            }

            for (int i = ts.Count; i < ParticleIconNodes.Count; i++)
            {
                ParticleIconNodes[i].ActiveSelf = false;
            }
        }

        Node NewParticleIcon()
        {
            var node = Particle.NewChildNode();

            var lr = node.AddComponent<MeshRender>();
            lr.Geometry = BuiltInRes.Meshs.Quad;
            lr.Material = mats[nameof(Particle)];

            lr.CastShadow = false;
            lr.ReceiveShadow = false;

            return node;
        }

        public override void Dispose()
        {
            EditorCamera = null;
            XYGrid = null;
            CoordinateAxis = null;

            EditorOnly = null;
            UIEditorOnly = null;
            Audio = null;

            Colliders = null;

            Bones = null; // 释放骨骼节点引用
            Particle = null;
            Light = null;
            Camera = null;

            Frustum = null;

            FrustumIconNodes.Clear();
            ParticleIconNodes.Clear();
            CameraIconNodes.Clear();
            LightIconNodes.Clear();

            AudioIconNodes.Clear();

            collider_nodes.Clear();
            sensor_nodes.Clear();
            bone_nodes.Clear(); // 释放缓存列表

            base.Dispose();
        }

        void IEventHandler<EditorSelectNodeEvent>.Handle(EditorSelectNodeEvent e)
        {
            if (e.scene_id != Scene.SceneID)
            {
                SelectedNode = LCID.Zero;
            }
            else
            {
                var node = Scene.Context.NodeSystem.GetNode(e.node_id);

                if (node == null || node.IsUINode || node.IsEditorOnly)
                {
                    SelectedNode = LCID.Zero;
                }
                else
                {
                    SelectedNode = e.node_id;
                }
            }
        }

        LCID SelectedNode;


    }
}
