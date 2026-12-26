using LazyCat.Core;
using LazyCat.Core.Event;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Key = System.Windows.Input.Key;
using MessageBox = System.Windows.MessageBox;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// MeshImportDialog.xaml 的交互逻辑
    /// </summary>
    public partial class MeshImportDialog : Window
    {
        // 绑定到 ItemsControl 的 Mesh 文件列表
        private ObservableCollection<MeshItem> _meshItems = new ObservableCollection<MeshItem>();

        public MeshImportDialog()
        {
            InitializeComponent();
            MeshItemsControl.ItemsSource = _meshItems;
        }

        #region 核心校验与预留逻辑 (Verification & Preset)

        /// <summary>
        /// 【预留合法性检查函数】
        /// 检查单个 Mesh 文件是否合法，可在此处扩展自定义逻辑（如解析 Header, 文件大小限制, 命名规则等）
        /// </summary>
        /// <param name="filePath">目标文件路径</param>
        /// <param name="errorMessage">不合法时的原因描述</param>
        /// <returns>是否合法</returns>
        protected virtual bool IsValidMeshFile(string filePath, out string errorMessage)
        {
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                errorMessage = "文件不存在或路径无效。";
                return false;
            }

            string ext = Path.GetExtension(filePath).ToLower();
            if (!EditorShared.MESH_EXTS.Contains(ext))
            {
                errorMessage = $"不支持的文件类型 '{ext}'，仅支持: {string.Join(", ", EditorShared.MESH_EXTS)}";
                return false;
            }

            // 示例扩展检查：限制文件大小最大为 500MB
            try
            {
                FileInfo fileInfo = new FileInfo(filePath);
                if (fileInfo.Length > 500 * 1024 * 1024)
                {
                    errorMessage = "文件大小超过限制 (500MB)。";
                    return false;
                }
            }
            catch (Exception ex)
            {
                errorMessage = $"读取文件元数据失败: {ex.Message}";
                return false;
            }

            // TODO: 在此处加入项目特有的模型校验逻辑（如模型名特殊字符过滤等）

            return true;
        }

        #endregion

        #region 批量添加与去重 (Batch Processing)

        /// <summary>
        /// 批量校验并添加模型文件
        /// </summary>
        public void AddMeshFiles(IEnumerable<string> filePaths)
        {
            int addedCount = 0;
            List<string> errorMessages = new List<string>();

            foreach (string filePath in filePaths)
            {
                // 防止重复添加同一个文件
                if (_meshItems.Any(item => string.Equals(item.FilePath, filePath, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                // 执行预留的合法性检查
                if (IsValidMeshFile(filePath, out string error))
                {
                    FileInfo info = new FileInfo(filePath);
                    _meshItems.Add(new MeshItem
                    {
                        FilePath = filePath,
                        FileName = info.Name,
                        Extension = info.Extension.TrimStart('.').ToUpper(),
                        FileSizeBytes = info.Length,
                        Index = _meshItems.Count
                    });
                    addedCount++;
                }
                else
                {
                    errorMessages.Add($"[{Path.GetFileName(filePath)}]: {error}");
                }
            }

            UpdateIndices();

            // 如果有非法文件，统一给出提示
            if (errorMessages.Count > 0)
            {
                string combinedMsg = string.Join("\n", errorMessages.Take(5));
                if (errorMessages.Count > 5) combinedMsg += $"\n...等共 {errorMessages.Count} 个文件校验失败。";

                MessageBox.Show($"部分文件无法添加：\n\n{combinedMsg}", "文件合法性检查提示",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        #endregion

        #region 剪切板 Ctrl+V 逻辑 (Clipboard Integration)

        /// <summary>
        /// 监听全局快捷键 Ctrl + V
        /// </summary>
        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                HandleClipboardPaste();
                e.Handled = true;
            }
        }

        /// <summary>
        /// 处理剪切板内容（支持文件 DropList 和文本路径）
        /// </summary>
        private void HandleClipboardPaste()
        {
            List<string> pathsToImport = new List<string>();

            // 1. 处理复制的文件/文件夹
            if (Clipboard.ContainsFileDropList())
            {
                var fileList = Clipboard.GetFileDropList();
                foreach (string path in fileList)
                {
                    if (File.Exists(path))
                    {
                        pathsToImport.Add(path);
                    }
                }
            }
            // 2. 处理复制的路径文本
            else if (Clipboard.ContainsText())
            {
                string text = Clipboard.GetText();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    // 按行分割，并去掉两端引号
                    string[] rawLines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string line in rawLines)
                    {
                        string cleanPath = line.Trim().Trim('"');
                        if (File.Exists(cleanPath))
                        {
                            pathsToImport.Add(cleanPath);
                        }
                    }
                }
            }

            if (pathsToImport.Count > 0)
            {
                AddMeshFiles(pathsToImport);
            }
        }

        #endregion

        #region 拖拽事件逻辑 (Drag & Drop)

        private void MeshContainer_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void MeshContainer_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0)
                {
                    AddMeshFiles(files);
                }
            }
        }

        #endregion

        #region 按钮事件 (Button Handlers)

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "3D 网格文件 (*.fbx;*.obj;*.glb)|*.fbx;*.obj;*.glb|所有文件 (*.*)|*.*"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                AddMeshFiles(openFileDialog.FileNames);
            }
        }

        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is MeshItem item)
            {
                _meshItems.Remove(item);
                UpdateIndices();
            }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            _meshItems.Clear();
        }

        private void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            if (_meshItems.Count == 0)
            {
                MessageBox.Show("请先添加至少一个模型文件！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string[] orderedPaths = _meshItems.OrderBy(s => s.Index).Select(s => s.FilePath).ToArray();

            // 执行导入流程
            ExecuteMeshImport(orderedPaths);
        }

        /// <summary>
        /// 发送模型导入任务至后台/引擎事件系统
        /// </summary>
        private void ExecuteMeshImport(string[] _paths)
        {
            foreach(var path in _paths)
            {
                var ori_name = Path.GetFileNameWithoutExtension(path);

                var dir = CEM.GetUniqueDirectoryPath(CEM.ToFilePath(CONS.ResDir), ori_name);

                EditorShared.EventBus.Publish(new ImportEvent
                {
                    job = new Core.ImportJob
                    {
                        type = 3,
                        path = path,
                        save_path = dir,
                        //mesh_optimize_target_error = 0.0003f
                    }
                });
            }

            this.Close();
        }

        private void UpdateIndices()
        {
            for (int i = 0; i < _meshItems.Count; i++)
            {
                _meshItems[i].Index = i;
            }
        }

        #endregion
    }

    #region 数据模型类 (Data Model)

    /// <summary>
    /// Mesh 列表数据包装类
    /// </summary>
    public class MeshItem : INotifyPropertyChanged
    {
        private int _index;

        public string FilePath { get; set; }
        public string FileName { get; set; }
        public string Extension { get; set; }
        public long FileSizeBytes { get; set; }

        public string FormatExtension => Extension;

        public string FileSizeText
        {
            get
            {
                double kb = FileSizeBytes / 1024.0;
                if (kb < 1024) return $"{kb:F1} KB";
                return $"{kb / 1024.0:F2} MB";
            }
        }

        public int Index
        {
            get => _index;
            set
            {
                if (_index != value)
                {
                    _index = value;
                    OnPropertyChanged(nameof(Index));
                    OnPropertyChanged(nameof(IndexText));
                }
            }
        }

        public string IndexText => $"# {Index + 1}";

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    #endregion
}