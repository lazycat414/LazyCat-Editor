using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Editor.ViewModel;
using System.Collections.ObjectModel;
using System.IO;

namespace LazyCat.Editor.Controls
{

    public class FileHierarchyNode : ViewModelBase , IRTNode, IHierarchicalSelectable<FileHierarchyNode>
    {
        public FileHierarchyNode()
        {
            Children.CollectionChanged += Children_CollectionChanged;
        }

        static void Children_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(EditorShared.last_new_res_name)) return;

            if(e.NewItems?.Count>0)
            {
                foreach(var item in e.NewItems)
                {
                    if(item is FileHierarchyNode n)
                    {
                        if(n.Name==EditorShared.last_new_res_name)
                        {
                            n.IsNewCreated = true;
                            EditorShared.last_new_res_name = null;
                        }
                    }
                }
            }
        }

        public string Name { get; set; }

        public string FullName => IsDir ? DirectoryInfo.FullName : FileInfo.FullName;

        public RResource Header { get; set; }

        public FileInfo FileInfo { get; set; }

        public DirectoryInfo DirectoryInfo { get; set; }

        public bool IsNewCreated { get; set; }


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

        private bool _isExpanded;
        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                _isExpanded = value;
                OnPropertyChanged(nameof(IsExpanded));
            }
        }

        public bool IsDir { get; set; }


        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }

        private bool _isMultiSelected;
        /// <summary>
        /// 是否处于多选集合中
        /// </summary>
        public bool IsMultiSelected
        {
            get => _isMultiSelected;
            set
            {
                _isMultiSelected = value;
                OnPropertyChanged(nameof(IsMultiSelected));
            }
        }

        // 显式实现接口中的 Children，注意此处过滤 null 项以适配文件夹懒加载的 dummy 节点
        IReadOnlyList<FileHierarchyNode> IHierarchicalSelectable<FileHierarchyNode>.Children => Children;

        public DirectoryInfo GetDirectoryInfo() => IsDir ? DirectoryInfo : FileInfo.Directory;

        // 保持只读属性，并在构造时进行初始化
        public ObservableCollection<FileHierarchyNode> Children { get; private set; } = [];

        ResourceType IRTNode.RT => Header.type;

        /// <summary>
        /// 根据【绝对路径】（无论是文件夹还是文件）在树中递归查找匹配的节点
        /// </summary>
        public FileHierarchyNode FindNodeByPath(string targetPath)
        {
            string currentPath = IsDir ? DirectoryInfo?.FullName : FileInfo?.FullName;
            if (string.IsNullOrEmpty(currentPath)) return null;

            // 统一路径格式进行比对
            if (string.Equals(Path.GetFullPath(currentPath), Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase))
            {
                return this;
            }

            if (IsDir)
            {
                foreach (var child in Children)
                {
                    if (child == null) continue;

                    var found = child.FindNodeByPath(targetPath);
                    if (found != null) return found;
                }
            }

            return null;
        }

        /// <summary>
        /// 【核心优化】使当前节点下的子列表与磁盘真实状态保持增量同步
        /// </summary>
        public void SyncChildren()
        {
            if (!IsDir || DirectoryInfo == null) return;

            // 性能优化：如果该节点未曾展开（只包含延迟加载的 dummy 占位符 null），则无需刷新。
            // 待用户点击展开时，触发 TreeView_Expanded 才会真正加载，避免后台频繁读盘。
            if (Children.Count == 1 && Children[0] == null)
                return;

            try
            {
                DirectoryInfo.Refresh(); // 刷新本地文件系统缓存

                // 1. 获取当前磁盘中真实的子目录和 .res 文件（若目录已不存在则返回空字典）
                var actualDirs = DirectoryInfo.Exists
                    ? DirectoryInfo.GetDirectories().ToDictionary(d => d.FullName, StringComparer.OrdinalIgnoreCase)
                    : [];

                var actualFiles = DirectoryInfo.Exists
                    ? DirectoryInfo.GetFiles(EditorShared.RES_EXTS).ToDictionary(f => f.FullName, StringComparer.OrdinalIgnoreCase)
                    : [];

                // 2. 清除已经在磁盘上被删除的树节点
                for (int i = Children.Count - 1; i >= 0; i--)
                {
                    var child = Children[i];
                    if (child == null) continue;

                    if (child.IsDir)
                    {
                        if (!actualDirs.ContainsKey(child.DirectoryInfo.FullName))
                        {
                            Children.RemoveAt(i);
                        }
                    }
                    else
                    {
                        if (!actualFiles.ContainsKey(child.FileInfo.FullName))
                        {
                            Children.RemoveAt(i);
                        }
                    }
                }

                // 3. 补齐新发现的子目录
                foreach (var dir in actualDirs.Values)
                {
                    bool alreadyExists = Children.Any(c => c != null && c.IsDir && string.Equals(c.DirectoryInfo.FullName, dir.FullName, StringComparison.OrdinalIgnoreCase));
                    if (!alreadyExists)
                    {
                        var n = new FileHierarchyNode
                        {
                            DirectoryInfo = dir,
                            Name = dir.Name,
                            IsDir = true
                        };
                        n.Children.Add(null); // 添加延迟展开的占位符
                        InsertInOrder(n);
                    }
                }

                // 4. 补齐新发现的资源文件 (.res)
                foreach (var file in actualFiles.Values)
                {
                    bool alreadyExists = Children.Any(c => c != null && !c.IsDir && string.Equals(c.FileInfo.FullName, file.FullName, StringComparison.OrdinalIgnoreCase));

                    if (!alreadyExists)
                    {
                        var n = file.ToFileHierarchyNode();

                        if (n != null)
                            InsertInOrder(n);
                    }
                }
            }
            catch (Exception ex)
            {
                GlobalLogger.Error(ex, 0);
            }
        }

        /// <summary>
        /// 辅助方法：保证目录在前，文件在后，同类型按名称字典序升序插入
        /// </summary>
        private void InsertInOrder(FileHierarchyNode node)
        {
            int index = 0;
            for (; index < Children.Count; index++)
            {
                var existing = Children[index];
                if (existing == null) continue;

                // 文件夹强制排在文件前面
                if (node.IsDir && !existing.IsDir)
                {
                    break;
                }
                if (!node.IsDir && existing.IsDir)
                {
                    continue;
                }

                // 同类型下字母排序
                if (string.Compare(node.Name, existing.Name, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    break;
                }
            }
            Children.Insert(index, node);
        }

        static FileHierarchyNode _Find(FileHierarchyNode curr, Predicate<FileHierarchyNode> p)
        {
            if (p(curr)) return curr;

            foreach (var c in curr.Children)
            {
                if (c == null) continue;

                var r = _Find(c, p);

                if (r != null) return r;
            }

            return null;
        }

        public List<FileHierarchyNode> GetPath(FileHierarchyNode p)
        {
            List<FileHierarchyNode> l = [];

            if (_GetPath(l, p))
            {
                l.Reverse();
                return l;
            }

            return null;
        }

        public void UpdateExpanded(bool v)
        {
            if (IsDir) IsExpanded = v;

            foreach (var c in Children)
            {
                c?.UpdateExpanded(v);
            }
        }

        bool _GetPath(List<FileHierarchyNode> l, FileHierarchyNode p)
        {
            if (this == p)
            {
                l.Add(this);
                return true;
            }

            foreach (var c in Children)
            {
                if (c == null) continue;

                if (c._GetPath(l, p) == true)
                {
                    // 递归命中后把当前层节点入列（目标 p 由最深层负责添加），否则祖先路径全部丢失
                    l.Add(this);
                    return true;
                }
            }

            return false;
        }

        public FileHierarchyNode Find(FileHierarchyNode n) => _Find(this, t => t == n);

        public FileHierarchyNode Find(LCID id) => _Find(this, t => t.Header.ID == id);

        public FileHierarchyNode Find(string name)=> _Find(this, t => name== t.Name|| name == Path.GetFileNameWithoutExtension(t.Name));
    }

}
