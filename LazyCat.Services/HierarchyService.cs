using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using System.Numerics;

namespace LazyCat.Services
{


    /// <summary>
    /// 场景层级管理业务服务层
    /// 统一处理层级树提取、扁平 DFS 检索、节点安全移动与重排、撤销重做及节点复制
    /// </summary>
    internal static class HierarchyService
    {
        #region 1. 层级检索与树构建 (Tree & Flat Query)

        /// <summary>
        /// 获取树状层级结构（递归树形，支持指定根节点与最大递归深度）
        /// </summary>
        /// <param name="sceneId">场景 ID，0 为当前激活场景</param>
        /// <param name="rootPath">指定根节点路径</param>
        /// <param name="rootNodeId">指定根节点 ID（优先于 rootPath）</param>
        /// <param name="maxDepth">最大遍历深度，-1 代表无限制</param>
        public static (HierarchyNodeDto dto, LCID scene_id) GetHierarchyTree(
            LCID sceneId,
            string rootPath = null,
            LCID? rootNodeId = null,
            int maxDepth = -1,
            bool editor_node = false)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found: {sceneId}");
            }

            NodeSysID root_nsid;

            if (rootNodeId.IsValid() || !string.IsNullOrEmpty(rootPath))
            {
                var node = NodeService.FindNode(scene, rootNodeId, rootPath, required: true);

                if (node == null)
                    throw new InvalidOperationException($"root node not found");

                root_nsid = node.NodeSID;

                var rootDto = node.GetHierarchyNodeDto();
                rootDto.path = CEM.GetPath(node);

                BuildSubTree(scene, root_nsid, rootDto, 0, maxDepth, editor_node);

                return (rootDto, scene.SceneID);
            }
            else
            {
                root_nsid = NodeSysID.Root;

                var rootDto = new HierarchyNodeDto
                {
                    path = null,
                    node_id = LCID.Zero,
                };

                BuildSubTree(scene, root_nsid, rootDto, 0, maxDepth, editor_node);

                return (rootDto, scene.SceneID);
            }

        }

        /// <summary>
        /// 获取场景扁平 DFS 层级列表（前端 Hierarchy 面板与 RPC 专用）
        /// </summary>
        public static HierarchyTreeItem[] GetFlatHierarchy(SceneBase scene)
        {

            var nodes = scene.Context.NodeSystem.CollectNodesDFS(false);
            return nodes.Select(n => new HierarchyTreeItem(n)).ToArray();
        }

        /// <summary>
        /// 递归构建子树
        /// </summary>
        private static void BuildSubTree(
            SceneBase scene,
            NodeSysID curr_node_id,
            HierarchyNodeDto currentDto,
            int currentDepth,
            int maxDepth,
            bool editor_node)
        {

            if (maxDepth >= 0 && currentDepth >= maxDepth)
            {
                return;
            }

            List<HierarchyNodeDto> l = [];

            foreach (var child in scene.Context.NodeSystem.GetChildren(curr_node_id))
            {
                if (!editor_node && child.IsEditorOnly) continue;

                var childDto = child.GetHierarchyNodeDto();
                childDto.path = CEM.GetPath(child);

                l.Add(childDto);

                BuildSubTree(scene, child.NodeSID, childDto, currentDepth + 1, maxDepth, editor_node);
            }

            if (l.Count > 0)
                currentDto.children = l.ToArray();
        }

        #endregion

        #region 2. 节点移动与重排 (Move & Reorder)

        /// <summary>
        /// 移动节点至目标节点的指定相对位置（内置成环拦截、UI 合规性拦截与多选去重）
        /// </summary>
        /// <returns>返回用于 Undo 的快照信息</returns>
        public static MoveNodeSnapshot MoveNodes(
            LCID sceneId,
            LCID[] nodeIds,
            LCID tarNodeId,
            HierarchyMoveType moveType)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null)
                throw new InvalidOperationException($"Scene not found: {sceneId}");

            var tarNode = scene.GetNode(tarNodeId);
            if (tarNode == null) throw new InvalidOperationException($"Target node {tarNodeId} not found.");

            if (nodeIds == null || nodeIds.Length == 0)
            {
                throw new ArgumentException("Source node_ids cannot be empty.");
            }

            if (nodeIds.Contains(tarNodeId))
            {
                throw new InvalidOperationException("A node cannot be moved relative to/inside itself.");
            }

            // 1. 抓取并校验有效节点对象
            var sourceNodes = new List<Node>(nodeIds.Length);
            foreach (var id in nodeIds)
            {
                var n = scene.GetNode(id);
                if (n != null) sourceNodes.Add(n);
            }

            // 2. 过滤：排除任何是另一个待移动节点的子代节点（只移动最顶层的祖先节点，保持内部嵌套稳定）
            var filteredNodes = new List<Node>();
            for (int i = 0; i < sourceNodes.Count; i++)
            {
                var n = sourceNodes[i];
                bool isDescendant = false;
                for (int j = 0; j < sourceNodes.Count; j++)
                {
                    if (i == j) continue;
                    if (n.IsChildOf(sourceNodes[j]))
                    {
                        isDescendant = true;
                        break;
                    }
                }
                if (!isDescendant) filteredNodes.Add(n);
            }

            if (filteredNodes.Count == 0)
            {
                throw new InvalidOperationException("No valid top-level nodes to move.");
            }

            // 3. 层级安全性与 UI 规则拦截校验
            var targetParent = (moveType == HierarchyMoveType.Inside) ? tarNode : tarNode.Parent;

            var snapshot = new MoveNodeSnapshot
            {
                scene_id = scene.SceneID,
                tar_node_id = tarNodeId,
                move_type = moveType,
                moved_node_ids = new LCID[filteredNodes.Count],
                old_parents = new LCID[filteredNodes.Count],
                old_next_siblings = new LCID[filteredNodes.Count],
                old_local_scales = new Vector3[filteredNodes.Count]
            };

            for (int i = 0; i < filteredNodes.Count; i++)
            {
                var node = filteredNodes[i];
                snapshot.moved_node_ids[i] = node.ObjectID;
                snapshot.old_parents[i] = node.Parent?.ObjectID ?? LCID.Zero;
                snapshot.old_local_scales[i] = node.LocalScale;
                snapshot.old_next_siblings[i] = node.GetNextSibling()?.ObjectID ?? LCID.Zero;

                // 成环拦截：不能把父节点移入自己的子孙分支中
                if (tarNode.IsChildOf(node))
                {
                    throw new InvalidOperationException($"Node {node.Name} cannot move into its own descendant {tarNode.Name}.");
                }

                // UI 根节点限制
                if (targetParent == null && node.IsUINode && !node.uie.is_uiroot)
                {
                    throw new InvalidOperationException("Only one UI root allowed under scene root.");
                }

                // UI / 非 UI 层级隔离
                if (targetParent != null && targetParent.IsUINode != node.IsUINode)
                {
                    throw new InvalidOperationException($"UI mismatch: Target parent UI={targetParent.IsUINode}, Node UI={node.IsUINode}.");
                }
            }

            // 4. 执行移动
            ApplyMove(moveType, tarNode, filteredNodes);

            scene.AnyChanged = true;
            return snapshot;
        }

        /// <summary>
        /// 撤销移动（按逆序放回，恢复原父级、兄弟顺序与原始 LocalScale）
        /// </summary>
        public static void UndoMove(MoveNodeSnapshot snapshot)
        {
            if (snapshot?.moved_node_ids == null || snapshot.moved_node_ids.Length == 0) return;

            var scene = SceneService.GetScene(snapshot.scene_id, fallbackToActive: true);
            if (scene == null) return;

            for (int i = snapshot.moved_node_ids.Length - 1; i >= 0; i--)
            {
                var nodeId = snapshot.moved_node_ids[i];
                var oldParentId = snapshot.old_parents[i];
                var oldNextSiblingId = snapshot.old_next_siblings[i];

                var node = scene.GetNode(nodeId);
                if (node == null) continue;

                var oldParent = oldParentId.IsValid ? scene.GetNode(oldParentId) : null;

                if (oldNextSiblingId.IsValid)
                {
                    var nextSibling = scene.GetNode(oldNextSiblingId);
                    if (nextSibling != null)
                    {
                        node.MoveTo(nextSibling, NodeMoveType.Before);
                        CmdCenter.Instance.Add(new NodeMovedNote
                        {
                            type = 1, // Before
                            node_id = node.ObjectID,
                            tar_node_id = nextSibling.ObjectID
                        });
                    }
                    else
                    {
                        node.Parent = oldParent;
                        CmdCenter.Instance.Add(new NodeMovedNote
                        {
                            type = 3, // Inside
                            node_id = node.ObjectID,
                            tar_node_id = oldParentId
                        });
                    }
                }
                else
                {
                    node.Parent = oldParent;
                    CmdCenter.Instance.Add(new NodeMovedNote
                    {
                        type = 3, // Inside
                        node_id = node.ObjectID,
                        tar_node_id = oldParentId
                    });
                }

                // 还原局部缩放，防止变形
                if (snapshot.old_local_scales != null && i < snapshot.old_local_scales.Length)
                {
                    node.LocalScale = snapshot.old_local_scales[i];
                }
            }

            scene.AnyChanged = true;
        }

        /// <summary>
        /// 重做移动
        /// </summary>
        public static void RedoMove(MoveNodeSnapshot snapshot)
        {
            if (snapshot?.moved_node_ids == null || snapshot.moved_node_ids.Length == 0) return;

            var scene = SceneService.GetScene(snapshot.scene_id, fallbackToActive: true);
            if (scene == null) return;

            var tarNode = scene.GetNode(snapshot.tar_node_id);
            if (tarNode == null) return;

            var nodes = new List<Node>(snapshot.moved_node_ids.Length);
            foreach (var id in snapshot.moved_node_ids)
            {
                var n = scene.GetNode(id);
                if (n != null) nodes.Add(n);
            }

            if (nodes.Count == 0) return;

            ApplyMove(snapshot.move_type, tarNode, nodes);

            scene.AnyChanged = true;
        }

        /// <summary>
        /// 底层物理移动与消息分发
        /// </summary>
        private static void ApplyMove(HierarchyMoveType moveType, Node tarNode, List<Node> nodes)
        {
            if (nodes == null || nodes.Count == 0 || tarNode == null) return;

            byte typeByte = (byte)moveType;

            if (moveType == HierarchyMoveType.Inside)
            {
                foreach (var node in nodes)
                {
                    node.Parent = tarNode;
                    CmdCenter.Instance.Add(new NodeMovedNote
                    {
                        type = typeByte,
                        node_id = node.ObjectID,
                        tar_node_id = tarNode.ObjectID
                    });
                }
            }
            else if (moveType == HierarchyMoveType.Before || moveType == HierarchyMoveType.After)
            {
                var firstNode = nodes[0];
                var firstMove = moveType == HierarchyMoveType.Before ? NodeMoveType.Before : NodeMoveType.After;
                firstNode.MoveTo(tarNode, firstMove);

                CmdCenter.Instance.Add(new NodeMovedNote
                {
                    type = typeByte,
                    node_id = firstNode.ObjectID,
                    tar_node_id = tarNode.ObjectID
                });

                var lastNode = firstNode;
                for (int i = 1; i < nodes.Count; i++)
                {
                    var nextNode = nodes[i];
                    nextNode.MoveTo(lastNode, NodeMoveType.After);

                    CmdCenter.Instance.Add(new NodeMovedNote
                    {
                        type = 2, // After
                        node_id = nextNode.ObjectID,
                        tar_node_id = lastNode.ObjectID
                    });
                    lastNode = nextNode;
                }
            }
        }

        #endregion

        #region 3. 节点复制 (Copy)

        /// <summary>
        /// 复制节点（支持同场景或跨场景克隆）
        /// </summary>
        public static Node CopyNode(LCID sourceSceneId, LCID sourceNodeId, LCID toSceneId, LCID? toParentId = null)
        {
            var sourceScene = SceneService.GetScene(sourceSceneId, fallbackToActive: true);
            var toScene = SceneService.GetScene(toSceneId, fallbackToActive: true);

            if (sourceScene == null)
                throw new InvalidOperationException($"Source scene not found: {sourceSceneId}");
            if (toScene == null) throw new InvalidOperationException($"Destination scene not found: {toSceneId}");

            var sourceNode = sourceScene.GetNode(sourceNodeId);
            if (sourceNode == null) throw new InvalidOperationException($"Source node not found: {sourceNodeId}");

            Node parentNode = toParentId.IsValid() ? toScene.GetNode(toParentId.Value) : null;

            var copiedNode = toScene.Copy(sourceNode, parentNode, null);

            toScene.AnyChanged = true;

            CmdCenter.Instance.Add(new RecomNodeNote
            {
                scene_id = copiedNode.SceneID,
                node_id = copiedNode.ObjectID
            });

            return copiedNode;
        }

        #endregion
    }
}
