using LazyCat.Core;
using LazyCat.Core.Event;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// ProgressDialog.xaml 的交互逻辑
    /// </summary>
    public partial class ProgressDialog : Window, IEventHandler<TickEvent>
    {
        private int _initialTotal;
        private bool _isClosing = false;

        public ProgressDialog()
        {
            _initialTotal = EEM.GetJobsCount();

            InitializeComponent();

            // 初次刷新
            RefreshUI();

            EditorShared.EventBus.Reg(this);
        }


        private void UpdateTick(object? sender, EventArgs e)
        {
            RefreshUI();
        }

        private void RefreshUI()
        {
            if (_isClosing) return;

            int currentLeft = EEM.GetJobsCount();

            // 如果运行过程中发现总数变大了（比如又有新任务加入），动态修正总数，防止进度条倒退
            if (currentLeft > _initialTotal)
            {
                _initialTotal = currentLeft;
            }

            // 计算进度
            int completed = _initialTotal - currentLeft;
            double progress = _initialTotal > 0 ? (double)completed / _initialTotal * 100 : 100;

            // 更新UI
            TaskProgressBar.Value = progress;
            TxtPercent.Text = $"{(int)progress}%";
            TxtCount.Text = $"{T(LangKey.Editor_ProgressDialog_Done)}: {completed} / {T(LangKey.Editor_ProgressDialog_Total)}: {_initialTotal} ({T(LangKey.Editor_ProgressDialog_Remain)}: {currentLeft})";

            // 3. 检查是否完成
            if (currentLeft <= 0)
            {
                CloseDialog();
            }
        }

        private void CloseDialog()
        {
            if (_isClosing) return;

            _isClosing = true;

            EditorShared.EventBus.UnReg(this);

            this.Close();

            //// 稍微停顿一下让用户看到 100% 的状态，体验更好
            //DispatcherTimer closeDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };

            //closeDelay.Tick += (s, e) =>
            //{
            //    closeDelay.Stop();
            //    this.Close();
            //};

            //closeDelay.Start();
        }

        readonly TimeLimitedActionHandler tlah = new(100);

        void IEventHandler<TickEvent>.Handle(TickEvent e)
        {
           // if (!tlah) return;

            RefreshUI();
        }
    }
}
