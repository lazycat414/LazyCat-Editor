using System.Windows.Threading;

namespace LazyCat.Editor.Controls
{

    internal class AssetProgressManager
    {
        private static AssetProgressManager _instance;
        public static AssetProgressManager Instance => _instance ??= new AssetProgressManager();

        private DispatcherTimer _monitorTimer;

        private ProgressDialog _currentWindow;
        private bool _isProcessing = false;

        private AssetProgressManager()
        {
            // 初始化监视定时器
            _monitorTimer = new DispatcherTimer();
            _monitorTimer.Interval = TimeSpan.FromMilliseconds(100); // 每半秒检查一次是否有新任务
            _monitorTimer.Tick += MonitorTick;
        }

        public void StartMonitoring()
        {
            if (!_monitorTimer.IsEnabled)
                _monitorTimer.Start();
        }

        private void MonitorTick(object? sender, EventArgs e)
        {
            int jobCount = EEM.GetJobsCount();

            // ILogger.GlobalLogger.Debug($"jobCount:{jobCount} p:{_isProcessing}");

            if (jobCount > 0 && _currentWindow == null && !_isProcessing)
            {
                // 发现任务且窗口未显示 -> 弹出窗口
                ShowProgressWindow();
            }
        }

        private void ShowProgressWindow()
        {
            _isProcessing = true;
            _currentWindow = new ProgressDialog();

            // 1. 安全检查 Owner（避免主窗体已销毁导致报错）
            if (Application.Current.MainWindow != null && Application.Current.MainWindow.IsLoaded)
            {
                _currentWindow.Owner = Application.Current.MainWindow;
            }

            try
            {
                // 2. 如果有耗时任务，通常在 Loaded 事件触发，或者在弹窗前开启
                // 例如：_currentWindow.Loaded += async (s, e) => { await DoWorkAsync(); _currentWindow.Close(); };

                // 3. ShowDialog 会一直阻塞在这里，直到弹窗关闭
                bool? dialogResult = _currentWindow.ShowDialog();

                if (dialogResult == false)
                {
                    // 用户取消或窗口关闭
                    return;
                }
            }
            finally
            {
                // 4. 无论窗口是正常关、异常关、还是点X关，退出 ShowDialog 时必然会走到这里
                _currentWindow = null;
                _isProcessing = false;
            }

        }

    }
}
