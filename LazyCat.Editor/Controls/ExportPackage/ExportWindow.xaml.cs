using LazyCat.Core;
using LazyCat.Core.DB;

using LazyCat.Services.Reqs;
using LazyCat.Shared;
using System.IO;
using System.Windows;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace LazyCat.Editor.Controls
{
    public partial class ExportWindow : Window
    {
        private string _sourceRootPath;
        private string[] _allowedExtensions;

        /// <summary>
        /// 构造导出窗口
        /// </summary>
        /// <param name="sourceRootPath">扫描的源文件夹路径</param>
        /// <param name="allowedExtensions">支持的后缀名数组，例如：new string[] { ".res", ".cs" }</param>
        public ExportWindow(string sourceRootPath, string[] allowedExtensions)
        {
            InitializeComponent();
            _sourceRootPath = sourceRootPath;
            _allowedExtensions = allowedExtensions;

            Loaded += ExportWindow_Loaded;
        }

        private void ExportWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (!Directory.Exists(_sourceRootPath))
            {
                MessageBox.Show("Source directory does not exist.", "Error", MessageBoxButton.OK,MessageBoxImage.Error);
                Close();
                return;
            }

            // 初始化根节点并递归构建树
            var rootNode = new ExportFileNode
            {
                Name = new DirectoryInfo(_sourceRootPath).Name,
                FilePath = _sourceRootPath,
                IsDir = true,

            };

            BuildTree(_sourceRootPath, rootNode);

            // 如果根目录下有有效文件，则显示
            if (rootNode.Children.Count > 0)
            {
                FileTree.ItemsSource = new[] { rootNode };
            }
            else
            {
                MessageBox.Show("No files found with the specified extensions.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// 递归构建树节点（自动忽略没有目标文件的空目录）
        /// </summary>
        private bool BuildTree(string currentDir, ExportFileNode parentNode)
        {
            bool hasValidContent = false;
            var dirInfo = new DirectoryInfo(currentDir);

            // 1. 遍历子文件夹
            try
            {
                foreach (var subDir in dirInfo.GetDirectories())
                {
                    var subNode = new ExportFileNode
                    {
                        Name = subDir.Name,
                        FilePath = subDir.FullName,
                        IsDir = true,
                        Parent = parentNode
                    };

                    // 如果子文件夹里包含有效内容，则添加到当前节点中
                    if (BuildTree(subDir.FullName, subNode))
                    {
                        parentNode.Children.Add(subNode);
                        hasValidContent = true;
                    }
                }
            }
            catch { /* 忽略无权限访问的文件夹 */ }

            // 2. 遍历文件，过滤指定后缀
            try
            {
                foreach (var file in dirInfo.GetFiles())
                {
                    string ext = System.IO.Path.GetExtension(file.Name).ToLower();
                    if (_allowedExtensions.Contains(ext))
                    {
                        var fileNode = new ExportFileNode
                        {
                            Name = file.Name,
                            FilePath = file.FullName,
                            IsDir = false,
                            Parent = parentNode
                        };


                        if(ext==".cs")
                        {
                            fileNode.RT = ResourceType.CSharpScript;
                        }
                        else if(ext==".res")
                        {
                            var header = CEM.ReadHeader(file.FullName);
                            fileNode.RT = header.type;
                        }

                        parentNode.Children.Add(fileNode);
                        hasValidContent = true;
                    }
                }
            }
            catch { }

            return hasValidContent;
        }

        // 选择导出位置
        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            TxtExportPath.Text = EEM.SaveTo("NewPackage", ".package");
        }

        // 导出按钮事件
        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            string targetDir = TxtExportPath.Text.Trim();

            if (string.IsNullOrEmpty(targetDir))
            {
                MessageBox.Show("Please select a target export path.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selectedFiles = new List<string>();
            var rootNodes = FileTree.ItemsSource as IEnumerable<ExportFileNode>;
            if (rootNodes != null)
            {
                foreach (var root in rootNodes)
                {
                    CollectCheckedFiles(root, selectedFiles);
                }
            }

            if (selectedFiles.Count == 0)
            {
                MessageBox.Show("No files selected for export.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                EEM.LocalRPC(new PackageReq
                {
                    mode = 0,
                    files = selectedFiles.ToArray(),
                    export_path = TxtExportPath.Text
                });

                //SharedCom.CMD(new PackageCMD
                //{
                //    mode = 0,
                //    files = selectedFiles.ToArray(),
                //    export_path = TxtExportPath.Text
                //});

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to export files: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // 递归遍历收集所有被勾选的文件
        private void CollectCheckedFiles(ExportFileNode node, List<string> collected)
        {
            if (!node.IsDir && node.IsChecked == true)
            {
                collected.Add(node.FilePath);
            }

            foreach (var child in node.Children)
            {
                CollectCheckedFiles(child, collected);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}