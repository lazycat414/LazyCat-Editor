using LazyCat.Core.Event;
using LazyCat.Editor.ViewModel;
using System.ComponentModel;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// ToolDialog.xaml 的交互逻辑
    /// </summary>
    public partial class ToolDialog : Window,IEventHandler<CloseToolNote>
    {
        public ToolDialog()
        {
            InitializeComponent();

            EditorShared.EventBus.Reg(this);
        }

        public void Handle(CloseToolNote e)
        {
            if (DataContext is ToolVM tm && e.id == tm.ToolID)
            {
                Close();
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            EditorShared.EventBus.UnReg(this);

            if (DataContext is ToolVM tm)
            {
                tm.OnClose();

                tm.Dispose();
            }

            base.OnClosing(e);
        }

    }
}
