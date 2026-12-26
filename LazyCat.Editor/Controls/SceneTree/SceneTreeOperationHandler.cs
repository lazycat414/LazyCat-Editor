using LazyCat.Core;
using LazyCat.Services.Reqs;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace LazyCat.Editor.Controls.SceneTree
{
    internal class SceneTreeOperationHandler : CommonOperationHandler
    {
        private readonly SceneTreeControl _control;
        private CopyDto _copySources = CopyDto.Null;
        private List<LCID> _moveSources = new();

        public SceneTreeOperationHandler(SceneTreeControl control)
        {
            _control = control ?? throw new ArgumentNullException(nameof(control));
        }

        // --- 1. 复制与粘贴逻辑 (Ctrl + C / Ctrl + V) ---

        protected override void OnBeginCopy(object sender, KeyEventArgs e)
        {
            List<SceneHierarchyNode> selected = _control.SelectedNodes;

            if (selected != null && selected.Count > 0)
            {
                // 过滤：仅保留各选中子树的顶层根节点
                List<SceneHierarchyNode> rootNodes = GetTopLevelRoots(selected);

                EditorShared.CopySource = rootNodes.ToArray();

                _copySources = new CopyDto
                {
                    scene_id = _control.SceneID,
                    node_ids = rootNodes.Select(s => s.node_id).ToArray()
                };

                _moveSources.Clear();
                e.Handled = true;
            }
        }
        /// <summary>
        /// 过滤选中的节点，剔除所有属于其它选中节点的子孙节点，只保留最顶层的根节点
        /// </summary>
        static List<SceneHierarchyNode> GetTopLevelRoots(IEnumerable<SceneHierarchyNode> selectedNodes)
        {
            var descendantIds = new HashSet<LCID>();
            var stack = new Stack<SceneHierarchyNode>();

            // 1. 遍历所有选中节点，将其所有的子孙节点 ID 存入哈希表中
            foreach (var node in selectedNodes)
            {
                // 如果当前节点已经被标记为某个更高层级节点的子孙，则不需要重复遍历其子树
                if (descendantIds.Contains(node.node_id))
                    continue;

                // 将当前节点的所有直接子节点入栈
                foreach (var child in node.Children)
                {
                    stack.Push(child);
                }

                // DFS 遍历所有子孙节点
                while (stack.Count > 0)
                {
                    var current = stack.Pop();
                    if (descendantIds.Add(current.node_id))
                    {
                        foreach (var child in current.Children)
                        {
                            stack.Push(child);
                        }
                    }
                }
            }

            // 2. 仅保留不在 descendantIds 中的顶层节点
            return selectedNodes.Where(n => !descendantIds.Contains(n.node_id)).ToList();
        }

        struct CopyDto
        {
            public LCID scene_id;

            public LCID[] node_ids;

            public static readonly CopyDto Null = new CopyDto
            {
                node_ids = [],
                scene_id = LCID.Zero
            };
        }

        protected override void OnEndCopy(object sender, KeyEventArgs e)
        {
            if (sender is TreeView tv)
            {
                if (_copySources.node_ids?.Length > 0)
                {
                    var par = tv.SelectedValue is SceneHierarchyNode s ? s.parent_id : LCID.Zero;

                    foreach (var sourceId in _copySources.node_ids)
                    {
                        Socket.Send(new CopyNodeReq
                        {
                            sou_scene_id = _copySources.scene_id,
                            sou_node_id = sourceId,
                            to_scene_id = _control.SceneID,
                            to_parent_id = par
                        });
                    }
                    e.Handled = true;
                }
            }
        }

        // --- 2. 剪切与移动逻辑 (Ctrl + X / Ctrl + V) ---

        protected override void OnBeginMove(object sender, KeyEventArgs e)
        {
            var selected = _control.SelectedNodes;
            if (selected.Count > 0)
            {
                _moveSources = selected.Select(s => s.node_id).ToList();
                // _copySources.Clear();
                _copySources = CopyDto.Null;
                e.Handled = true;
            }
        }

        protected override void OnEndMove(object sender, KeyEventArgs e)
        {
            if (sender is TreeView tv && tv.SelectedValue is SceneHierarchyNode target)
            {
                if (_moveSources.Count > 0)
                {
                    foreach (var sourceId in _moveSources)
                    {
                        if (sourceId != target.node_id)
                        {
                            Socket.Send(new MoveNodeReq
                            {
                                node_ids = [sourceId],
                                scene_id = _control.SceneID,
                                tar_node_id = target.node_id,
                                type = 3
                            });
                        }
                    }
                    _moveSources.Clear();
                    e.Handled = true;
                }
            }
        }

        // --- 3. 重命名逻辑 (F2) ---

        protected override void OnReName(object sender, KeyEventArgs e)
        {
            if (sender is TreeView tv && tv.SelectedValue is SceneHierarchyNode s)
            {
                EEM.RenameNode(s, _control.SceneID);
                e.Handled = true;
            }
        }

        // --- 4. 删除逻辑 (Delete) ---

        protected override void OnDelete(object sender, KeyEventArgs e)
        {
            var selected = _control.SelectedNodes;
            if (selected.Count > 0)
            {
                if (!EEM.DeleteWarn())
                {
                    e.Handled = true;
                    return;
                }

                foreach (var s in selected)
                {
                    Socket.Send(new NodeCURD { mode = 2, scene_id = _control.SceneID, node_id = s.node_id });
                }
                e.Handled = true;
            }
        }

        // --- 5. 拖拽业务逻辑辅助方法 ---

        /// <summary>
        /// 处理鼠标拖拽释放（Drop）之后的节点移动网络请求
        /// </summary>
        public void HandleDragDrop(List<SceneHierarchyNode> draggedNodes, SceneHierarchyNode targetNode, DropAdornerLocation pos)
        {
            if (draggedNodes == null || draggedNodes.Count == 0 || targetNode == null) return;

            byte type = pos switch
            {
                DropAdornerLocation.Before => 1,
                DropAdornerLocation.After => 2,
                DropAdornerLocation.Inside => 3,
                _ => 0
            };

            if (type > 0)
            {
                Socket.Send(new MoveNodeReq
                {
                    node_ids = draggedNodes.Select(t=>t.node_id).ToArray(),
                    scene_id = _control.SceneID,
                    tar_node_id = targetNode.node_id,
                    type = type
                });

            }
        }
    }
}