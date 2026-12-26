using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using LazyCat.Services.Reqs;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    public partial class UndoHistoryBarControl : UserControl, IEventHandler<UndoHistoryChangedNote>
    {
        public UndoHistoryBarControl()
        {
            InitializeComponent();

            EditorShared.EventBus.Reg(this);
        }

        private void OnUndoClick(object sender, RoutedEventArgs e)
        {
            Socket.Send(new UndoReq());
        }

        private void OnRedoClick(object sender, RoutedEventArgs e)
        {
            Socket.Send(new RedoReq());
        }

        // 接收 UndoSystem 发送的 Note 通知
        public void Handle(UndoHistoryChangedNote note)
        {
            var items = note.items;
            ListHistory.ItemsSource = items;

            if (items == null || items.Length == 0)
            {
                TxtLatestAction.Text = T(LangKey.Editor_NoOperHis);
                TxtLatestAction.Foreground = System.Windows.Media.Brushes.Gray;
                return;
            }

            // 找到最后一个生效的操作（Type == 0 的最后一项）
            var latestActive = items.LastOrDefault(x => x.Type == 0);
            if (!string.IsNullOrEmpty(latestActive.Info))
            {
                TxtLatestAction.Text = latestActive.Info;
                TxtLatestAction.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom("#CCCCCC");
            }
            else
            {
                // 全部都被撤销了（当前只剩下 Redo 项）
                TxtLatestAction.Text = T(LangKey.Editor_NoMoreUndo);
                TxtLatestAction.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom("#777777");
            }
        }
    }
}