using LazyCat.Core;
using LazyCat.Core.Event;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using MessageBox = System.Windows.MessageBox;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// SkyboxComposerWindow.xaml 的交互逻辑
    /// </summary>
    public partial class SkyboxComposerWindow : Window
    {
        // 存储6张图的路径，Key是方向Tag
        private Dictionary<string, string> _imagePaths = new Dictionary<string, string>()
        {
            { "Left", null }, { "Right", null }, { "Up", null },
            { "Down", null }, { "Front", null }, { "Back", null }
        };

        public SkyboxComposerWindow()
        {
            InitializeComponent();

            DataContext = this;
        }

        /// <summary>
        /// 点击图片框选择文件
        /// </summary>
        private void SelectImage_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // 现在的 sender 是 Border
            Border border = sender as Border;
            if (border == null) return;

            string direction = border.Tag.ToString();

            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "图片文件 (*.png;*.jpg;*.bmp)|*.png;*.jpg;*.bmp";

            if (openFileDialog.ShowDialog() == true)
            {
                string filePath = openFileDialog.FileName;
                _imagePaths[direction] = filePath;

                // 查找 Border 内部的 Image 控件并更新
                // 方案 A: 如果你给 Image 起了名字 (如 ImgUp)，可以直接用名字
                // 方案 B: 通用查找（如下）
                Grid parentGrid = border.Child as Grid;
                foreach (var child in parentGrid.Children)
                {
                    if (child is Image img)
                    {
                        img.Source = new BitmapImage(new Uri(filePath));
                        break;
                    }
                }
            }
        }

        public bool GenIBL { get; set; } = true;

        /// <summary>
        /// 合成按钮点击
        /// </summary>
        private void BtnComposite_Click(object sender, RoutedEventArgs e)
        {
            // 按照要求的顺序提取地址: Left, Right, Up, Down, Front, Back
            string[] orderedPaths = new string[]
            {
                _imagePaths["Left"],
                _imagePaths["Right"],
                _imagePaths["Up"],
                _imagePaths["Down"],
                _imagePaths["Front"],
                _imagePaths["Back"]
            };

            // 检查是否都选了
            foreach (var path in orderedPaths)
            {
                if (string.IsNullOrEmpty(path))
                {
                    MessageBox.Show("请先选齐所有 6 张图片！");
                    return;
                }
            }

            // 执行合成方法
            CompositeSkybox(orderedPaths, GenIBL);
        }


        /// <summary>
        /// 具体的合成方法实现（留空）
        /// </summary>
        /// <param name="paths">顺序为 Left, Right, Up, Down, Front, Back 的路径数组</param>
        private void CompositeSkybox(string[] _paths,bool ibl)
        {
            var paths = EEM.CopyToProject(_paths);

            var f = EEM.SaveTo("SkyBox", ".res");

            if (string.IsNullOrEmpty(f)) return;

            EditorShared.EventBus.Publish(new ImportEvent
            {
                job = new Core.ImportJob
                {
                    type = 2,
                    paths = paths,
                    save_path = f,
                    ibl= ibl
                }
            });
        }
    }
}
