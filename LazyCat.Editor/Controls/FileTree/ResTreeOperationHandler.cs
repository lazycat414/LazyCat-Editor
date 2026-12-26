using LazyCat.Core;
using LazyCat.Shared;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Xml;
using TreeView = System.Windows.Controls.TreeView;

namespace LazyCat.Editor.Controls.FileTree
{
    internal class ResTreeOperationHandler : CommonOperationHandler
    {
        private readonly FileTreeControl _control;
        private List<FileHierarchyNode> _copySources = new();
        private List<FileHierarchyNode> _moveSources = new();

        public ResTreeOperationHandler(FileTreeControl control = null)
        {
            _control = control;
        }

        /// <summary>
        /// 获取当前选中的节点列表（优先获取多选，兜底原生单选）
        /// </summary>
        private List<FileHierarchyNode> GetSelectedList(object sender)
        {
            if (_control != null)
            {
                var list = _control.SelectedNodes;
                if (list != null && list.Count > 0)
                {
                    return list;
                }
            }

            if (sender is TreeView tv && tv.SelectedValue is FileHierarchyNode fn)
            {
                return [fn];
            }

            return [];
        }

        /// <summary>
        /// 过滤选中的节点，剔除所有属于其它选中文件夹的子孙项，只保留最顶层的根节点
        /// </summary>
        private static List<FileHierarchyNode> GetTopLevelRoots(IEnumerable<FileHierarchyNode> selectedNodes)
        {
            var selectedList = selectedNodes.Where(n => n != null).ToList();
            if (selectedList.Count <= 1) return selectedList;

            var descendantNodes = new HashSet<FileHierarchyNode>();
            var stack = new Stack<FileHierarchyNode>();

            foreach (var node in selectedList)
            {
                if (descendantNodes.Contains(node)) continue;

                if (node.Children != null)
                {
                    foreach (var child in node.Children)
                    {
                        if (child != null) stack.Push(child);
                    }
                }

                while (stack.Count > 0)
                {
                    var curr = stack.Pop();
                    if (descendantNodes.Add(curr))
                    {
                        if (curr.Children != null)
                        {
                            foreach (var c in curr.Children)
                            {
                                if (c != null) stack.Push(c);
                            }
                        }
                    }
                }
            }

            return selectedList.Where(n => !descendantNodes.Contains(n)).ToList();
        }

        // --- 1. 复制与粘贴逻辑 (Ctrl + C / Ctrl + V) ---

        protected override void OnBeginCopy(object sender, KeyEventArgs e)
        {
            var selected = GetSelectedList(sender);

            if (selected.Count > 0)
            {
                _copySources = GetTopLevelRoots(selected);
                _moveSources.Clear();

                // 将选中项中所有非文件夹的资源 URL 复制到系统剪贴板（按换行分隔）
                var urls = _copySources
                    .Where(fn => !fn.IsDir && !string.IsNullOrEmpty(fn.Header.rdata))
                    .Select(fn => fn.Header.rdata)
                    .ToList();

                if (urls.Count > 0)
                {
                    Clipboard.SetText(string.Join(System.Environment.NewLine, urls));
                    GlobalLogger.Info($"Copy res urls success. Count: {urls.Count}");
                }

                e.Handled = true;
            }
        }

        static string GetPath(object sender)
        {
            string to_dir = CEM.ToFilePath(CONS.ResDir);

            if (sender is TreeView tv)
            {
                if (tv.SelectedValue is FileHierarchyNode copy_to)
                {
                    to_dir = copy_to.IsDir ? copy_to.DirectoryInfo.FullName : copy_to.FileInfo.Directory.FullName;
                }
            }

            return to_dir;
        }

   

        private static string NormalizePath(string path)
        {
            string fullPath = Path.GetFullPath(path);
            string root = Path.GetPathRoot(fullPath);
            if (!string.IsNullOrEmpty(root) && fullPath.Length > root.Length)
            {
                fullPath = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            return fullPath;
        }

        protected override void OnEndCopy(object sender, KeyEventArgs e)
        {
            // 1. 处理树内部节点复制
            if (sender is TreeView tv && tv.SelectedValue is FileHierarchyNode copy_to)
            {
                if (_copySources != null && _copySources.Count > 0)
                {
                    var to_dir = NormalizePath(
                        copy_to.IsDir ? copy_to.DirectoryInfo.FullName : copy_to.FileInfo.Directory.FullName);

                    // 记录本批次已分配的路径，防止引擎线程尚未落地文件时产生重名冲突
                    var reservedDirPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var source in _copySources)
                    {
                        if (source.IsDir)
                        {
                            string from = NormalizePath(source.DirectoryInfo.FullName);
                            bool isSameFolder = string.Equals(from, to_dir, StringComparison.OrdinalIgnoreCase);

                            string targetParent;
                            if (isSameFolder)
                            {
                                // 选中自己复制自己（Ctrl+C -> Ctrl+V）：复制到同级父目录下生成副本
                                // 但如果 copy_to 是该文件夹里的文件，或源目录是根目录（Parent == null），则不允许复制
                                if (!copy_to.IsDir || source.DirectoryInfo.Parent == null)
                                {
                                    GlobalLogger.Error("cannot copy a folder into itself", 888);
                                    continue;
                                }
                                targetParent = NormalizePath(source.DirectoryInfo.Parent.FullName);
                            }
                            else
                            {
                                // 目标目录是源目录的子目录
                                if (CEM.IsSubDirectoryOf(from,to_dir))
                                {
                                    GlobalLogger.Error("cannot copy a folder into itself", 888);
                                    continue;
                                }
                                targetParent = to_dir;
                            }

                            string to = CEM.GetUniqueDirectoryPath(targetParent, source.DirectoryInfo.Name, reservedDirPaths);

                            SharedCom.RunOnEngineThread(() =>
                            {
                                IAssetManager.Instance.CopyFolder(from, to);
                            });
                        }
                        else
                        {
                            var uniqueFileName = EEM.GetUniqueFilePath(new FileInfo(Path.Combine(to_dir, source.Name)));

                            string from = source.FileInfo.FullName;
                            string to = Path.Combine(to_dir, uniqueFileName);

                            SharedCom.RunOnEngineThread(() =>
                            {
                                IAssetManager.Instance.CopyResource(from, to);
                            });
                        }
                    }

                    _copySources.Clear();
                    e.Handled = true;
                    return;
                }
            }
        }

        // --- 2. 剪切与移动逻辑 (Ctrl + X / Ctrl + V 与拖拽移动) ---

        protected override void OnBeginMove(object sender, KeyEventArgs e)
        {
            var selected = GetSelectedList(sender);

            if (selected.Count > 0)
            {
                HandleBeginMove(selected);
                e.Handled = true;
            }
        }

        public void HandleBeginMove(FileHierarchyNode fn)
        {
            if (fn != null)
            {
                HandleBeginMove([fn]);
            }
        }

        public void HandleBeginMove(IEnumerable<FileHierarchyNode> fns)
        {
            _moveSources = GetTopLevelRoots(fns);
            _copySources.Clear();
        }

        public void HandleEndMove(FileHierarchyNode move_to)
        {
            if (move_to == null || _moveSources == null || _moveSources.Count == 0) return;

            var to_dir = move_to.IsDir ? move_to.DirectoryInfo.FullName : move_to.FileInfo.DirectoryName;

            foreach (var source in _moveSources)
            {
                if (source == move_to) continue;

                if (source.IsDir)
                {
                    if (CEM.IsSubDirectoryOf(source.FullName, to_dir))
                    {
                        GlobalLogger.Error("cannot move a folder into itself", 888);
                        continue;
                    }

                    IAssetManager.Instance.MoveFolder(source.DirectoryInfo.FullName, Path.Combine(to_dir, source.Name), false);
                }
                else
                {
                    IAssetManager.Instance.MoveResource(source.FileInfo.FullName, Path.Combine(to_dir, source.Name));
                }
            }

            _moveSources.Clear();
        }

        protected override void OnEndMove(object sender, KeyEventArgs e)
        {
            if (sender is TreeView tv && tv.SelectedValue is FileHierarchyNode move_to)
            {
                if (_moveSources.Count > 0)
                {
                    HandleEndMove(move_to);
                    e.Handled = true;
                }
            }
        }

        // --- 3. 重命名逻辑 (F2) ---

        protected override void OnReName(object sender, KeyEventArgs e)
        {
            if (sender is TreeView tv && tv.SelectedValue is FileHierarchyNode fn)
            {
                var new_name = EEM.ReNameRes(fn);

                e.Handled = true;
            }
        }

        // --- 4. 批量删除逻辑 (Delete) ---

        protected override void OnDelete(object sender, KeyEventArgs e)
        {
            var selected = GetSelectedList(sender);

            if (selected.Count > 0)
            {
                if (!EEM.DeleteWarn())
                {
                    e.Handled = true;
                    return;
                }

                var targets = GetTopLevelRoots(selected);

                foreach (var fn in targets)
                {
                    EEM.DeleteRes(fn);
                }

                e.Handled = true;
            }
        }
    }
}
