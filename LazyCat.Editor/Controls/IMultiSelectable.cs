using System.Windows.Input;

namespace LazyCat.Editor.Controls
{

    public interface IHierarchicalSelectable<T> where T : class, IHierarchicalSelectable<T>
    {
        bool IsSelected { get; set; }
        bool IsMultiSelected { get; set; }
        bool IsExpanded { get; set; }
        bool IsVisible { get; set; }
        IReadOnlyList<T> Children { get; }
    }

    public interface IHierarchicalSelectableControl<T> where T : class, IHierarchicalSelectable<T>
    {
        // 控件提供这 3 个状态属性 + 根节点
        T AnchorNode { get; set; }
        bool PendingCollapse { get; set; }
        T PendingCollapseNode { get; set; }
        T Root { get; }
    }

    public static class HierarchicalSelectableControlExtensions
    {
        /// <summary>
        /// 鼠标按下选择逻辑
        /// </summary>
        public static void OnButtonDown<T>(this IHierarchicalSelectableControl<T> control, T clickedNode)
            where T : class, IHierarchicalSelectable<T>
        {
            if (clickedNode == null) return;

            var isCtrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            var isShift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

            control.PendingCollapse = false;
            control.PendingCollapseNode = null;

            if (isShift && control.AnchorNode != null)
            {
                control.Root?.SelectRange(control.AnchorNode, clickedNode);
            }
            else if (isCtrl)
            {
                clickedNode.IsMultiSelected = !clickedNode.IsMultiSelected;
                if (clickedNode.IsMultiSelected)
                {
                    control.AnchorNode = clickedNode;
                    clickedNode.IsSelected = true;
                }
                else
                {
                    clickedNode.IsSelected = false;
                }
            }
            else
            {
                if (clickedNode.IsMultiSelected)
                {
                    control.PendingCollapse = true;
                    control.PendingCollapseNode = clickedNode;
                    control.AnchorNode = clickedNode;
                    clickedNode.IsSelected = true;
                }
                else
                {
                    control.Root?.ClearAllSelection();
                    clickedNode.IsMultiSelected = true;
                    clickedNode.IsSelected = true;
                    control.AnchorNode = clickedNode;
                }
            }
        }

        /// <summary>
        /// 鼠标松开选择逻辑
        /// </summary>
        public static void OnButtonUp<T>(this IHierarchicalSelectableControl<T> control)
            where T : class, IHierarchicalSelectable<T>
        {
            if (control.PendingCollapse && control.PendingCollapseNode != null)
            {
                control.Root?.ClearAllSelection();
                control.PendingCollapseNode.IsMultiSelected = true;
                control.PendingCollapseNode.IsSelected = true;
                control.AnchorNode = control.PendingCollapseNode;

                control.PendingCollapse = false;
                control.PendingCollapseNode = null;
            }
        }

        /// <summary>
        /// 拖拽开始时重置折叠
        /// </summary>
        public static void ResetPendingCollapse<T>(this IHierarchicalSelectableControl<T> control)
            where T : class, IHierarchicalSelectable<T>
        {
            control.PendingCollapse = false;
            control.PendingCollapseNode = null;
        }
    }

    public static class HierarchicalSelectionExtensions
    {

        public static void ClearAllSelection<T>(this T root) where T : class, IHierarchicalSelectable<T>
        {
            ClearAllSelection(root.Children);
        }

        /// <summary>
        /// 清空集合中所有节点及其后代的选中状态
        /// </summary>
        public static void ClearAllSelection<T>(this IEnumerable<T> nodes) where T : class, IHierarchicalSelectable<T>
        {
            if (nodes == null) return;

            foreach (var node in nodes)
            {
                if (node == null) continue;
                node.IsMultiSelected = false;
                node.IsSelected = false;

                if (node.Children != null)
                {
                    node.Children.ClearAllSelection();
                }
            }
        }

        public static List<T> GetSelectedNodes<T>(this T root) where T : class, IHierarchicalSelectable<T>
        {
            return GetSelectedNodes(root.Children);
        }

        /// <summary>
        /// 递归获取当前树中所有处于多选状态的节点
        /// </summary>
        public static List<T> GetSelectedNodes<T>(this IEnumerable<T> nodes) where T : class, IHierarchicalSelectable<T>
        {
            var list = new List<T>();
            if (nodes == null) return list;

            CollectSelected(nodes, list);
            return list;

            static void CollectSelected(IEnumerable<T> currentNodes, List<T> result)
            {
                if (currentNodes == null) return;

                foreach (var node in currentNodes)
                {
                    if (node == null) continue;

                    if (node.IsMultiSelected)
                    {
                        result.Add(node);
                    }

                    if (node.Children != null)
                    {
                        CollectSelected(node.Children, result);
                    }
                }
            }
        }

        /// <summary>
        /// Shift 范围选择算法（按视觉顺序自动扁平化可见节点并框选）
        /// </summary>
        public static void SelectRange<T>(this IEnumerable<T> roots, T start, T end) where T : class, IHierarchicalSelectable<T>
        {
            if (roots == null || start == null || end == null) return;

            var flatList = new List<T>();
            FlattenVisibleNodes(roots, flatList);

            int startIndex = flatList.IndexOf(start);
            int endIndex = flatList.IndexOf(end);

            if (startIndex == -1 || endIndex == -1) return;

            int min = Math.Min(startIndex, endIndex);
            int max = Math.Max(startIndex, endIndex);

            roots.ClearAllSelection();
            for (int i = min; i <= max; i++)
            {
                flatList[i].IsMultiSelected = true;
            }
            end.IsSelected = true;

            static void FlattenVisibleNodes(IEnumerable<T> nodes, List<T> result)
            {
                if (nodes == null) return;

                foreach (var node in nodes)
                {
                    if (node == null || !node.IsVisible) continue;

                    result.Add(node);

                    // 仅展开且子节点不为空（兼顾目录懒加载占位符）时向下扁平
                    if (node.IsExpanded && node.Children != null && !(node.Children.Count == 1 && node.Children[0] == null))
                    {
                        FlattenVisibleNodes(node.Children, result);
                    }
                }
            }
        }

        public static void SelectRange<T>(this T root, T start, T end) where T : class, IHierarchicalSelectable<T>
        {
            SelectRange(root.Children, start, end);
        }
   
    }
}
