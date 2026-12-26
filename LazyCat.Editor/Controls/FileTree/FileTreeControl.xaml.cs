using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using LazyCat.Editor.Controls.FileTree;
using LazyCat.Services;

using LazyCat.Services.Reqs;
using LazyCat.Shared;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using MenuItem = System.Windows.Controls.MenuItem;

namespace LazyCat.Editor.Controls
{
    public partial class FileTreeControl : UserControl, 
        IHierarchicalSelectableControl<FileHierarchyNode>,
        IEventHandler<FileTreeChangedEvent>,
        IEventHandler<NewResNote>,
        IEventHandler<ResRenamedEvent>,
        IEventHandler<TagUpdatedNote>,
        IEventHandler<ExpandEvent>,
        IEventHandler<EngineInited>
    {
        private string _currentFilterText = string.Empty;
        private string PLACEHOLDER_TEXT => T(LangKey.Editor_FileTreeControl_Filter); 
        private CancellationTokenSource _filterCts;

        readonly ContextMenu menu;
        public FileHierarchyNode Root { get; private set; }
        readonly ResTreeOperationHandler oh;
        readonly ClickDeterminer determiner = new();

        private bool _isLoaded = false;

        // --- 多选状态辅助 ---
        public FileHierarchyNode AnchorNode { get; set; }
        public bool PendingCollapse { get; set; }
        public FileHierarchyNode PendingCollapseNode { get; set; }

        // 一行直接调用扩展方法
        public List<FileHierarchyNode> SelectedNodes => Root?.GetSelectedNodes() ?? [];

        public FileTreeControl()
        {
            oh = new ResTreeOperationHandler(this);
            menu = EEM.CreateMenu(FileMenuVM.Create());
            InitializeComponent();
            Loaded += FileTreeControl_Loaded;

            Tree.SelectedItemChanged += Tree_SelectedItemChanged;

            EditorShared.EventBus.Reg(this);
        }

        private void Tree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is FileHierarchyNode node)
            {
                UpdateActiveNode(node);
            }
        }

        private void UpdateActiveNode(FileHierarchyNode node)
        {
            if (node == null)
            {
                ResPath.Text = string.Empty;
                return;
            }

            if (!(node.Header.type == ResourceType.CSharpScript || node.Header.type == ResourceType.Unknown))
            {
                Socket.Send(new GetResDataReq { rid = node.Header.rid, mode = 0, slot = 0 });
            }

            if (!node.IsDir && node.FileInfo?.Extension == ".res")
            {
                ResPath.Text = CEM.ToResPath(node.FileInfo.FullName);
            }
            else
            {
                ResPath.Text = string.Empty;
            }
        }

        private async void FileTreeControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (_isLoaded) return;
            _isLoaded = true;

            Root = new FileHierarchyNode { DirectoryInfo = new DirectoryInfo(CEM.ToFilePath(CONS.ResDir)), IsDir = true, Name = "Project" };
            await FillNodeAsync(Root);
            Tree.ItemsSource = Root.Children;

            foreach (var t in oh.Events) Tree.PreviewKeyDown += t;
        }

        private async void TreeView_Expanded(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource is TreeViewItem item)
            {
                if (item.DataContext is FileHierarchyNode node)
                {
                    await FillNodeAsync(node);

                    if (node.IsDir)
                        FileWatcher.Instance.Scan(node.DirectoryInfo.FullName);
                }
            }
        }

        private async Task FillNodeAsync(FileHierarchyNode node, CancellationToken token = default)
        {
            if (node.IsDir == false) return;

            bool isPlaceholder = node.Children.Count == 1 && node.Children[0] == null;
            bool isEmpty = node.Children.Count == 0;
            if (!isPlaceholder && !isEmpty) return;

            var (dirs, files) = await Task.Run(() =>
            {
                var dirNodes = new List<FileHierarchyNode>();
                var fileNodes = new List<FileHierarchyNode>();

                if (!node.DirectoryInfo.Exists) return (dirNodes, fileNodes);

                foreach (var f in node.DirectoryInfo.GetDirectories())
                {
                    if (token.IsCancellationRequested) return (dirNodes, fileNodes);

                    var n = new FileHierarchyNode()
                    {
                        DirectoryInfo = f,
                        Name = f.Name,
                        IsDir = true
                    };
                    n.Children.Add(null);
                    dirNodes.Add(n);
                }

                foreach (var f in node.DirectoryInfo.GetFiles(EditorShared.RES_EXTS))
                {
                    if (token.IsCancellationRequested) return (dirNodes, fileNodes);

                    var n = f.ToFileHierarchyNode();
                    if (n != null) fileNodes.Add(n);
                }

                return (dirNodes, fileNodes);

            }, token);

            if (token.IsCancellationRequested) return;

            node.Children.Clear();
            foreach (var d in dirs) node.Children.Add(d);
            foreach (var f in files) node.Children.Add(f);
        }

        #region Filter Logic (筛选逻辑)

        private async void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (SearchTextBox.Text == PLACEHOLDER_TEXT) return;

            _currentFilterText = SearchTextBox.Text;
            await ApplyFilterAsync(_currentFilterText);
        }

        private void SearchTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (SearchTextBox.Text == PLACEHOLDER_TEXT)
            {
                SearchTextBox.Text = string.Empty;
                SearchTextBox.Foreground = System.Windows.Media.Brushes.White;
            }
        }

        private async void SearchTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(SearchTextBox.Text))
            {
                SearchTextBox.Text = PLACEHOLDER_TEXT;
                SearchTextBox.Foreground = System.Windows.Media.Brushes.Gray;
                _currentFilterText = string.Empty;
                await ApplyFilterAsync(string.Empty);
            }
        }

        private async void FilterButton_Click(object sender, RoutedEventArgs e)
        {
            await ApplyFilterAsync(_currentFilterText);
        }

        private HashSet<ResourceType> GetSelectedTypes()
        {
            var types = new HashSet<ResourceType>();
            if (BtnPrefab != null && BtnPrefab.IsChecked == true) types.Add(ResourceType.Prefab);
            if (BtnMaterial != null && BtnMaterial.IsChecked == true) types.Add(ResourceType.Material);
            if (BtnTexture != null && BtnTexture.IsChecked == true)
            {
                types.Add(ResourceType.Texture2D);
                types.Add(ResourceType.Texture2DArray);
                types.Add(ResourceType.Texture3D);
            }
            if (BtnMesh != null && BtnMesh.IsChecked == true) types.Add(ResourceType.Mesh);
            return types;
        }

        private async Task ApplyFilterAsync(string filterText)
        {
            if (Root == null) return;

            _filterCts?.Cancel();
            _filterCts = new CancellationTokenSource();
            var token = _filterCts.Token;

            try
            {
                await Task.Delay(150, token);

                var types = GetSelectedTypes();

                foreach (var node in Root.Children.ToList())
                {
                    if (node != null)
                    {
                        await FilterNodeAsync(node, filterText, types, token);
                    }
                }
            }
            catch (TaskCanceledException)
            {
            }
        }

        private async Task<bool> FilterNodeAsync(FileHierarchyNode node, string filterText, HashSet<ResourceType> types, CancellationToken token)
        {
            if (token.IsCancellationRequested) return false;

            bool hasTextFilter = !string.IsNullOrWhiteSpace(filterText) && filterText != PLACEHOLDER_TEXT;
            bool hasTypeFilter = types != null && types.Count > 0;

            if (!hasTextFilter && !hasTypeFilter)
            {
                node.IsVisible = true;
                var childList = node.Children.ToList();
                foreach (var child in childList)
                {
                    if (child != null)
                    {
                        await FilterNodeAsync(child, filterText, types, token);
                    }
                }
                return true;
            }

            if (node.IsDir && (node.Children.Count == 0 || (node.Children.Count == 1 && node.Children[0] == null)))
            {
                await FillNodeAsync(node, token);
            }

            if (token.IsCancellationRequested) return false;

            bool matchesSelf = true;

            if (hasTextFilter)
            {
                matchesSelf = node.FullName.Contains(filterText, StringComparison.OrdinalIgnoreCase) || (!node.IsDir && node.Header.HasTag(filterText));
            }

            if (hasTypeFilter)
            {
                if (node.IsDir)
                {
                    matchesSelf = false;
                }
                else
                {
                    matchesSelf = matchesSelf && types.Contains(node.Header.type);
                }
            }

            bool anyChildVisible = false;

            var childrenToProcess = node.Children.Where(c => c != null).ToList();
            foreach (var child in childrenToProcess)
            {
                if (token.IsCancellationRequested) return false;

                if (await FilterNodeAsync(child, filterText, types, token))
                {
                    anyChildVisible = true;
                }
            }

            bool finalVisible = matchesSelf || anyChildVisible;
            node.IsVisible = finalVisible;

            if (anyChildVisible)
            {
                node.IsExpanded = true;
            }

            return finalVisible;
        }

        #endregion

        #region 多选与范围选择逻辑 (完全调用扩展方法)

        private void TreeViewItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var clickedTreeViewItem = FindParentTreeViewItem(e.OriginalSource as DependencyObject);
            if (clickedTreeViewItem != sender) return;

            if (e.OriginalSource is DependencyObject depObj && IsClickOnExpander(depObj)) return;

            if (sender is not TreeViewItem tvi || tvi.DataContext is not FileHierarchyNode clickedNode) return;

            determiner.OnMouseDown(e);

            if (e.ClickCount == 2)
            {
                HandleDoubleClick(clickedNode);
                e.Handled = true;
                return;
            }

            e.Handled = true;

            tvi.Focus();

            this.OnButtonDown(clickedNode);

            UpdateActiveNode(clickedNode);
        }

        private void TreeViewItem_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            determiner.Reset();

            var clickedTreeViewItem = FindParentTreeViewItem(e.OriginalSource as DependencyObject);
            if (clickedTreeViewItem != sender) return;

            this.OnButtonUp();

            if (AnchorNode != null)
            {
                UpdateActiveNode(AnchorNode);
            }
        }


        private void HandleDoubleClick(FileHierarchyNode node)
        {
            if (node.Header.type == ResourceType.Prefab || node.Header.type == ResourceType.Scene)
            {
                if (EditorShared.Mode == 0)
                {
                    //SharedCom.CMD(new SceneCMD { mode = 4, scene_id = node.Header.rid, active = true });
                    EEM.LocalRPC(new SceneReq { mode = 4, scene_id = node.Header.rid, active = true });
                }
               
            }
            else if(node.Header.type==ResourceType.Animation)
            {
                EditorShared.EventBus.Publish(new OpenAnimationEvent { res = node.Header });
            }
            else if (node.Header.type == ResourceType.CSharpScript)
            {
                var psi = new ProcessStartInfo
                {
                    FileName = node.FileInfo.FullName,
                    UseShellExecute = true
                };

                try
                {
                    Process.Start(psi);
                }
                catch
                {
                    try
                    {
                        var psi2 = new ProcessStartInfo
                        {
                            FileName = node.FileInfo.FullName,
                            Verb = "openas",
                            UseShellExecute = true
                        };
                        Process.Start(psi2);
                    }
                    catch (Exception ex2)
                    {
                        GlobalLogger.Error(ex2, 5656);
                    }
                }
            }

        }

        private static TreeViewItem FindParentTreeViewItem(DependencyObject child)
        {
            DependencyObject current = child;
            while (current != null)
            {
                if (current is TreeViewItem tvi) return tvi;
                current = System.Windows.Media.VisualTreeHelper.GetParent(current);
            }
            return null;
        }

        private static bool IsClickOnExpander(DependencyObject current)
        {
            while (current != null)
            {
                if (current is System.Windows.Controls.Primitives.ToggleButton) return true;
                current = System.Windows.Media.VisualTreeHelper.GetParent(current);
            }
            return false;
        }

        #endregion

        #region Drag & Drop

        private void TreeViewItem_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && determiner.IsDragMove(e))
            {
                if (sender is TreeViewItem tvi && tvi.DataContext is FileHierarchyNode clickedNode)
                {
                    this.ResetPendingCollapse();

                    var selected = SelectedNodes;
                    if (!selected.Contains(clickedNode))
                    {
                        Root.ClearAllSelection();
                        clickedNode.IsMultiSelected = true;
                        clickedNode.IsSelected = true;
                        selected = [clickedNode];
                    }

                    oh.HandleBeginMove(selected);

                    DataObject data = new DataObject();
                    data.SetData(typeof(List<FileHierarchyNode>), selected);

                    if (!clickedNode.IsDir)
                    {
                        data.SetData(typeof(RResource), clickedNode.Header);
                    }

                    DragDrop.DoDragDrop(tvi, data, DragDropEffects.Move | DragDropEffects.Copy);
                    determiner.Reset();
                }
            }
        }

        private void TreeViewItem_Drop(object sender, DragEventArgs e)
        {
            if (sender is TreeViewItem tvi && tvi.DataContext is FileHierarchyNode moveTo)
            {
                oh.HandleEndMove(moveTo);
                e.Handled = true;
            }
        }

        #endregion

        private void OnContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            var tb = sender as FrameworkElement;
            if (tb == null) return;

            // 关键：右键节点时 fn 是具体节点；右键空白区时 sender 是 TreeView，fn 自然是 null
            var fn = tb.DataContext as FileHierarchyNode;

            if (fn != null)
            {
                // 1. 右键文件/文件夹节点：若未在多选集中，修正为单选
                if (!fn.IsMultiSelected)
                {
                    Root?.ClearAllSelection();
                    fn.IsMultiSelected = true;
                    fn.IsSelected = true;
                    AnchorNode = fn;
                    UpdateActiveNode(fn);
                }
            }
            else
            {
                // 2. 右键空白区域：清空所有选择，将路径清空
                Root?.ClearAllSelection();
                UpdateActiveNode(null);
            }

            // 无论 fn 是节点还是 null，都通知菜单（FileMenuVM 会在 Data 为 null 时展示空白区根菜单）
            foreach (var m in EEM.MenuForeach(menu))
            {
                if (m is MenuItem mi && mi.DataContext is FileMenuVM nm)
                {
                    nm.Data = fn;
                    mi.CommandParameter = nm.Data;
                    mi.Command = nm.Command;
                    mi.Header = nm.Header;
                    mi.Visibility = nm.Visible;
                }
            }

            tb.ContextMenu = menu;
            menu.PlacementTarget = tb;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
            e.Handled = true;
        }

        async void IEventHandler<FileTreeChangedEvent>.Handle(FileTreeChangedEvent e)
        {
            await Dispatcher.InvokeAsync(async () =>
            {
                var targetNode = Root.FindNodeByPath(e.ParentPath);

                if (targetNode != null)
                {
                    targetNode.SyncChildren();

                    if (!string.IsNullOrWhiteSpace(_currentFilterText))
                    {
                        await ApplyFilterAsync(_currentFilterText);
                    }
                }
            });
        }

        const int DELAY = 500;

        void IEventHandler<NewResNote>.Handle(NewResNote e)
        {
            Task.Run(async () =>
            {
                await Task.Delay(DELAY);

                Dispatcher.Invoke(() =>
                {
                    var n = Root.Find(e.rid);
                    if (n != null)
                    {
                        Root.ClearAllSelection();
                        n.IsMultiSelected = true;
                        n.IsSelected = true;
                        AnchorNode = n;
                        UpdateActiveNode(n);
                    }
                });
            });
        }

        void IEventHandler<ResRenamedEvent>.Handle(ResRenamedEvent e)
        {
            Task.Run(async () =>
            {
                await Task.Delay(DELAY);

                Dispatcher.Invoke(() =>
                {
                    var n = Root.Find(e.new_name);
                    if (n != null)
                    {
                        Root.ClearAllSelection();
                        n.IsMultiSelected = true;
                        n.IsSelected = true;
                        AnchorNode = n;
                        UpdateActiveNode(n);
                    }
                });
            });
        }

        void IEventHandler<TagUpdatedNote>.Handle(TagUpdatedNote e)
        {
            Dispatcher.Invoke(() =>
            {
                var n = Root.Find(e.rid);
                if (n != null)
                {
                    n.Header = e.record;
                }
            });
        }

        void IEventHandler<ExpandEvent>.Handle(ExpandEvent e)
        {
            EEM.Expand(Tree, e.n);
        }

        void IEventHandler<EngineInited>.Handle(EngineInited e)
        {
            if (e.engine_instance_id != SharedCom.EngineInstanceID) return;

            FileWatcher.Instance.Scan(CEM.ToFilePath(CONS.ResDir));
        }

        private void Button_Retract(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton tb)
            {
                if(!tb.IsChecked.HasValue)
                {
                    tb.IsChecked = false;
                }

                Root.UpdateExpanded(tb.IsChecked.Value);
            }
        }
    }
}