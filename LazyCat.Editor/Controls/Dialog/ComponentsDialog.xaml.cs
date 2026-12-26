using LazyCat.Core;
using LazyCat.Core.Components;
using LazyCat.Core.UI;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace LazyCat.Editor.Controls
{
    public partial class ComponentsDialog : Window
    {
        // 数据模型
        public class ComponentItem
        {
            public string Category { get; set; } // 一级分类名称

            public string TypeName { get; set; }

            public string ShowName { get; set; }

            public System.Windows.Media.Geometry IconData { get; set; } // 图标路径数据

            public System.Windows.Media.Brush Brush { get; set; }

            public bool IsScript { get; set; } // 标识是否为脚本组件
        }

        public string SelectedComponentType { get; private set; }

        private ICollectionView _collectionView;

        private readonly ObservableCollection<ComponentItem> _items = new();

        readonly ComponentWorkOn WorkOn;

        static bool is_internal = false;
        static readonly Dictionary<string, bool> dict = [];

        public ComponentsDialog(ComponentWorkOn WorkOn)
        {
            this.WorkOn = WorkOn;

            InitializeComponent();
            LoadComponents();

            // 设置数据源
            ComponentListBox.ItemsSource = _items;
            _collectionView = CollectionViewSource.GetDefaultView(_items);

            // 配置二级分组与排序
            _collectionView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ComponentItem.Category)));
            _collectionView.SortDescriptions.Add(new SortDescription(nameof(ComponentItem.Category), ListSortDirection.Ascending));
            _collectionView.SortDescriptions.Add(new SortDescription(nameof(ComponentItem.ShowName), ListSortDirection.Ascending));

            // 设置过滤
            _collectionView.Filter = FilterPredicate;
        }

        private void LoadComponents()
        {
            _items.Clear();

            var query = TypeMapper.GetComponentTypes()
                .Where(t => CEM.GetWorkOn(t.type).HasFlag(WorkOn))
                .Where(t => t.type != typeof(LostComponent))
                .ToList();

            // 预先分类判定
            var coliders = query.Where(t => typeof(Collider).IsAssignableFrom(t.type)).ToHashSet();
            var renders = query.Where(t => typeof(Render).IsAssignableFrom(t.type)).ToHashSet();
            var scripts = query.Where(t => typeof(Script).IsAssignableFrom(t.type)).ToHashSet();
            var uis = query.Where(t => typeof(UIComponent).IsAssignableFrom(t.type)).ToHashSet();

            foreach (var item in query)
            {
                var t = item.type;

                // 判断分类名称（可按需要自定义文案）
                string category = "Other";
                if (coliders.Contains(item)) category = "Collider";
                else if (renders.Contains(item)) category = "Render";
                else if (scripts.Contains(item)) category = "Script";
                else if (uis.Contains(item)) category = "UI";

                var r = GetGeometry(t);

                _items.Add(new ComponentItem
                {
                    Category = category,
                    TypeName = TypeMapper.Map(t),
                    ShowName = t.Name,
                    IconData = r.geo,
                    Brush = r.brush,
                    IsScript = typeof(Script).IsAssignableFrom(t)
                });
            }
        }

        static (System.Windows.Media.Geometry geo, System.Windows.Media.Brush brush) GetGeometry(Type type)
        {
            if (type.IsAssignableTo(typeof(Script)))
            {
                var geo = (System.Windows.Media.Geometry)Application.Current.FindResource("GeoCSharpScript");
                var bru = (System.Windows.Media.Brush)Application.Current.FindResource("BrushCSharpScript");

                return (geo, bru);
            }

            return ((System.Windows.Media.Geometry)Application.Current.FindResource("GeoDefault"), (System.Windows.Media.Brush)Application.Current.FindResource("BrushDefault"));
        }

        // 过滤逻辑
        private bool FilterPredicate(object obj)
        {
            if (obj is not ComponentItem item) return false;

            // 1. 类型按钮过滤：如果按下了 Script 过滤按钮，则只保留脚本组件
            if (BtnScript != null && BtnScript.IsChecked == true)
            {
                if (!item.IsScript) return false;
            }

            // 2. 文本搜索框过滤（同时比对 ShowName 与 TypeName）
            if (string.IsNullOrWhiteSpace(SearchTextBox.Text)) return true;

            var keyword = SearchTextBox.Text.Trim();
            return item.ShowName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0
                || item.TypeName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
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

        private void ComponentListBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // 防止双击折叠面板 Expander 头部时误触发选中，仅当点击在具体 ComponentItem 上才生效
            if (e.OriginalSource is FrameworkElement fe && fe.DataContext is ComponentItem)
            {
                ConfirmSelection();
                e.Handled = true;
            }
        }

        private void ConfirmSelection()
        {
            if (ComponentListBox.SelectedItem is ComponentItem selected)
            {
                SelectedComponentType = selected.TypeName;
                DialogResult = true;
                Close();
            }
        }

        #region 分组折叠记忆

        private void Expander_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is Expander expander && expander.DataContext is CollectionViewGroup group)
            {
                var header = group.Name?.ToString();
                if (header == null) return;

                // 优化：如果有搜索文本，自动展开所有分组以查看结果
                if (!string.IsNullOrWhiteSpace(SearchTextBox.Text))
                {
                    is_internal = true;
                    expander.IsExpanded = true;
                    is_internal = false;
                    return;
                }

                // 没有搜索时，还原记忆的折叠状态
                if (dict.TryGetValue(header, out var v))
                {
                    is_internal = true;
                    expander.IsExpanded = v;
                    is_internal = false;
                }
            }
        }

        private void Expander_Expanded(object sender, RoutedEventArgs e)
        {
            e.Handled = true;

            if (!is_internal)
            {
                if (sender is Expander expander && expander.DataContext is CollectionViewGroup group)
                {
                    var header = group.Name?.ToString();
                    if (header == null) return;
                    dict[header] = true;
                }
            }
        }

        private void Expander_Collapsed(object sender, RoutedEventArgs e)
        {
            e.Handled = true;

            if (!is_internal)
            {
                if (sender is Expander expander && expander.DataContext is CollectionViewGroup group)
                {
                    var header = group.Name?.ToString();
                    if (header == null) return;
                    dict[header] = false;
                }
            }
        }

        #endregion
    }
}