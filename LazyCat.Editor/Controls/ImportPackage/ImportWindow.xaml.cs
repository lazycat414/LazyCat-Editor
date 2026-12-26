using LazyCat.Core;
using LazyCat.EditorImplement;

using LazyCat.Services.Reqs;
using LazyCat.Shared;
using System.IO.Compression;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    public partial class ImportWindow : Window
    {
        readonly string package_path;

        readonly ResPackageHeader header;

        /// <summary>
        /// 实例化导入窗口
        /// </summary>
        /// <param name="targetDir">目标物理文件夹路径</param>
        /// <param name="package">从外部读取到的 ResPackage 数据源</param>
        public ImportWindow(string path)
        {
            InitializeComponent();

            this.package_path=path;

            using var zip = ZipFile.OpenRead(path);

            header = CEM.DeSerialize<ResPackageHeader>(zip.ReadString("Header"));

            TxtTargetFolder.Text = header.PackageName;

            Loaded += ImportWindow_Loaded;
        }


        private void ImportWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (header == null || header.infos.Count == 0)
            {
                MessageBox.Show("The package contains no resources to import.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                Close();
                return;
            }

            // 构建虚拟根节点
            var virtualRoot = new ImportFileNode { Name = "Root", IsDir = true };

            // 依据 name 内相对路径构建层级树
            BuildTreeView(virtualRoot, header.infos);

            // 直接将第一层级的子节点绑定到 TreeView，以隐藏隐藏的“Root”虚拟文件夹
            ImportTree.ItemsSource = virtualRoot.Children;
        }

        /// <summary>
        /// 将扁平的资源路径列表，解析并生成树形结构
        /// </summary>
        private void BuildTreeView(ImportFileNode root, List<ResInfo> resources)
        {
            foreach (var res in resources)
            {
                if (string.IsNullOrWhiteSpace(res.name)) continue;

                // 拆分路径 segments（兼容斜杠和反斜杠）
                var paths = res.name.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
                ImportFileNode current = root;

                for (int i = 0; i < paths.Length; i++)
                {
                    string segmentName = paths[i];
                    bool isFile = (i == paths.Length - 1);

                    if (isFile)
                    {
                        // 最后一项，创建叶子节点（文件）
                        var fileNode = new ImportFileNode
                        {
                            Name = segmentName,
                            IsDir = false,
                            PackageData = res,
                            Parent = current
                        };
                        current.Children.Add(fileNode);
                    }
                    else
                    {
                        // 中间项，创建目录节点
                        var dirNode = current.Children.FirstOrDefault(c => c.IsDir && c.Name == segmentName);
                        if (dirNode == null)
                        {
                            dirNode = new ImportFileNode
                            {
                                Name = segmentName,
                                IsDir = true,
                                Parent = current
                            };
                            current.Children.Add(dirNode);
                        }
                        current = dirNode; // 向下深入
                    }
                }
            }
        }

        private void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            var selectedList = new List<ResInfo>();

            // 收集所有勾选的资源
            var rootNodes = ImportTree.ItemsSource as IEnumerable<ImportFileNode>;
            if (rootNodes != null)
            {
                foreach (var node in rootNodes)
                {
                    CollectCheckedResources(node, selectedList);
                }
            }

            if (selectedList.Count == 0)
            {
                MessageBox.Show("Please select at least one resource to import.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 读取界面勾选配置
            EEM.LocalRPC(new PackageReq
            {
                mode = 1,
                files = selectedList.Select(t => t.name).ToArray(),
                package_path = package_path,
                config = new ImportConfig
                {
                    as_copy = ChkAsCopy.IsChecked == true,
                    replace_existed = ChkReplaceExisted.IsChecked == true
                }
            });

            //SharedCom.CMD(new PackageCMD
            //{
            //    mode = 1,
            //    files = selectedList.Select(t => t.name).ToArray(),
            //    package_path = package_path,
            //    config = new ImportConfig
            //    {
            //        as_copy = ChkAsCopy.IsChecked == true,
            //        replace_existed = ChkReplaceExisted.IsChecked == true
            //    }
            //});

            DialogResult = true; // 返回 True 代表用户确认导入
            Close();
        }

        /// <summary>
        /// 递归收集被选中的文件节点关联的 ResPackData
        /// </summary>
        private void CollectCheckedResources(ImportFileNode node, List<ResInfo> list)
        {
            if (!node.IsDir && node.IsChecked == true)
            {
                list.Add(node.PackageData);
            }

            foreach (var child in node.Children)
            {
                CollectCheckedResources(child, list);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}