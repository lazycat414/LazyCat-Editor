using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;

namespace LazyCat.Services
{
    /// <summary>
    /// 预制体业务核心服务
    /// 统一管理节点保存为预制体资产、解除预制体关联（实例化）以及预制体实例的覆写重置（Revert）
    /// </summary>
    internal static class PrefabService
    {
        #region 1. 节点保存为预制体 (Save As Prefab)

        /// <summary>
        /// 将场景中的指定节点保存为新的 Prefab 资产文件
        /// </summary>
        /// <param name="sceneId">目标场景 ID</param>
        /// <param name="path">目标资产保存路径（如 "Prefabs/Player.prefab"）</param>
        /// <param name="nodeId">节点 ID（优先）</param>
        /// <param name="nodePath">节点路径（回退）</param>
        /// <returns>保存的预制体资产对象</returns>
        public static Prefab SaveAsPrefab(LCID sceneId, string path, LCID? nodeId = null, string nodePath = null)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("Prefab save path cannot be empty.");
            }

            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null) 
                throw new InvalidOperationException($"Scene not found: {sceneId}");

            var node = NodeService.FindNode(scene, nodeId, nodePath, required: true);

            // 1. 构建 Prefab 并落盘持久化
            var prefab = new Prefab();
            prefab.Set(node);
            IAssetManager.Instance.SaveRes(prefab, path);
            prefab.Dispose();

            // 2. 级联广播当前节点及其所有子代的更新事件（同步预制体图标与状态）
            NotifyPrefabHierarchyChanged(node);

            // 3. 标记场景脏
            scene.AnyChanged = true;

            return prefab;
        }

        #endregion

        #region 2. 预制体实例重置与解绑 (Revert & Unpack)

        /// <summary>
        /// 重置预制体实例的所有覆写数据（Revert），还原至预制体源资产的初始状态
        /// </summary>
        public static void RevertPrefabInstance(LCID sceneId, LCID? nodeId = null, string nodePath = null)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null) 
                throw new InvalidOperationException($"Scene not found: {sceneId}");

            var node = NodeService.FindNode(scene, nodeId, nodePath, required: true);

            // 1. 校验是否为有效的预制体实例 (type == 1)
            if (node.prefab_info.type != 1)
            {
                throw new InvalidOperationException($"Node '{node.Name}' is not an active prefab instance.");
            }

            // 2. 加载源预制体资产
            var prefab = ResourceManager.Instance.Load(node.prefab_info.prefab_res_id) as Prefab;
            if (prefab == null)
            {
                throw new InvalidOperationException($"Source prefab asset not found by RID: {node.prefab_info.prefab_res_id}");
            }

            // 3. 清空覆写数据并执行同步还原
            node.prefab_instance_datas = null;
            PrefabSynchronizer.HandleChanged(node, prefab,true);

            // 4. 修复原代码 Bug：必须广播更新并标记场景脏
            NotifyPrefabHierarchyChanged(node);
            scene.AnyChanged = true;
        }

        /// <summary>
        /// 解除预制体关联（Unpack / 实例化为普通场景节点）
        /// </summary>
        public static void UnpackPrefabInstance(LCID sceneId, LCID? nodeId = null, string nodePath = null)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null) 
                throw new InvalidOperationException($"Scene not found: {sceneId}");

            var node = NodeService.FindNode(scene, nodeId, nodePath, required: true);

            // 调用底层的实例化脱钩逻辑
            PrefabSynchronizer.InstancePrefab(node);

            // 同步广播与脏标记
            NotifyPrefabHierarchyChanged(node);
            scene.AnyChanged = true;
        }

        #endregion

        #region 3. 内部辅助函数

        /// <summary>
        /// 级联广播指定节点及其所有子孙节点的层级变更事件
        /// </summary>
        private static void NotifyPrefabHierarchyChanged(Node root)
        {
            if (root == null) return;

            // 广播当前根节点
            CmdCenter.Instance.Add(new NodeUpdatedNote
            {
                scene_id = root.SceneID,
                data = new HierarchyTreeItem(root)
            });

            // 遍历广播所有子代
            var allChildren = root.GetAllChildren();
            if (allChildren != null)
            {
                foreach (var child in allChildren)
                {
                    CmdCenter.Instance.Add(new NodeUpdatedNote
                    {
                        scene_id = child.SceneID,
                        data = new HierarchyTreeItem(child)
                    });
                }
            }
        }

        #endregion
    }
}
