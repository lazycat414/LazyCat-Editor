using LazyCat.Core;
using LazyCat.Core.Event;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Key = System.Windows.Input.Key;
using MessageBox = System.Windows.MessageBox;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// TextureArrayComposerWindow.xaml 的交互逻辑
    /// </summary>
    public partial class TextureArrayComposerWindow : Window
    {
        // 绑定到 ItemsControl 的切片列表（支持通知更新）
        private ObservableCollection<TextureSlice> _slices = new ObservableCollection<TextureSlice>();

        public TextureArrayComposerWindow()
        {
            InitializeComponent();
            SlicesItemsControl.ItemsSource = _slices;
        }

        /// <summary>
        /// 点击添加按钮（支持多选）
        /// </summary>
        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Multiselect = true;
            openFileDialog.Filter = "图片文件 (*.png;*.jpg;*.bmp)|*.png;*.jpg;*.bmp";

            if (openFileDialog.ShowDialog() == true)
            {
                AddImages(openFileDialog.FileNames);
            }
        }

        /// <summary>
        /// 批量向列表中追加图片文件
        /// </summary>
        private void AddImages(IEnumerable<string> filePaths)
        {
            foreach (string filePath in filePaths)
            {
                try
                {
                    // 生成安全且不锁文件的缩略图
                    BitmapImage bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad; // 避免文件被系统独占
                    bitmap.UriSource = new Uri(filePath);
                    bitmap.DecodePixelWidth = 120; // 降低解码宽度提升缩略图列表渲染性能
                    bitmap.EndInit();
                    bitmap.Freeze(); // 允许跨线程读取

                    _slices.Add(new TextureSlice
                    {
                        FilePath = filePath,
                        Thumbnail = bitmap,
                        Index = _slices.Count
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"载入图片失败: {Path.GetFileName(filePath)}\n{ex.Message}", "解析错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            UpdateIndices();
        }

        /// <summary>
        /// 拖拽文件进入区域
        /// </summary>
        private void SlicesContainer_DragOver(object sender, DragEventArgs e)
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

        /// <summary>
        /// 释放拖拽文件，支持直接把外部图片拖入窗口追加
        /// </summary>
        private void SlicesContainer_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                string[] validExtensions = { ".png", ".jpg", ".jpeg", ".tga", ".bmp" };

                var imageFiles = files.Where(f => validExtensions.Contains(Path.GetExtension(f).ToLower())).ToArray();
                if (imageFiles.Length > 0)
                {
                    AddImages(imageFiles);
                }
            }
        }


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
                AddImages(pathsToImport);
            }
        }

        #endregion

        /// <summary>
        /// 移除单张图片并更新后续索引
        /// </summary>
        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is TextureSlice slice)
            {
                _slices.Remove(slice);
                UpdateIndices();
            }
        }

        /// <summary>
        /// 一键清空列表
        /// </summary>
        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            _slices.Clear();
        }

        /// <summary>
        /// 刷新显示的所有 Slice 索引号
        /// </summary>
        private void UpdateIndices()
        {
            for (int i = 0; i < _slices.Count; i++)
            {
                _slices[i].Index = i;
            }
        }

        /// <summary>
        /// 合成按钮点击
        /// </summary>
        private void BtnComposite_Click(object sender, RoutedEventArgs e)
        {
            if (_slices.Count == 0)
            {
                MessageBox.Show("请先添加至少一张切片图片！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int targetWidth = 0;
            int targetHeight = 0;

            bool isWidthParsed = int.TryParse(TxtWidth.Text.Trim(), out int w) && w > 0;
            bool isHeightParsed = int.TryParse(TxtHeight.Text.Trim(), out int h) && h > 0;

            if (isWidthParsed && isHeightParsed)
            {
                targetWidth = w;
                targetHeight = h;
            }
            else
            {
                // 如果未手动输入，读取第一张图片的分辨率
                try
                {
                    string firstPath = _slices[0].FilePath;
                    using (var stream = new FileStream(firstPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        // 仅读取文件头获取分辨率信息，避免将整张大图载入内存，保证流畅度
                        BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                        BitmapFrame frame = decoder.Frames[0];
                        targetWidth = frame.PixelWidth;
                        targetHeight = frame.PixelHeight;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"解析首张图片分辨率失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }

            // 按排好序的索引提取路径
            string[] orderedPaths = _slices.OrderBy(s => s.Index).Select(s => s.FilePath).ToArray();

            // 执行合成
            CompositeTextureArray(orderedPaths, targetWidth, targetHeight);
        }

        /// <summary>
        /// 执行合成并将任务发送至后台
        /// </summary>
        private void CompositeTextureArray(string[] _paths, int width, int height)
        {
            var paths = EEM.CopyToProject(_paths);

            var f = EEM.SaveTo("TextureArray", ".res");

            if (string.IsNullOrEmpty(f)) return;

            EditorShared.EventBus.Publish(new ImportEvent
            {
                job = new Core.ImportJob
                {
                    type = 5, 
                    paths = paths,
                    save_path = f,
                    size = new Vector2(width, height)
                }
            });
        }
    }

    /// <summary>
    /// 切片数据包装类，实现属性更改通知以实时刷新 UI 索引号
    /// </summary>
    public class TextureSlice : INotifyPropertyChanged
    {
        private int _index;

        public string FilePath { get; set; }
        public BitmapSource Thumbnail { get; set; }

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

        public string IndexText => $"Slice {Index}";

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}