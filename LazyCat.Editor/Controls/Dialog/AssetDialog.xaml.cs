using LazyCat.Core;
using LazyCat.Core.DB;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// AssetDialog.xaml 的交互逻辑
    /// </summary>
    public partial class AssetDialog : Window
    {     
        public ResourceType ResourceType { get; set; }

        private ICollectionView _collectionView;

        public ObservableCollection<RResourceDP> ResourceList { get; set; }= new ObservableCollection<RResourceDP>();


        string _searchText = string.Empty;

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText == value) return;
                _searchText = value;
                _collectionView.Refresh();
            }
        }

        public AssetDialog()
        {
            InitializeComponent();

            Loaded += AssetDialog_Loaded;

            Hide();

            this.DataContext = this;

            _collectionView = CollectionViewSource.GetDefaultView(ResourceList);
            _collectionView.Filter = FilterPredicate;
        }

        private void AssetDialog_Loaded(object sender, RoutedEventArgs e)
        {
            ResourceList.Clear();
            foreach(var r in DB.Resource.GetAll())
            {
                if (r.hide) continue;

                ResourceList.Add(new RResourceDP { data = r });
            }
        }

        private bool FilterPredicate(object obj)
        {
            if (obj is not RResourceDP r) return false;

            if (!(ResourceType == ResourceType.Unknown || r.data.type == ResourceType)) return false;

            if (!string.IsNullOrEmpty(_searchText))
            {
                if (r.data.name.Contains(_searchText,StringComparison.OrdinalIgnoreCase) == false) return false;
            }

            return true;
        }

        public RResource Resource { get; set; }

        private void Select(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe)
            {
                Resource = ((RResourceDP)fe.DataContext).data;
            }
        }

        private void Grid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if(e.ClickCount==2)
            {
                Close();
            }
        }
    }

    public class RResourceDP
    {
        public RResource data;

        public string Thumbnail => CEM.ToFilePath(data.thum);

        public ResourceType Type => data.type;

        public string Name
        {
            get
            {
                return string.IsNullOrEmpty(Dir) ? $"{data.name}" : $"{data.name}({Dir})";
            }
        }

        public string Dir=> GetLastDirectoryFromFile(data.rdata);

        public string FullPath => data.rdata;


        static readonly char[] ss = ['/', '\\'];

        public static string GetLastDirectoryFromFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;

            // 统一处理可能混合的斜杠，找到文件名之前的那根斜杠
            int fileSlashIndex = path.LastIndexOfAny(ss);
            if (fileSlashIndex <= 0)
                return string.Empty; // 只有文件名，没有父目录（例如 "button.png"）

            // 从 fileSlashIndex 往前找上一级目录的斜杠
            int prevSlashIndex = path.LastIndexOfAny(ss, fileSlashIndex - 1);

            if (prevSlashIndex < 0)
            {
                // 说明只有一级目录，例如 "UI/button.png" -> 取 "UI"
                return path.Substring(0, fileSlashIndex);
            }

            // 截取两根斜杠之间的内容
            return path.Substring(prevSlashIndex + 1, fileSlashIndex - prevSlashIndex - 1);
        }


    }
}
