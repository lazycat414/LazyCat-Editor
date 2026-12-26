using LazyCat.Core;
using LazyCat.Graphic;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// ShaderDialog.xaml 的交互逻辑
    /// </summary>
    public partial class ShaderDialog : Window
    {
        // 1. 在代码中定义 4 个颜色 Brush（静态变量供 XAML 的 x:Static 使用）
        public static readonly SolidColorBrush RenderShaderBrush;
        public static readonly SolidColorBrush UIShaderBrush;
        public static readonly SolidColorBrush FullScreenShaderBrush;
        public static readonly SolidColorBrush ComputeShaderBrush;

        static ShaderDialog()
        {
            var converter = new BrushConverter();
            RenderShaderBrush = (SolidColorBrush)converter.ConvertFromString("#0EA5E9");
            UIShaderBrush = (SolidColorBrush)converter.ConvertFromString("#8B5CF6");
            FullScreenShaderBrush = (SolidColorBrush)converter.ConvertFromString("#EC4899");
            ComputeShaderBrush = (SolidColorBrush)converter.ConvertFromString("#10B981");

            // 冻结 Brush 以提升渲染性能
            RenderShaderBrush.Freeze();
            UIShaderBrush.Freeze();
            FullScreenShaderBrush.Freeze();
            ComputeShaderBrush.Freeze();
        }

        // 2. 当前选中 Kind 的颜色依赖属性（供 ListBox 内的 Path 绑定）
        public static readonly DependencyProperty CurrentBrushProperty =
            DependencyProperty.Register(nameof(CurrentBrush), typeof(Brush), typeof(ShaderDialog), new PropertyMetadata(RenderShaderBrush));

        public Brush CurrentBrush
        {
            get => (Brush)GetValue(CurrentBrushProperty);
            set => SetValue(CurrentBrushProperty, value);
        }

        public string Type { get; set; }

        private ICollectionView _collectionView;

        public ObservableCollection<string> ResourceList { get; set; } = new ObservableCollection<string>();

        public Type Kind { get; set; } = typeof(RenderShaderScript);

        public ShaderDialog()
        {
            InitializeComponent();

            Loaded += ShaderDialog_Loaded;

            Hide();

            this.DataContext = this;

            _collectionView = CollectionViewSource.GetDefaultView(ResourceList);
            _collectionView.Filter = FilterPredicate;
        }

        private void ShaderDialog_Loaded(object sender, RoutedEventArgs e)
        {
            ReloadResourceList();
        }

        /// <summary>
        /// 切换 RadioButton 选中状态时触发，更新 Kind、颜色并重新加载数据
        /// </summary>
        private void KindRadioButton_Checked(object sender, RoutedEventArgs e)
        {
            if (sender == BtnRenderShader)
            {
                Kind = typeof(RenderShaderScript);
                CurrentBrush = RenderShaderBrush;
            }
            else if (sender == BtnUIShader)
            {
                // TODO: 请修改为项目中对应的 UIShader 类类型
                Kind = typeof(UIShaderScript);
                CurrentBrush = UIShaderBrush;
            }
            else if (sender == BtnFullScreenShader)
            {
                // TODO: 请修改为项目中对应的 FullScreenShader 类类型
                Kind = typeof(FullScreenShaderScript);
                CurrentBrush = FullScreenShaderBrush;
            }
            else if (sender == BtnComputeShader)
            {
                // TODO: 请修改为项目中对应的 ComputeShader 类类型
                Kind = typeof(ComputeShaderScript);
                CurrentBrush = ComputeShaderBrush;
            }

            ReloadResourceList();
        }

        /// <summary>
        /// 根据当前 Kind 重新加载 Shader 列表
        /// </summary>
        private void ReloadResourceList()
        {
            if (ResourceList == null) return;

            ResourceList.Clear();

            foreach (var r in TypeMapper.GetShaderTypes().Select(t=>t.type))
            {
                var type = r;

                if (type.IsAbstract) continue;

                if (type.HaveAttribute<HideInEditorAttribute>()) continue;

                if (Kind != null && r.IsAssignableTo(Kind) == false) continue;

                ResourceList.Add(TypeMapper.Map(type));
            }
        }

        private bool FilterPredicate(object obj)
        {
            if (string.IsNullOrWhiteSpace(SearchTextBox.Text)) return true;
            var item = obj as string;
            return item?.IndexOf(SearchTextBox.Text, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var listBox = sender as ListBox;
            if (listBox.SelectedItem != null)
            {
                Type = listBox.SelectedValue as string;
            }
        }

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _collectionView?.Refresh();
        }

        private void SearchTextBox_LostFocus(object sender, RoutedEventArgs e)
        {

        }

        private void SearchTextBox_GotFocus(object sender, RoutedEventArgs e)
        {

        }

        private void TextBlock_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if(e.ClickCount==2)
            {
                Close();
            }
        }
    }
}