using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using LazyCat.Core;
using Microsoft.Win32;

namespace LazyCat.Editor.Controls
{
    public partial class icoControl : UserControl
    {
        public icoControl()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty BatchableProperty =
            DependencyProperty.Register(
                nameof(Batchable),
                typeof(bool),
                typeof(icoControl),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                nameof(Value),
                typeof(string),
                typeof(icoControl),
                new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public string Value
        {
            get => (string)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is icoControl control)
            {
                control.UpdatePreview();
            }
        }

        #region TODO：替换为你的专属路径配置与转换逻辑

        /// <summary>
        /// 获取图标要复制到的目标物理文件夹
        /// </summary>
        private static string GetTargetDirectory() => CEM.ToFilePath(CONS.RawFileDir);
      

        /// <summary>
        /// 物理路径 -> 资源路径（存入 Value 并在界面显示，如 res://...）
        /// </summary>
        private static string ConvertPhysicalPathToValue(string physicalPath)=> CEM.ToResPath(physicalPath);

        /// <summary>
        /// 资源路径（Value，如 res://...） -> 物理路径（用于读取图标预览）
        /// </summary>
        private static string ConvertValueToPhysicalPath(string value) => CEM.ToFilePath(value);

        #endregion

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择图标文件",
                Filter = "图标文件 (*.ico)|*.ico",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog() != true)
                return;

            string sourcePath = dialog.FileName;
            if (!IsValidIcoFile(sourcePath))
            {
                MessageBox.Show("所选文件不是有效的 .ico 图标文件。", "无效文件", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                string targetDir = Path.GetFullPath(GetTargetDirectory());
                Directory.CreateDirectory(targetDir);

                string destPath = Path.Combine(targetDir, Path.GetFileName(sourcePath));
                if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(sourcePath, destPath, overwrite: true);
                }

                // 复制成功后转换为你的资源路径格式（如 res://...）
                Value = ConvertPhysicalPathToValue(destPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"复制图标失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            Value = string.Empty;
        }

        private static bool IsValidIcoFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return false;

            if (!string.Equals(Path.GetExtension(filePath), ".ico", StringComparison.OrdinalIgnoreCase))
                return false;

            try
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (fs.Length < 6)
                    return false;

                byte[] header = new byte[6];
                if (fs.Read(header, 0, 6) < 6)
                    return false;

                ushort reserved = BitConverter.ToUInt16(header, 0);
                ushort type = BitConverter.ToUInt16(header, 2);
                ushort count = BitConverter.ToUInt16(header, 4);

                if (reserved != 0 || type != 1 || count == 0)
                    return false;

                fs.Position = 0;
                var decoder = new IconBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                return decoder.Frames.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        private void UpdatePreview()
        {
            string physicalPath = ConvertValueToPhysicalPath(Value);

            if (string.IsNullOrWhiteSpace(physicalPath) || !File.Exists(physicalPath))
            {
                PreviewImage.Source = null;
                PreviewImage.Visibility = Visibility.Collapsed;
                return;
            }

            try
            {
                using var fs = new FileStream(physicalPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var decoder = new IconBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                PreviewImage.Source = decoder.Frames.Count > 0 ? decoder.Frames[0] : null;
                PreviewImage.Visibility = PreviewImage.Source != null ? Visibility.Visible : Visibility.Collapsed;
            }
            catch
            {
                PreviewImage.Source = null;
                PreviewImage.Visibility = Visibility.Collapsed;
            }
        }
    }
}