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
    /// FontImportDialog.xaml 的交互逻辑
    /// </summary>
    public partial class FontImportDialog : Window
    {
        // 绑定到 ItemsControl 的 Font 文件列表
        private ObservableCollection<FontItem> _fontItems = new ObservableCollection<FontItem>();

        // 默认支持的字体格式列表（若 EditorShared 中已定义可替换为 EditorShared.FONT_EXTS）
        private static readonly string[] SupportFontExts = new[] { ".ttf", ".otf", ".ttc", ".woff", ".woff2" };

        public FontImportDialog()
        {
            InitializeComponent();
            FontItemsControl.ItemsSource = _fontItems;
        }

        #region 核心校验与预留逻辑 (Verification & Preset)

        /// <summary>
        /// 【预留合法性检查函数】
        /// 检查单个 Font 文件是否合法，可在此处扩展自定义逻辑
        /// </summary>
        /// <param name="filePath">目标文件路径</param>
        /// <param name="errorMessage">不合法时的原因描述</param>
        /// <returns>是否合法</returns>
        protected virtual bool IsValidFontFile(string filePath, out string errorMessage)
        {
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                errorMessage = "文件不存在或路径无效。";
                return false;
            }

            string ext = Path.GetExtension(filePath).ToLower();

            // 若 EditorShared 里有常量可使用：EditorShared.FONT_EXTS.Contains(ext)
            if (!SupportFontExts.Contains(ext))
            {
                errorMessage = $"不支持的字体格式 '{ext}'，仅支持: {string.Join(", ", SupportFontExts)}";
                return false;
            }

            // 检查文件大小限制 (例如最大 100MB)
            try
            {
                FileInfo fileInfo = new FileInfo(filePath);
                if (fileInfo.Length > 100 * 1024 * 1024)
                {
                    errorMessage = "字体文件大小超过限制 (100MB)。";
                    return false;
                }
            }
            catch (Exception ex)
            {
                errorMessage = $"读取文件元数据失败: {ex.Message}";
                return false;
            }

            return true;
        }

        #endregion

        #region 批量添加与去重 (Batch Processing)

        /// <summary>
        /// 批量校验并添加字体文件
        /// </summary>
        public void AddFontFiles(IEnumerable<string> filePaths)
        {
            int addedCount = 0;
            List<string> errorMessages = new List<string>();

            foreach (string filePath in filePaths)
            {
                // 防止重复添加同一个文件
                if (_fontItems.Any(item => string.Equals(item.FilePath, filePath, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                // 执行合法性检查
                if (IsValidFontFile(filePath, out string error))
                {
                    FileInfo info = new FileInfo(filePath);
                    _fontItems.Add(new FontItem
                    {
                        FilePath = filePath,
                        FileName = info.Name,
                        Extension = info.Extension.TrimStart('.').ToUpper(),
                        FileSizeBytes = info.Length,
                        Index = _fontItems.Count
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
                AddFontFiles(pathsToImport);
            }
        }

        #endregion

        #region 拖拽事件逻辑 (Drag & Drop)

        private void FontContainer_DragOver(object sender, DragEventArgs e)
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

        private void FontContainer_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0)
                {
                    AddFontFiles(files);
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
                Filter = "字体文件 (*.ttf;*.otf;*.ttc;*.woff;*.woff2)|*.ttf;*.otf;*.ttc;*.woff;*.woff2|所有文件 (*.*)|*.*"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                AddFontFiles(openFileDialog.FileNames);
            }
        }

        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is FontItem item)
            {
                _fontItems.Remove(item);
                UpdateIndices();
            }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            _fontItems.Clear();
        }

        private void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            if (_fontItems.Count == 0)
            {
                MessageBox.Show("请先添加至少一个字体文件！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string[] orderedPaths = _fontItems.OrderBy(s => s.Index).Select(s => s.FilePath).ToArray();

            // 执行导入流程
            ExecuteFontImport(orderedPaths);
        }

        /// <summary>
        /// 发送字体导入任务至后台/引擎事件系统
        /// </summary>
        private void ExecuteFontImport(string[] _paths)
        {
            foreach (var path in _paths)
            {
                var ori_name = Path.GetFileNameWithoutExtension(path);

                var name = EEM.GetUniqueFilePath(CEM.ToFilePath(CONS.ResDir), ori_name,".res");

                var save_path= $"{CEM.ToFilePath(CONS.ResDir)}/{name}.res";

                EditorShared.EventBus.Publish(new ImportEvent
                {
                    job = new Core.ImportJob
                    {
                        type = 4, 
                        path = path,     
                        save_path = save_path,
                    }
                });
            }

            this.Close();
        }

        private void UpdateIndices()
        {
            for (int i = 0; i < _fontItems.Count; i++)
            {
                _fontItems[i].Index = i;
            }
        }

        #endregion
    }

    #region 数据模型类 (Data Model)

    /// <summary>
    /// Font 列表数据包装类
    /// </summary>
    public class FontItem : INotifyPropertyChanged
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