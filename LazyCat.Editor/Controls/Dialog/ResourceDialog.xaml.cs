using LazyCat.Core;
using LazyCat.Core.UI;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace LazyCat.Editor.Controls
{
    public partial class ResourceDialog : Window
    {
        // 数据模型
        public class ResourceItem
        {
            public string TypeName { get; set; }

            public string ShowName { get; set; }

            public System.Windows.Media.Geometry IconData { get; set; } // 图标路径数据

            public System.Windows.Media.Brush Brush { get; set; }
        }

        public string SelectedResourceType { get; private set; }

        private ICollectionView _collectionView;

        private readonly ObservableCollection<ResourceItem> _items = new();

        public ResourceDialog()
        {
            InitializeComponent();
            LoadResources();

            // 设置数据源和过滤器
            ResourceListBox.ItemsSource = _items;
            _collectionView = CollectionViewSource.GetDefaultView(_items);
            _collectionView.Filter = FilterPredicate;
        }

        static Type[] Exp = [typeof(Texture), typeof(Geometry), typeof(AudioData), typeof(Font), typeof(Prefab), typeof(IBL)];

        static bool CanCreate(Type t)
        {
            foreach(var e in Exp)
            {
                if(e.IsAssignableFrom(t))
                {
                    return false;
                }
            }

            return true;
        }

        private void LoadResources()
        {
            _items.Clear();         

            foreach (var t in TypeMapper.GetResourceTypes().OrderBy(t=>t.Name))
            {
                if (!CanCreate(t)) continue;

                var r = GetGeometry(t);

                _items.Add(new ResourceItem
                {
                    TypeName = TypeMapper.Map(t),
                    ShowName = t.Name,
                    IconData = r.geo,
                    Brush = r.brush
                });
            }
        }

        static (System.Windows.Media.Geometry geo, System.Windows.Media.Brush brush) GetGeometry(Type type)
        {
            // 如果项目中有特定资源类型的图标（如 Material, Shader 等），可以在这里扩展分支
            if (Application.Current.TryFindResource($"Geo{type.Name}") is System.Windows.Media.Geometry specificGeo &&
                Application.Current.TryFindResource($"Brush{type.Name}") is System.Windows.Media.Brush specificBrush)
            {
                return (specificGeo, specificBrush);
            }

            return ((System.Windows.Media.Geometry)Application.Current.FindResource("GeoDefault"),
                    (System.Windows.Media.Brush)Application.Current.FindResource("BrushDefault"));
        }

        // 过滤逻辑
        private bool FilterPredicate(object obj)
        {
            if (obj is not ResourceItem item) return false;

            // 2. 文本搜索框过滤
            if (string.IsNullOrWhiteSpace(SearchTextBox.Text)) return true;

            return item.TypeName.Contains(SearchTextBox.Text, StringComparison.OrdinalIgnoreCase)||
                   item.ShowName.Contains(SearchTextBox.Text, StringComparison.OrdinalIgnoreCase);
        }

        // 搜索框输入事件
        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _collectionView?.Refresh();
        }

        // 过滤按钮点击事件
        private void FilterButton_Click(object sender, RoutedEventArgs e)
        {
            _collectionView?.Refresh();
        }

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            ConfirmSelection();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void ResourceListBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            ConfirmSelection();
        }

        private void ConfirmSelection()
        {
            if (ResourceListBox.SelectedItem is ResourceItem selected)
            {
                SelectedResourceType = selected.TypeName;
                DialogResult = true;
                Close();
            }
        }
    }
}
