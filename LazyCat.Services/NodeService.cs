using LazyCat.Core;
using LazyCat.Core.Components;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;

namespace LazyCat.Services
{
    internal static class NodeService
    {
        #region 1. 场景与节点寻址基础设施

        /// <summary>
        /// 解析场景：0 默认当前激活场景；支持未加载时自动加载
        /// </summary>
        public static SceneBase ResolveScene(LCID sceneId, bool autoLoad = false)
        {
            if (sceneId.IsZero)
            {
                var active = SceneManager.Instance.ActiveScene;
                if (active != null) return active;
            }

            var scene = SceneManager.Instance.Opened.FirstOrDefault(t => t.SceneID == sceneId);

            if (scene == null && autoLoad && !sceneId.IsZero)
            {
                scene = ResourceManager.Instance.Load(sceneId) as SceneBase;
                scene?.Active();
            }

            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found or failed to load. scene_id: {sceneId}");
            }

            return scene;
        }

        /// <summary>
        /// 统一支持根据 NodeID 或 NodePath 双模式寻址
        /// </summary>
        public static Node FindNode(SceneBase scene, LCID? nodeId=null, string nodePath = null, bool required = false)
        {
            Node node = null;
            if (nodeId.IsValid())
            {
                node = scene.GetNode(nodeId.Value);
            }
            else if (!string.IsNullOrEmpty(nodePath))
            {
                node = scene.GetNodeByPath(nodePath);
            }

            if (node == null && required)
            {
                string target = nodeId.IsValid() ? $"id:{nodeId.Value}" : $"path:'{nodePath}'";
                throw new InvalidOperationException($"Node not found by {target} in scene {scene.SceneID}");
            }

            return node;
        }

        #endregion

        #region 2. 节点基础生命周期管理 (Create / Delete / Rename)

        /// <summary>
        /// 创建节点（支持 UI 节点、根节点/子节点、ID与Path双定位）
        /// </summary>
        public static Node CreateNode(
            LCID sceneId,
            string nodeName = null,
            LCID? parentNodeId = null,
            string parentPath = null,
            bool isUiNode = false,
            bool autoLoadScene = false)
        {
            var scene = ResolveScene(sceneId, autoLoadScene);
            Node parentNode = FindNode(scene, parentNodeId, parentPath);

            Node node;
            if (parentNode == null)
            {
                // 无父节点，作为根节点创建
                node = string.IsNullOrEmpty(nodeName)
                    ? scene.NewNode(null, isUiNode)
                    : scene.NewNode(null, isUiNode, nodeName);
            }
            else
            {
                // 创建为子节点
                node = string.IsNullOrEmpty(nodeName)
                    ? parentNode.NewChildNode()
                    : parentNode.NewChildNode(nodeName);
            }

            if (node == null)
            {
                throw new InvalidOperationException($"Failed to create node '{nodeName}' in scene {scene.SceneID}");
            }

            scene.AnyChanged = true;
            return node;
        }

        /// <summary>
        /// 删除节点（包含预制体根节点保护校验）
        /// </summary>
        public static void DeleteNode(LCID sceneId, LCID nodeId)
        {
            var scene = ResolveScene(sceneId);
            var node = scene.GetNode(nodeId);

            if (node == null)
            {
                throw new InvalidOperationException($"Node not found by id: {nodeId} in scene {scene.SceneID}");
            }

            if (scene is Prefab && node.Parent == null)
            {
                throw new InvalidOperationException("Prefab root node cannot be deleted.");
            }

            node.Dispose();
            scene.AnyChanged = true;
        }

        /// <summary>
        /// 节点重命名并同步通知事件
        /// </summary>
        public static void RenameNode(LCID sceneId, LCID nodeId, string newName)
        {
            var scene = ResolveScene(sceneId);
            var node = scene.GetNode(nodeId);

            if (node == null)
            {
                throw new InvalidOperationException($"Node not found by id: {nodeId} in scene {scene.SceneID}");
            }

            node.Name = newName;
            scene.AnyChanged = true;

            // 统一事件广播
            CmdCenter.Instance.Add(new NodeUpdatedNote
            {
                data = new HierarchyTreeItem(node),
                scene_id = scene.SceneID
            });
        }

        #endregion

        #region 3. 组件生命周期管理 (Add / Remove)

        /// <summary>
        /// 为节点添加组件（支持根据类型字符串解析）
        /// </summary>
        public static IComponent AddComponent(
            LCID sceneId,
            string componentTypeName,
            CopyComInfo info,
            LCID? nodeId = null,
            string nodePath = null,
            bool autoLoadScene = false)
        {
            var scene = ResolveScene(sceneId, autoLoadScene);
            var node = FindNode(scene, nodeId, nodePath, required: true);

            if(info.com_id.IsValid)
            {
                var sor_scene = ResourceManager.Instance.Load<SceneBase>(info.scene_id);

                if (sor_scene == null) return null;

                var sor_node = sor_scene.GetNode(info.node_id);

                if (sor_node == null) return null;

                var sor_com = sor_node.GetComponent(info.com_id);

                if (sor_com == null) return null;

                if(sor_com is LostComponent)
                {
                    throw new InvalidOperationException("can copy a LostComponent");
                }

                var sd = sor_com._GetObjectData();

                var com = node.AddComponent(sor_com.GetType());

                com._SetObjectData(sd);

                scene.AnyChanged = true;
                return com;
            }
            else
            {
                var type = TypeMapper.Map(componentTypeName);

                if (type == null)
                {
                    throw new InvalidOperationException($"Failed to map component type '{componentTypeName}' to a valid Type.");
                }

                var com = node.AddComponent(type);
                if (com == null)
                {
                    throw new InvalidOperationException($"AddComponent failed. Node:'{node.Name}', Type:'{type.FullName}'.");
                }

                scene.AnyChanged = true;
                return com;
            }


        }

        /// <summary>
        /// 移除节点指定组件（支持普通组件与 LostComponent）
        /// </summary>
        public static void RemoveComponent(LCID sceneId, LCID nodeId, LCID componentId)
        {
            var scene = ResolveScene(sceneId);
            var node = scene.GetNode(nodeId);

            if (node == null)
            {
                throw new InvalidOperationException($"Node not found by id: {nodeId} in scene {scene.SceneID}");
            }

            var com = node.GetComponent(componentId);
            if (com == null)
            {
                throw new InvalidOperationException($"Component {componentId} not found on node {nodeId}.");
            }

            bool success;
            if (com is LostComponent lc)
            {
                success = node.RemoveComponent(lc.Type);
            }
            else
            {
                success = node.RemoveComponent(com.GetType());
            }

            if (!success)
            {
                throw new InvalidOperationException($"Failed to remove component '{com.GetType().Name}'.");
            }

            scene.AnyChanged = true;
        }

        #endregion
    }
}
