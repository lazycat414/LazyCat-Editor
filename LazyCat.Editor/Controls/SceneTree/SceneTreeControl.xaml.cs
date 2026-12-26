using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.Net;
using LazyCat.Editor.Controls.SceneTree;
using LazyCat.Services.Reqs;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MenuItem = System.Windows.Controls.MenuItem;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// SceneTreeControl.xaml 的交互逻辑
    /// </summary>
    public partial class SceneTreeControl : UserControl
        , IHierarchicalSelectableControl<SceneHierarchyNode>
        , IEventHandler<GetHierarchyTreeFlatRes>
        , IEventHandler<NewNodeNote>
        , IEventHandler<NodeRemovedNote>
        , IEventHandler<NodeUpdatedNote>
        , IEventHandler<NodeMovedNote>
        , IEventHandler<SelectNodeEvent>
        , IEventHandler<SceneActivedNote>
        , IEventHandler<NodeActiveChangedNote>
        , IEventHandler<RecomNodeNote>
        , IEventHandler<AllSceneClosed>
        , IEventHandler<BeforeRunInstance>
    {
        public SceneTreeControl()
        {
            menu = EEM.CreateMenu(NodeMenuVM.Create());

            DataContext = this;

            InitializeComponent();

            Root = new SceneHierarchyNode(new HierarchyTreeItem { name = "Root", active = true, active_self = true });

            Tree.SelectedItemChanged += HierarchyTree_SelectedItemChanged;

            Tree.DataContext = Root;
            Tree.ItemsSource = Root.Children;

            // 实例化操作处理器，并动态绑定所有的按键事件
            oh = new SceneTreeOperationHandler(this);

            foreach (var t in oh.Events) Tree.KeyDown += t;

            EditorShared.EventBus.Reg(this);
        }

        public LCID SceneID { get; private set; }

        public bool IsPrefab { get; private set; }

        readonly ContextMenu menu;

        readonly SceneTreeOperationHandler oh;

        // --- IHierarchicalSelectableControl 接口属性实现 ---
        public SceneHierarchyNode Root { get; private set; }

        public SceneHierarchyNode AnchorNode { get; set; }
        public bool PendingCollapse { get; set; }
        public SceneHierarchyNode PendingCollapseNode { get; set; }

        readonly ClickDeterminer determiner = new();

        // 一行直接调用通用扩展方法
        public List<SceneHierarchyNode> SelectedNodes => Root.GetSelectedNodes() ?? [];

        public LCID SelectNode
        {
            get => _SelectNode;
            set
            {
                if (_SelectNode == value) return;

                _SelectNode = value;

                EditorShared.EventBus.Publish(new NodeSelectedEvent { scene_id = SceneID, node_id = value });

                Socket.Send(new SelectNodeReq { main = value, scene_id = SceneID , nodes= SelectedNodes.Select(t=>t.Data.id).ToArray() });
            }
        }

        LCID _SelectNode;

        private void HierarchyTree_SelectedItemChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is SceneHierarchyNode node)
            {
                if (SelectNode != node.node_id)
                {
                    SelectNode = node.node_id;
                }
            }
            else if (e.NewValue == null)
            {
                SelectNode = LCID.Zero;
            }
        }

        #region Filter Logic (筛选逻辑)

        private string _currentFilterText = string.Empty;
        private const string PLACEHOLDER_TEXT = "输入关键字筛选...";

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (SearchTextBox.Text == PLACEHOLDER_TEXT) return;

            _currentFilterText = SearchTextBox.Text;
            ApplyFilter(_currentFilterText);
        }

        private void SearchTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (SearchTextBox.Text == PLACEHOLDER_TEXT)
            {
                SearchTextBox.Text = string.Empty;
                SearchTextBox.Foreground = System.Windows.Media.Brushes.White;
            }
        }

        private void SearchTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(SearchTextBox.Text))
            {
                SearchTextBox.Text = PLACEHOLDER_TEXT;
                SearchTextBox.Foreground = System.Windows.Media.Brushes.Gray;
                _currentFilterText = string.Empty;
                ApplyFilter(string.Empty);
            }
        }

        private void ApplyFilter(string filterText)
        {
            if (Root == null) return;

            foreach (var node in Root.Children)
            {
                if (node != null)
                {
                    FilterNode(node, filterText);
                }
            }
        }

        private bool FilterNode(SceneHierarchyNode node, string filterText)
        {
            if (string.IsNullOrWhiteSpace(filterText))
            {
                node.IsVisible = true;

                foreach (var child in node.Children)
                {
                    if (child != null)
                    {
                        FilterNode(child, filterText);
                    }
                }
                return true;
            }

            bool matchesSelf = node.Name.Contains(filterText, StringComparison.OrdinalIgnoreCase);
            bool anyChildVisible = false;

            foreach (var child in node.Children)
            {
                if (child == null) continue;
                if (FilterNode(child, filterText))
                {
                    anyChildVisible = true;
                }
            }

            node.IsVisible = matchesSelf || anyChildVisible;

            if (anyChildVisible)
            {
                node.IsExpanded = true;
            }

            return node.IsVisible;
        }

        #endregion

        #region 多选与范围选择交互 (调用扩展方法)

        private void TreeViewItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var clickedTreeViewItem = FindParentTreeViewItem(e.OriginalSource as DependencyObject);
            if (clickedTreeViewItem != sender) return;

            if (e.OriginalSource is DependencyObject depObj && IsClickOnExpander(depObj)) return;

            if (sender is not TreeViewItem tvi || tvi.DataContext is not SceneHierarchyNode clickedNode) return;

            determiner.OnMouseDown(e);

            // 双击直接触发定位
            if (e.ClickCount == 2)
            {
                EditorShared.EventBus.Publish(new LookAtReq { scene_id = SceneID, node_id = clickedNode.node_id });
                e.Handled = true;
                return;
            }

            e.Handled = true;
            tvi.Focus();

            // 一行直接调用扩展方法
            this.OnButtonDown(clickedNode);

            // 同步更新当前主选择节点 ID
            if (clickedNode.IsMultiSelected)
            {
                SelectNode = clickedNode.node_id;
            }
            else
            {
                SelectNode = SelectedNodes.LastOrDefault()?.node_id ?? LCID.Zero;
            }
        }

        private void TreeViewItem_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            determiner.Reset();

            var clickedTreeViewItem = FindParentTreeViewItem(e.OriginalSource as DependencyObject);
            if (clickedTreeViewItem != sender) return;

            // 一行直接调用扩展方法（延迟折叠触发判定）
            this.OnButtonUp();

            if (AnchorNode != null && AnchorNode.IsMultiSelected)
            {
                SelectNode = AnchorNode.node_id;
            }
        }

        private static TreeViewItem FindParentTreeViewItem(DependencyObject child)
        {
            DependencyObject current = child;
            while (current != null)
            {
                if (current is TreeViewItem tvi)
                {
                    return tvi;
                }
                current = System.Windows.Media.VisualTreeHelper.GetParent(current);
            }
            return null;
        }

        private static bool IsClickOnExpander(DependencyObject current)
        {
            while (current != null)
            {
                if (current is System.Windows.Controls.Primitives.ToggleButton)
                {
                    return true;
                }
                current = System.Windows.Media.VisualTreeHelper.GetParent(current);
            }
            return false;
        }

        #endregion

        void Move(NodeMovedNote note)
        {
            var node = Root.Find(note.node_id);

            Root.Remove(node.node_id);

            var tar = Root.Find(note.tar_node_id);

            if (tar != null)
            {
                if (note.type == 3)
                {
                    tar.Insert(node, int.MaxValue);
                }
                else
                {
                    var par_node = Root.Find(tar.parent_id);
                    var index = par_node.Children.IndexOf(tar);
                    index = note.type == 1 ? index : index + 1;

                    par_node.Insert(node, index);
                }
            }
            else
            {
                //插入到了editor 节点前面
                Root.Insert(node);
            }

        }

        #region Event

        void IEventHandler<NewNodeNote>.Handle(NewNodeNote e)
        {
            if (e.scene_id != SceneID) return;

            SceneHierarchyNode parent = Root.Find(e.data.parent);

            if (parent == null) return;

            var new_node = new SceneHierarchyNode(e.data);

            int i = -1;

            if (e.data.next_sibl.IsValid)
            {
                i = CEM.IndexOf(parent.Children, t => t.Data.id == e.data.next_sibl);// parent.Children.IndexOf(t => );
            }

            parent.Insert(new_node, i);

            if(!EEM.IsRemoteMode())
            {
                Root.ClearAllSelection();

                new_node.IsMultiSelected = true;
                new_node.IsSelected = true;
                AnchorNode = new_node;
                SelectNode = new_node.node_id;
            }

        }

        void IEventHandler<NodeRemovedNote>.Handle(NodeRemovedNote e)
        {
            Root.Remove(e.node_id);
        }


        void IEventHandler<NodeActiveChangedNote>.Handle(NodeActiveChangedNote e)
        {
            var node = Root.Find(e.node_id);

            if (node != null)
            {
                node.UpdateActive(e.active, e.active_self);
            }
        }

        void IEventHandler<NodeUpdatedNote>.Handle(NodeUpdatedNote e)
        {
            var node = Root.Find(e.data.id);
            if (node != null)
            {
                node.Data = e.data;
            }
        }

        void IEventHandler<SceneActivedNote>.Handle(SceneActivedNote e)
        {
            Socket.Send(new GetHierarchyTreeFlatReq { scene_id = e.scene_id });
        }

        void IEventHandler<NodeMovedNote>.Handle(NodeMovedNote e)
        {
            Move(e);
        }



        void IEventHandler<SelectNodeEvent>.Handle(SelectNodeEvent e)
        {
            if (e.scene_id != SceneID) return;

            var n = Root.Find(e.node_id);

            if (n != null)
            {
                Root.ClearAllSelection();
                n.IsMultiSelected = true;
                n.IsSelected = true;
                AnchorNode = n;
                SelectNode = n.node_id;

                var parent_id = n.parent_id;

                while (parent_id.IsValid)
                {
                    var par = Root.Find(parent_id);
                    if (par == null) break;
                    par.IsExpanded = true;
                    parent_id = par.parent_id;
                }
            }
            else
            {
                SelectNode = LCID.Zero;
            }
        }

        void IEventHandler<GetHierarchyTreeFlatRes>.Handle(GetHierarchyTreeFlatRes e)
        {
            if (e.success == false) return;

            SceneID = e.scene_id;
            IsPrefab = e.is_prefab;

            Root.Children.Clear();

            var roots = EEM.BuildTree(e.items);

            foreach (var item in roots)
            {
                Root.Insert(item);
            }

            LCID node_id = LCID.Zero;

            if (EditorStateHandler.Instance.OnSceneOpened(e.scene_id, out var local_state))
            {
                node_id = local_state.selected_node;
            }

            ((IEventHandler<SelectNodeEvent>)this).Handle(new SelectNodeEvent
            {
                node_id = node_id,
                scene_id = e.scene_id
            });
        }

        #endregion

        #region Drag

        private void TreeViewItem_DragOver(object sender, DragEventArgs e)
        {
            if (sender is not TreeViewItem tvi) return;

            e.Effects = DragDropEffects.Move;
            e.Handled = true;

            var pos = GetDropPosition(e, tvi);
            TreeViewItemService.SetDropLocation(tvi, pos);
        }

        private void TreeViewItem_Drop(object sender, DragEventArgs e)
        {
            if (!(sender is TreeViewItem tvi)) return;

            var pos = TreeViewItemService.GetDropLocation(tvi);
            TreeViewItemService.SetDropLocation(tvi, DropAdornerLocation.None);

            var targetVM = tvi.DataContext as SceneHierarchyNode;
            if (targetVM == null) return;

      
            if(e.Data.GetDataPresent(typeof(List<FileHierarchyNode>)))
            {
                if (e.Data.TryGetData<List<FileHierarchyNode>>(out var data))
                {
                    var rs = data.Where(t => !t.IsDir).Select(t => t.Header);

                    if (pos == DropAdornerLocation.Before || pos == DropAdornerLocation.After)
                    {
                        EEM.HandleResDrop(rs, SceneID, targetVM.parent_id, false, targetVM.node_id, pos);
                    }
                    else
                    {
                        EEM.HandleResDrop(rs ,SceneID, targetVM.node_id, false, LCID.Zero, 0);
                    }

                    e.Handled = true;
                }
            }
            else if (e.Data.GetDataPresent(typeof(RResource)))
            {
                if (e.Data.TryGetData<RResource>(out var data))
                {
                    if (pos == DropAdornerLocation.Before || pos == DropAdornerLocation.After)
                    {
                        EEM.HandleResDrop([data], SceneID, targetVM.parent_id, false, targetVM.node_id, pos);
                    }
                    else
                    {
                        EEM.HandleResDrop([data], SceneID, targetVM.node_id, false, LCID.Zero, 0);
                    }

                    e.Handled = true;
                }
            }
            else if (e.Data.GetDataPresent(typeof(List<SceneHierarchyNode>)))
            {
                var draggedNodes = e.Data.GetData(typeof(List<SceneHierarchyNode>)) as List<SceneHierarchyNode>;
                if (draggedNodes == null || draggedNodes.Count == 0) return;

                var validNodes = new List<SceneHierarchyNode>();
                foreach (var node in draggedNodes)
                {
                    if (node == targetVM) return;
                    if (node.Find(targetVM.node_id) != null) continue;
                    validNodes.Add(node);
                }

                if (validNodes.Count > 0)
                {
                    oh.HandleDragDrop(validNodes, targetVM, pos);
                }
            }
        }

        private static DropAdornerLocation GetDropPosition(DragEventArgs e, TreeViewItem tvi)
        {
            var relativePoint = e.GetPosition(tvi);
            double height = tvi.ActualHeight;
            double threshold = height * 0.3;

            if (relativePoint.Y < threshold) return DropAdornerLocation.Before;
            if (relativePoint.Y > height - threshold) return DropAdornerLocation.After;
            return DropAdornerLocation.Inside;
        }

        private void TreeViewItem_DragLeave(object sender, DragEventArgs e)
        {
            if (sender is TreeViewItem tvi)
            {
                TreeViewItemService.SetDropLocation(tvi, DropAdornerLocation.None);
            }
        }

        private void TreeViewItem_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && determiner.IsDragMove(e))
            {
                if (sender is TreeViewItem tvi && tvi.DataContext is SceneHierarchyNode clickedNode)
                {
                    // 拖动发生时重置折叠判定
                    this.ResetPendingCollapse();

                    var draggedNodes = SelectedNodes;
                    if (draggedNodes.Count > 0)
                    {
                        DataObject data = new DataObject(typeof(List<SceneHierarchyNode>), draggedNodes);
                        DragDrop.DoDragDrop(tvi, data, DragDropEffects.Move);
                    }

                    if (!clickedNode.IsMultiSelected)
                    {
                        Root.ClearAllSelection();
                        clickedNode.IsMultiSelected = true;
                        clickedNode.IsSelected = true;
                        AnchorNode = clickedNode;
                        SelectNode = clickedNode.node_id;
                    }

                    determiner.Reset();
                }
            }
        }

        #endregion

        private void OnContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (sender is not FrameworkElement tb) return;

            if (tb.DataContext is not SceneHierarchyNode shn) return;

            if (shn.node_id == LCID.Zero && IsPrefab)
            {
                e.Handled = true;
                return;
            }

            // 右键未选中的节点时，修正为单选该节点
            if (!shn.IsMultiSelected)
            {
                Root.ClearAllSelection();
                shn.IsMultiSelected = true;
                shn.IsSelected = true;
                AnchorNode = shn;
                SelectNode = shn.node_id;
            }

            foreach (var m in EEM.MenuForeach(menu))
            {
                if (m is MenuItem mi)
                {
                    if (mi.DataContext is MenuVM nm)
                    {
                        if (nm is NodeMenuVM nmvm)
                        {
                            nmvm.SceneID = SceneID;
                        }

                        nm.Data = shn;

                        mi.CommandParameter = nm.Data;
                        mi.Command = nm.Command;
                        mi.Header = nm.Header;
                        mi.Visibility = nm.Visible;
                    }
                }
            }

            tb.ContextMenu = menu;

            menu.PlacementTarget = tb;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;

            e.Handled = true;
        }

        void IEventHandler<RecomNodeNote>.Handle(RecomNodeNote e)
        {
            if (e.scene_id != SceneID) return;

            SceneHierarchyNode node = Root.Find(e.node_id);

            if (node == null) return;

            Root.ClearAllSelection();

            node.IsMultiSelected = true;
            node.IsSelected = true;
            AnchorNode = node;
            SelectNode = node.node_id;
        }

        void IEventHandler<AllSceneClosed>.Handle(AllSceneClosed e)
        {
            Root.Children.Clear();
        }

        void IEventHandler<BeforeRunInstance>.Handle(BeforeRunInstance e)
        {
            Root.ClearAllSelection();
            SelectNode = LCID.Zero;

        }
    }
}