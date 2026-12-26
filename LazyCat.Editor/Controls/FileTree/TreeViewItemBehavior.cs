using System.Windows;
using System.Windows.Controls;

namespace LazyCat.Editor.Controls
{
    public static class TreeViewItemBehavior
    {
        public static readonly DependencyProperty BringIntoViewOnLoadedProperty =
            DependencyProperty.RegisterAttached(
                "BringIntoViewOnLoaded",
                typeof(bool),
                typeof(TreeViewItemBehavior),
                new PropertyMetadata(false, OnBringIntoViewOnLoadedChanged));

        public static bool GetBringIntoViewOnLoaded(DependencyObject obj) => (bool)obj.GetValue(BringIntoViewOnLoadedProperty);
        public static void SetBringIntoViewOnLoaded(DependencyObject obj, bool value) => obj.SetValue(BringIntoViewOnLoadedProperty, value);

        private static void OnBringIntoViewOnLoadedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TreeViewItem tvi && (bool)e.NewValue)
            {
                RoutedEventHandler handler = null;

                handler = (s, args) =>
                {
                    // 一次性执行：先脱离，防止容器回收复用后旧 handler 对随机 item 触发跳转/选中
                    tvi.Loaded -= handler;

                    // 当这个 TreeViewItem 真正被生成并加载到 UI 树时，自动滚动到视口！
                    tvi.BringIntoView();
                    tvi.IsSelected = true;

                    if(tvi.DataContext is FileHierarchyNode fn)
                    {
                        fn.IsNewCreated = false;
                    }
                };

                tvi.Loaded += handler;
            }
        }
    }
}
