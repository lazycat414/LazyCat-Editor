using System.Windows;

namespace LazyCat.Editor.Controls
{
    public enum DropAdornerLocation { None, Before, After, Inside }

    public static class TreeViewItemService
    {
        public static readonly DependencyProperty DropLocationProperty =
            DependencyProperty.RegisterAttached("DropLocation", typeof(DropAdornerLocation),
                typeof(TreeViewItemService), new PropertyMetadata(DropAdornerLocation.None));

        public static void SetDropLocation(DependencyObject element, DropAdornerLocation value)
            => element.SetValue(DropLocationProperty, value);

        public static DropAdornerLocation GetDropLocation(DependencyObject element)
            => (DropAdornerLocation)element.GetValue(DropLocationProperty);
    }
}
