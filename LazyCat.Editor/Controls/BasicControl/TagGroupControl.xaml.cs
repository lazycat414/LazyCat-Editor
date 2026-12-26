using LazyCat.Core;
using LazyCat.Services.Reqs;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{

    /// <summary>
    /// TagGroupControl.xaml 的交互逻辑
    /// </summary>
    public partial class TagGroupControl : UserControl
    {
        public TagGroupControl()
        {
            InitializeComponent();
        }

        // 绑定数据源：TagGroup 数组
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                nameof(Value),
                typeof(TagGroupData),
                typeof(TagGroupControl),
                new PropertyMetadata(null));

        public TagGroupData Value
        {
            get => (TagGroupData)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        #region 具体操作函数（已留空，供你自行编写实现逻辑）

        /// <summary>
        /// 新增分组
        /// </summary>
        /// <param name="groupName">要新增的分组名称</param>
        private void AddGroup(string groupName)
        {
            EEM.LocalRPC(new TagReq
            {
                rid = Value.ResId,
                group = groupName,
                mode = 0,
            });

            //SharedCom.CMD(new TagCMD
            //{
            //    rid = Value.ResId,
            //    group = groupName,
            //    mode = 0,
            //});
        }

        /// <summary>
        /// 移除分组
        /// </summary>
        /// <param name="group">要移除的分组对象</param>
        private void RemoveGroup(TagGroup group)
        {
            EEM.LocalRPC(new TagReq
            {
                rid = Value.ResId,
                group = group.Group,
                mode = 2,
            });

            //SharedCom.CMD(new TagCMD
            //{
            //    rid = Value.ResId,
            //    group = group.Group,
            //    mode = 2,
            //});
        }

        /// <summary>
        /// 给指定分组添加标签
        /// </summary>
        /// <param name="groupName">目标分组名称</param>
        /// <param name="tagName">要添加的标签名称</param>
        private void AddTag(string groupName, string tagName)
        {
            EEM.LocalRPC(new TagReq
            {
                rid = Value.ResId,
                group = groupName,
                mode = 0,
                tag = tagName,
            });

            //SharedCom.CMD(new TagCMD
            //{
            //    rid = Value.ResId,
            //    group = groupName,
            //    mode = 0,
            //    tag = tagName,
            //});
        }

        /// <summary>
        /// 从指定分组移除标签
        /// </summary>
        /// <param name="groupName">目标分组名称</param>
        /// <param name="tagName">要移除的标签名称</param>
        private void RemoveTag(string groupName, string tagName)
        {
            EEM.LocalRPC(new TagReq
            {
                rid = Value.ResId,
                group = groupName,
                mode = 1,
                tag = tagName
            });

            //SharedCom.CMD(new TagCMD
            //{
            //    rid = Value.ResId,
            //    group = groupName,
            //    mode = 1,
            //    tag = tagName
            //});

        }

        #endregion

        #region UI 控件交互事件处理

        private void OnAddGroupClick(object sender, RoutedEventArgs e)
        {

            ReNameDialog d = new ReNameDialog("");
            d.Owner = MainWindow.Instance;
            d.ShowDialog();

            if (string.IsNullOrWhiteSpace(d.NewName)) return;

            AddGroup(d.NewName);

        }

        private void OnRemoveGroupClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is TagGroup group)
            {
                RemoveGroup(group);
            }
        }

        private void OnAddTagClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is TagGroup group)
            {
                // 获取与当前按钮同级别的 TextBox 输入框
                var parentPanel = FindParent<StackPanel>(element);
                if (parentPanel != null)
                {
                    ReNameDialog d = new ReNameDialog("");
                    d.Owner = MainWindow.Instance;
                    d.ShowDialog();

                    if (string.IsNullOrWhiteSpace(d.NewName)) return;

                    AddTag(group.Group, d.NewName);
                }
            }
        }

        private void OnRemoveTagClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is string tagName)
            {
                // 向上查找此标签所属的 TagGroup 数据
                var groupContainer = FindParent<FrameworkElement>(element, el => el.DataContext is TagGroup);
                if (groupContainer?.DataContext is TagGroup group)
                {
                    RemoveTag(group.Group, tagName);
                }
            }
        }

        #endregion

        #region VisualTree 辅助查找工具

        private static T FindParent<T>(DependencyObject child, Predicate<FrameworkElement> predicate = null) where T : DependencyObject
        {
            var parentObject = VisualTreeHelper.GetParent(child);
            if (parentObject == null) return null;

            if (parentObject is T parent && (predicate == null || predicate(parent as FrameworkElement)))
            {
                return parent;
            }
            return FindParent<T>(parentObject, predicate);
        }



        #endregion
    }
}