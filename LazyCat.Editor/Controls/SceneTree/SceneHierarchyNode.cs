using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{
    public class SceneHierarchyNode : IEvent, INotifyPropertyChanged, IHierarchicalSelectable<SceneHierarchyNode>
    {
        IReadOnlyList<SceneHierarchyNode> IHierarchicalSelectable<SceneHierarchyNode>.Children => Children;

        HierarchyTreeItem data;

        public HierarchyTreeItem Data
        {
            get => data;

            set
            {
                data = value;

                OnPropertyChanged(nameof(Name));
                OnPropertyChanged(nameof(FontColor));
            }
        }

        public bool IsPrefab => data.prefab_res_id.IsValid;

        public LCID node_id => data.id;

        public LCID parent_id
        {
            get => data.parent;

            set
            {
                var d = Data;
                d.parent = value;
                Data = d;
            }
        }


        private bool _isSelected;

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(nameof(IsSelected)); }
        }

        // --- 新增的多选标记属性 ---
        private bool _isMultiSelected;

        public bool IsMultiSelected
        {
            get => _isMultiSelected;
            set { _isMultiSelected = value; OnPropertyChanged(nameof(IsMultiSelected)); }
        }

        private bool _isExpanded;
        public bool IsExpanded
        {
            get => _isExpanded;
            set { _isExpanded = value; OnPropertyChanged(nameof(IsExpanded)); }
        }


        private bool _isVisible = true;
        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                _isVisible = value;
                OnPropertyChanged(nameof(IsVisible));
            }
        }

        public System.Windows.Media.Brush Fill => data.is_ui_node ? System.Windows.Media.Brushes.GreenYellow : System.Windows.Media.Brushes.LightGray;

        public SceneHierarchyNode(HierarchyTreeItem item)
        {
            this.data = item;
        }

        public string Name
        {
            get => data.name;

            set
            {
                if (data.name == value) return;

                data.name= value;

                OnPropertyChanged(nameof(Name));
            }
        }


        public void UpdateActive(bool active, bool active_self)
        {
            data.active = active;
            data.active_self = active_self;

            // 2. 触发自身属性更新通知，驱动 UI 刷新文字颜色和状态
            OnPropertyChanged(nameof(FontColor));

            // 3. 如果没有子节点，直接返回
            if (Children == null || Children.Count == 0) return;

            // 4. 使用局部栈模拟递归，自顶向下级联更新所有后代节点的 active 状态
            // 元组存储：(待更新节点, 其父节点的 active 状态)
            var updateStack = new Stack<(SceneHierarchyNode node, bool parentActive)>();

            for (int i = Children.Count - 1; i >= 0; i--)
            {
                updateStack.Push((Children[i], data.active));
            }

            while (updateStack.Count > 0)
            {
                var (current, parentActive) = updateStack.Pop();

                // 核心规则：子节点的 active 取决于【父节点是否激活】且【自身是否勾选 active_self】
                bool newActive = parentActive && current.data.active_self;

                // 仅在状态真正发生变化时才写回并通知 UI，避免无效刷新
                if (current.data.active != newActive)
                {
                    current.data.active = newActive;

                    current.OnPropertyChanged(nameof(FontColor));
                }

                // 将更深层的子节点压栈继续向下传递
                if (current.Children != null && current.Children.Count > 0)
                {
                    for (int i = current.Children.Count - 1; i >= 0; i--)
                    {
                        updateStack.Push((current.Children[i], newActive));
                    }
                }
            }
        }

        public System.Windows.Media.Brush FontColor
        {
            get
            {
                string resourceKey;

                if (data.prefab_type == 1)
                {
                    resourceKey = data.active ? "BrushPrefabActive" : "BrushPrefabInactive";
                }
                else
                {
                    resourceKey = data.active ? "BrushDefaultActive" : "BrushDefaultInactive";
                }

                // 使用 TryFindResource 安全获取，即使找不到也返回白色托底，避免程序崩溃
                return Application.Current.TryFindResource(resourceKey) as Brush ?? Brushes.White;
            }
        }


        public Visibility AddNode => data.prefab_res_id.IsValid ? Visibility.Collapsed : Visibility.Visible;

        public Visibility AddUINode
        {
            get
            {
                if (data.id.IsZero) return Visibility.Collapsed;

                return data.is_ui_node ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public Visibility RemoveNode
        {
            get
            {
                if (data.id.IsZero) return Visibility.Collapsed;

                return data.prefab_res_id.IsValid ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        public ObservableCollection<SceneHierarchyNode> Children { get; private set; } = [];

       

        static readonly Stack<SceneHierarchyNode> stack = [];

        public void Insert(SceneHierarchyNode node, int i = -1)
        {
            if (i < 0 || i >= Children.Count)
            {
                node.parent_id = node_id;
                Children.Add(node);
            }
            else
            {
                node.parent_id = node_id;
                Children.Insert(i, node);
            }
        }

        /// <summary>
        /// 寻找节点,不要用递归实现,模拟递归
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        public SceneHierarchyNode Find(LCID id)
        {
            if (id == this.node_id) return this;
          
            stack.Clear();

            stack.Push(this);

            while (stack.Count > 0)
            {
                var current = stack.Pop();

                if (current.node_id == id)
                {
                    return current;
                }

                if (current.Children != null && current.Children.Count > 0)
                {
                    for (int i = current.Children.Count - 1; i >= 0; i--)
                    {
                        stack.Push(current.Children[i]);
                    }
                }
            }

            return null;
        }


        public bool Remove(LCID id)
        {
            // 基础验证：ID 不合法或试图从当前节点删除自己（当前节点无法从“自己”中删除自己）
            if (id.IsZero || this.node_id == id)
            {
                return false;
            }

            stack.Clear();
            stack.Push(this);

            while (stack.Count > 0)
            {
                var current = stack.Pop();

                // 如果当前节点没有子节点，跳过
                if (current.Children == null || current.Children.Count == 0)
                {
                    continue;
                }

                // 关键点：在当前层级检查所有子节点
                // 使用 for 循环遍历子节点，查找匹配的 node_id
                for (int i = 0; i < current.Children.Count; i++)
                {
                    if (current.Children[i].node_id == id)
                    {
                        // 找到了目标节点的父节点（即 current），直接从其 Children 中移除
                        current.Children.RemoveAt(i);
                        return true; // 删除成功，退出方法
                    }
                }

                // 如果在当前层没找到，则将所有子节点压入栈，继续向深层搜索
                // 遵循 Find 的逻辑：从后往前压栈，保持深度优先遍历（DFS）的顺序一致
                for (int i = current.Children.Count - 1; i >= 0; i--)
                {
                    stack.Push(current.Children[i]);
                }
            }

            return false;
        }



        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}