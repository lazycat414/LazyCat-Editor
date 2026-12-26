using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Resources;
using LazyCat.Core.UI;
using LazyCat.Graphic;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace LazyCat.Services
{
    public static class ScenePlacementService
    {
        #region 1. 统一生成入口

        /// <summary>
        /// 将指定路径的资产实例化并放置到场景中
        /// </summary>
        /// <param name="sceneId">场景 ID（优先使用）</param>
        /// <param name="assetPath">资源相对路径（如 "Prefabs/Player.prefab", "Texs/Icon.png"）</param>
        /// <param name="parentNodeId">父节点 ID，0 为场景根节点</param>
        /// <param name="useMousePos">是否使用当前编辑器视口鼠标射线交点对齐</param>
        /// <param name="pos">手动指定的局部位置（useMousePos 为 false 时生效）</param>
        /// <param name="roat">手动指定的局部旋转</param>
        /// <param name="scale">手动指定的局部缩放</param>
        /// <param name="scenePath">场景资源路径（当 sceneId 为 0 时回退使用）</param>
        /// <returns>生成的节点对象</returns>
        public static Node SpawnAsset(
            LCID sceneId,
            string assetPath,
            LCID? parentNodeId = null,
            bool useMousePos = false,
            Vector3? pos = null,
            Vector3? roat = null,
            Vector3? scale = null,
            string scenePath = null)
        {
            // 1. 定位目标场景
            var scene = ResolveScene(sceneId, scenePath);
            if (scene == null)
            {
                throw new InvalidOperationException($"Target scene not found. scene_id: {sceneId}, scene_path: '{scenePath}'");
            }

            // 2. 查询资源元数据
            if (!MDB.Instance.Resource.Query(assetPath, out var rRecord))
            {
                throw new InvalidOperationException($"Asset metadata not found in database: '{assetPath}'");
            }

            // 3. 根据资源类型调用专属工厂生成节点
            Node newNode = rRecord.type switch
            {
                ResourceType.Prefab => SpawnPrefab(scene, assetPath, parentNodeId ?? LCID.Zero, useMousePos),
                ResourceType.Mesh => SpawnMesh(scene, assetPath, parentNodeId ?? LCID.Zero),
                ResourceType.Texture2D => SpawnTextureSprite(scene, assetPath, parentNodeId ?? LCID.Zero),
                ResourceType.Audio => SpawnAudio(scene, assetPath, parentNodeId ?? LCID.Zero),
                _ => throw new NotSupportedException($"Spawning asset type '{rRecord.type}' into scene is not supported.")
            };

            if (newNode == null)
            {
                throw new InvalidOperationException($"Failed to spawn asset '{assetPath}' of type {rRecord.type}.");
            }

            // 4. 应用空间变换（鼠标拾取定位 vs 手动坐标定位）
            ApplyTransform(scene, newNode, rRecord.type, useMousePos, pos, roat, scale);

            scene.AnyChanged = true;
            return newNode;
        }

        #endregion

        #region 2. 各类型专属生成工厂

        private static Node SpawnPrefab(SceneBase scene, string path, LCID parentNodeId, bool useMousePos)
        {
            var prefab = ResourceManager.Instance.Load<Prefab>(path);
            if (prefab == null) throw new InvalidOperationException($"Failed to load Prefab: '{path}'");

            if (useMousePos)
            {
                var cameraNode = scene.GetNode("EditorCamera");
                var camera = cameraNode?.GetComponent<Camera>();
                var center = camera != null ? camera.Frustum.aabb.Center : Vector3.Zero;
                return scene.NewNode(prefab, parentNodeId, center);
            }

            return scene.NewNode(prefab, parentNodeId);
        }

        private static Node SpawnMesh(SceneBase scene, string path, LCID parentNodeId)
        {
            var mesh = ResourceManager.Instance.Load<Mesh>(path);
            if (mesh == null) throw new InvalidOperationException($"Failed to load Mesh: '{path}'");

            var node = scene.NewNode(parentNodeId);
            var mr = node.AddComponent<MeshRender>();
            mr.Mesh = mesh;

            return node;
        }

        private static Node SpawnTextureSprite(SceneBase scene, string path, LCID parentNodeId)
        {
            var tex = ResourceManager.Instance.Load<Texture2D>(path);
            if (tex == null) throw new InvalidOperationException($"Failed to load Texture2D: '{path}'");

            var node = scene.NewNode(parentNodeId, false, tex.Name);

            if (node.IsUINode)
            {
                var mr = node.AddComponent<UIImage>();
                mr.Image = tex;
                node.UIElement.Size = new LVector2(LValue.Point(tex.Size.X), LValue.Point(tex.Size.Y));
                return node;
            }
            else
            {
                // 封装材质自动创建与持久化逻辑
                var material = CreateOrGetSpriteMaterial(tex);
                var mr = node.AddComponent<MeshRender>();
                mr.Mesh = BuiltInRes.Meshs.Quad;
                mr.Material = material;

                return node;
            }
        }

        private static Node SpawnAudio(SceneBase scene, string path, LCID parentNodeId)
        {
            var audio = ResourceManager.Instance.Load<AudioData>(path);
            if (audio == null) throw new InvalidOperationException($"Failed to load AudioData: '{path}'");

            var node = scene.NewNode(parentNodeId);
            var audioSource = node.AddComponent<AudioSource>();
            audioSource.Audio = audio;

            return node;
        }

        /// <summary>
        /// 自动为贴图生成 SpriteShader 材质并保存为资源
        /// </summary>
        private static Material CreateOrGetSpriteMaterial(Texture2D tex)
        {
            var mat = new Material
            {
                Shader = ResourceManager.Instance.LoadShader<SpriteShader>(),
                RenderingMode = RenderingMode.Cutout
            };

            var name = $"Material_{tex.Name}_{mat.ResID}.res";
            var savePath = $"{CONS.ResDir}/{name}";
            mat.SetPara(nameof(SpriteShader.ALBEDO_TEX), tex);

            IAssetManager.Instance.SaveRes(mat, savePath);
            return ResourceManager.Instance.Load<Material>(mat.ResID);
        }

        #endregion

        #region 3. 辅助定位与场景寻址

        private static void ApplyTransform(
            SceneBase scene,
            Node node,
            ResourceType type,
            bool useMousePos,
            Vector3? pos,
            Vector3? roat,
            Vector3? scale)
        {
            if (useMousePos)
            {
                var editorCam = CEM.GetEditorCamera(scene);
                var re = CEM.GetMousePos(editorCam, node, EngineShared.editor_state.mouse_screen_uv);

                node.Position = re.pos;
                if (type != ResourceType.Prefab) // 原代码逻辑：Prefab 保持原旋转，其余对齐射线旋转
                {
                    node.Rotation = re.roat;
                }
            }
            else
            {
                if (pos.HasValue) node.LocalPosition = pos.Value;
                if (roat.HasValue) node.LocalEuler = roat.Value;
                if (scale.HasValue && scale.Value != Vector3.Zero) node.LocalScale = scale.Value;
            }
        }

        private static SceneBase ResolveScene(LCID sceneId, string scenePath)
        {
            if (sceneId.IsValid)
            {
                return SceneService.GetScene(sceneId, fallbackToActive: true);
            }

            if (!string.IsNullOrEmpty(scenePath) && MDB.Instance.Resource.Query(scenePath, out var record))
            {
                var scene = SceneService.GetScene(record.rid, fallbackToActive: false);
                if (scene == null)
                {
                    SceneService.LoadAndOpenScene(record.rid);
                    scene = SceneService.GetScene(record.rid, fallbackToActive: false);
                }
                return scene;
            }

            return SceneService.GetActiveScene();
        }

        #endregion
    }
}
