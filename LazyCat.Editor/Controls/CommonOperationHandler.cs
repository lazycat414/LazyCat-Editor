using LazyCat.Core;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    abstract class CommonOperationHandler
    {
        public readonly List<KeyEventHandler> Events = [];

        public CommonOperationHandler()
        {
            Events.Add(ReName);
            Events.Add(Delete);
            Events.Add(BeginCopy);
            Events.Add(EndCopy);
            Events.Add(BeginMove);
            Events.Add(EndMove);
        }

        public void EndMove(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                OnEndMove(sender, e);
            }
        }

        abstract protected void OnEndMove(object sender, KeyEventArgs e);

        public void BeginMove(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.X && Keyboard.Modifiers == ModifierKeys.Control)
            {
                OnBeginMove(sender, e);
            }
        }

        abstract protected void OnBeginMove(object sender, KeyEventArgs e);

        public void EndCopy(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                OnEndCopy(sender, e);
            }
        }

        abstract protected void OnEndCopy(object sender, KeyEventArgs e);

        public void BeginCopy(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.C && Keyboard.Modifiers == ModifierKeys.Control)
            {
                OnBeginCopy(sender, e);
            }
        }

        abstract protected void OnBeginCopy(object sender, KeyEventArgs e);

        public void ReName(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.F2)
            {
                OnReName(sender, e);
            }
        }

        abstract protected void OnReName(object sender, KeyEventArgs e);

        public void Delete(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Delete)
            {
                OnDelete(sender, e);
            }
        }

        abstract protected void OnDelete(object sender, KeyEventArgs e);
    }
}
