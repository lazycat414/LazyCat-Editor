using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using LazyCat.Core.Logger;
using LazyCat.Shared;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LazyCat.Editor.Controls
{
    public partial class LoggerControl : UserControl, IEventHandler<TickEvent>
    {
        // 单行折叠阈值：超过此字符数或包含换行符时自动折叠
        private const int CollapseLengthThreshold = 160;

        private readonly RangeObservableCollection<LogItemViewModel> visibleLogs = new();
        private readonly List<LogEntry> fetchBuffer = new(128);

        private int currentFilterLevel = -1;
        private long lastSyncedVersion = -1;
        private long lastSyncedEpoch = -1;
        private long lastSyncedId = 0;

        // 滚动控制状态
        private ScrollViewer? logScrollViewer;
        private bool isProgrammaticScroll = false;
        private bool isUpdatingAutoScrollCheck = false;
        private bool pendingAutoScroll = false;

        // 命令历史记录与索引（静态共享 + 本地持久化）
        private static readonly List<string> commandHistory = new();
        private int historyIndex = 0;
        private string draftCommand = string.Empty;

        private static readonly Brush DebugBrush = CreateFrozenBrush("#808080");
        private static readonly Brush InfoBrush = CreateFrozenBrush("#DCDCDC");
        private static readonly Brush WarningBrush = CreateFrozenBrush("#FFD254");
        private static readonly Brush ErrorBrush = CreateFrozenBrush("#FF6B6B");
        private static readonly Brush DefaultBrush = CreateFrozenBrush("#DCDCDC");

        private static Brush CreateFrozenBrush(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        public LoggerControl()
        {
            InitializeComponent();
            LogListBox.ItemsSource = visibleLogs;
            LogListBox.Loaded += LogListBox_Loaded;

            historyIndex = commandHistory.Count;

            // 使用 PreviewKeyDown，避免 TextBox 内部在 KeyDown 阶段吞掉方向键事件
            CommandInput.PreviewKeyDown += OnCommandInputPreviewKeyDown;

            EditorShared.EventBus.Reg(this);
        }

        private void LogListBox_Loaded(object sender, RoutedEventArgs e)
        {
            logScrollViewer ??= FindVisualChild<ScrollViewer>(LogListBox);
            if (AutoScrollCheck?.IsChecked == true)
            {
                ScrollToBottom();
            }
        }

        private static T? FindVisualChild<T>(DependencyObject obj) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
            {
                var child = VisualTreeHelper.GetChild(obj, i);
                if (child is T target) return target;
                var result = FindVisualChild<T>(child);
                if (result != null) return result;
            }
            return null;
        }

        private void Update()
        {
            var logger = ILogger.GlobalLogger;
            if (logger == null) return;

            // O(1) 快速检查：没有新日志且未清空时直接返回
            long currentVersion = logger.Version;
            if (currentVersion == lastSyncedVersion) return;

            bool changed = logger.GetLogsSince(
                ref lastSyncedEpoch,
                ref lastSyncedId,
                currentFilterLevel,
                fetchBuffer,
                out long oldestIdInBuffer,
                out bool needReset);

            lastSyncedVersion = currentVersion;

            if (!changed) return;

            if (needReset)
            {
                if (fetchBuffer.Count == 0)
                {
                    visibleLogs.Clear();
                }
                else
                {
                    var items = new List<LogItemViewModel>(fetchBuffer.Count);
                    foreach (var entry in fetchBuffer)
                    {
                        items.Add(new LogItemViewModel(entry));
                    }
                    visibleLogs.ReplaceAll(items);
                }
            }
            else
            {
                // 淘汰已被后台环形缓冲区覆盖的旧日志
                if (oldestIdInBuffer > 0 && visibleLogs.Count > 0)
                {
                    int removeCount = 0;
                    while (removeCount < visibleLogs.Count && visibleLogs[removeCount].Id < oldestIdInBuffer)
                    {
                        removeCount++;
                    }
                    if (removeCount > 0)
                    {
                        visibleLogs.RemoveHeadRange(removeCount);
                    }
                }

                // 增量追加新日志
                if (fetchBuffer.Count <= 20)
                {
                    foreach (var entry in fetchBuffer)
                    {
                        visibleLogs.Add(new LogItemViewModel(entry));
                    }
                }
                else
                {
                    var items = new List<LogItemViewModel>(fetchBuffer.Count);
                    foreach (var entry in fetchBuffer)
                    {
                        items.Add(new LogItemViewModel(entry));
                    }
                    visibleLogs.AddRange(items);
                }
            }

            if (AutoScrollCheck?.IsChecked == true)
            {
                pendingAutoScroll = true;
                ScrollToBottom();
            }
        }

        private void ScrollToBottom()
        {
            logScrollViewer ??= FindVisualChild<ScrollViewer>(LogListBox);
            if (logScrollViewer == null) return;

            isProgrammaticScroll = true;
            logScrollViewer.ScrollToBottom();
            isProgrammaticScroll = false;
        }

        private void LogListBox_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (isProgrammaticScroll) return;

            logScrollViewer ??= e.OriginalSource as ScrollViewer ?? FindVisualChild<ScrollViewer>(LogListBox);
            if (logScrollViewer == null) return;

            // 新条目加入或展开导致容器总高度变化时，若启用了自动滚动则保持贴底
            if (e.ExtentHeightChange != 0)
            {
                if (pendingAutoScroll && AutoScrollCheck?.IsChecked == true)
                {
                    pendingAutoScroll = false;
                    ScrollToBottom();
                }
                return;
            }

            // 仅响应用户主动滚动（滚轮、拖拽滚动条、键盘翻页）
            if (e.ViewportHeightChange == 0 && e.VerticalChange != 0 && AutoScrollCheck != null)
            {
                bool isAtBottom = logScrollViewer.VerticalOffset >= logScrollViewer.ScrollableHeight - 1.0;

                isUpdatingAutoScrollCheck = true;
                AutoScrollCheck.IsChecked = isAtBottom;
                isUpdatingAutoScrollCheck = false;
            }
        }

        // ==========================================
        // 折叠/展开 & 复制交互
        // ==========================================
        private void OnLogItemMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            // 按住 Ctrl / Shift 多选时不触发折叠切换
            if (Keyboard.Modifiers != ModifierKeys.None) return;

            if (sender is FrameworkElement fe && fe.DataContext is LogItemViewModel item && item.CanCollapse)
            {
                item.IsExpanded = !item.IsExpanded;
            }
        }

        private void LogListBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.C && Keyboard.Modifiers == ModifierKeys.Control)
            {
                CopySelectedLogs(includeHeader: true);
                e.Handled = true;
            }
        }

        private void OnCopySelectedLogsClick(object sender, RoutedEventArgs e) => CopySelectedLogs(includeHeader: true);

        private void OnCopySelectedMessagesClick(object sender, RoutedEventArgs e) => CopySelectedLogs(includeHeader: false);

        private void OnCollapseAllClick(object sender, RoutedEventArgs e)
        {
            foreach (var item in visibleLogs)
            {
                if (item.CanCollapse && item.IsExpanded) item.IsExpanded = false;
            }
        }

        private void OnExpandAllClick(object sender, RoutedEventArgs e)
        {
            foreach (var item in visibleLogs)
            {
                if (item.CanCollapse && !item.IsExpanded) item.IsExpanded = true;
            }
        }

        private void CopySelectedLogs(bool includeHeader)
        {
            if (LogListBox.SelectedItems.Count == 0) return;

            var sb = new StringBuilder();
            foreach (var selected in LogListBox.SelectedItems)
            {
                if (selected is LogItemViewModel item)
                {
                    sb.AppendLine(includeHeader ? item.FullText : item.Entry.Message);
                }
            }

            if (sb.Length > 0)
            {
                Clipboard.SetText(sb.ToString().TrimEnd('\r', '\n'));
            }
        }

        #region 控制台输入框逻辑



        private static void AppendCommandHistory(string cmd)
        {
            // 跳过连续重复的指令
            if (commandHistory.Count > 0 && commandHistory[^1] == cmd)
            {
                return;
            }

            commandHistory.Add(cmd);
        }

        private void ExecuteSingleCommand(string cmd)
        {
            cmd = cmd.Trim();
            if (string.IsNullOrEmpty(cmd)) return;

            AppendCommandHistory(cmd);
            historyIndex = commandHistory.Count;
            draftCommand = string.Empty;

            ILogger.GlobalLogger?.Info($"> {cmd}");

            try
            {
                CEM.RPC(cmd);

                if (AutoScrollCheck != null)
                {
                    AutoScrollCheck.IsChecked = true;
                }

                Update();
            }
            catch (Exception ex)
            {
                ILogger.GlobalLogger?.Error(ex, 554);
            }
        }

        private void OnCommandInputPasteExecuted(object sender, ExecutedRoutedEventArgs e)
        {
            if (Clipboard.ContainsText())
            {
                string pasteText = Clipboard.GetText();

                if (!string.IsNullOrEmpty(pasteText) && (pasteText.Contains('\n') || pasteText.Contains('\r')))
                {
                    e.Handled = true;

                    string currentText = CommandInput.Text;
                    int caretIndex = CommandInput.CaretIndex;
                    int selectionLength = CommandInput.SelectionLength;

                    if (selectionLength > 0)
                    {
                        currentText = currentText.Remove(caretIndex, selectionLength);
                    }

                    string fullText = currentText.Insert(caretIndex, pasteText);
                    var lines = fullText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

                    bool endsWithNewline = pasteText.EndsWith("\n") || pasteText.EndsWith("\r");
                    int linesToExecute = endsWithNewline ? lines.Length : lines.Length - 1;

                    for (int i = 0; i < linesToExecute; i++)
                    {
                        ExecuteSingleCommand(lines[i]);
                    }

                    if (!endsWithNewline && lines.Length > 0)
                    {
                        CommandInput.Text = lines[^1];
                        CommandInput.CaretIndex = CommandInput.Text.Length;
                    }
                    else
                    {
                        CommandInput.Clear();
                    }

                    return;
                }

                int caret = CommandInput.CaretIndex;
                if (CommandInput.SelectionLength > 0)
                {
                    CommandInput.Text = CommandInput.Text.Remove(caret, CommandInput.SelectionLength);
                }
                CommandInput.Text = CommandInput.Text.Insert(caret, pasteText);
                CommandInput.CaretIndex = caret + pasteText.Length;
                e.Handled = true;
            }
        }

        private void OnCommandInputPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                string command = CommandInput.Text;
                CommandInput.Clear();

                var cmds = command.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var cmd in cmds)
                {
                    ExecuteSingleCommand(cmd);
                }
                e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.Up)
            {
                if (!IsCaretOnFirstLine()) return;

                if (commandHistory.Count > 0)
                {
                    if (historyIndex >= commandHistory.Count)
                    {
                        draftCommand = CommandInput.Text;
                        historyIndex = commandHistory.Count;
                    }

                    if (historyIndex > 0)
                    {
                        historyIndex--;
                        CommandInput.Text = commandHistory[historyIndex];
                        CommandInput.CaretIndex = CommandInput.Text.Length;
                    }
                }
                e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.Down)
            {
                if (!IsCaretOnLastLine()) return;

                if (historyIndex < commandHistory.Count - 1)
                {
                    historyIndex++;
                    CommandInput.Text = commandHistory[historyIndex];
                    CommandInput.CaretIndex = CommandInput.Text.Length;
                }
                else if (historyIndex == commandHistory.Count - 1)
                {
                    historyIndex = commandHistory.Count;
                    CommandInput.Text = draftCommand;
                    CommandInput.CaretIndex = CommandInput.Text.Length;
                }
                e.Handled = true;
            }
        }

        private bool IsCaretOnFirstLine()
        {
            int caret = CommandInput.CaretIndex;
            string text = CommandInput.Text;
            if (caret <= 0 || string.IsNullOrEmpty(text)) return true;
            int checkLen = Math.Min(caret, text.Length);
            return text.LastIndexOf('\n', checkLen - 1) < 0 && text.LastIndexOf('\r', checkLen - 1) < 0;
        }

        private bool IsCaretOnLastLine()
        {
            int caret = CommandInput.CaretIndex;
            string text = CommandInput.Text;
            if (string.IsNullOrEmpty(text) || caret >= text.Length) return true;
            return text.IndexOfAny(['\r', '\n'], caret) < 0;
        }

        #endregion

        private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
        {
            if (LevelFilter == null || LogListBox == null) return;

            currentFilterLevel = LevelFilter.SelectedIndex - 1;

            // 重置同步游标以按新级别全量过滤加载
            lastSyncedVersion = -1;
            lastSyncedEpoch = -1;
            lastSyncedId = 0;

            if (AutoScrollCheck != null)
            {
                AutoScrollCheck.IsChecked = true;
            }

            Update();
        }

        private void OnAutoScrollStatusChanged(object sender, RoutedEventArgs e)
        {
            if (isUpdatingAutoScrollCheck || LogListBox == null) return;

            if (AutoScrollCheck?.IsChecked == true)
            {
                ScrollToBottom();
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            GlobalLogger.Clear();
            Update();
        }

        private readonly TimeLimitedActionHandler tlah = new(33);

        void IEventHandler<TickEvent>.Handle(TickEvent e)
        {
            if (!tlah) return;
            Update();
        }

        private void CommandInput_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.TryGetData<RResource>(out var r))
            {
                if (!string.IsNullOrEmpty(r.rdata))
                    CommandInput.Text += r.rdata;
            }
        }

        private void CommandInput_PreviewDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(RResource)))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
                return;
            }

            e.Effects = DragDropEffects.None;
        }

        // ==========================================
        // 日志条目 ViewModel（懒加载格式化文本，减少屏幕外内存分配）
        // ==========================================
        public sealed class LogItemViewModel : INotifyPropertyChanged
        {
            private bool isExpanded;
            private string? fullTextCache;
            private string? collapsedTextCache;
            private readonly int lineCount;

            public LogEntry Entry { get; }
            public long Id => Entry.Id;
            public bool CanCollapse { get; }
            public Brush LevelBrush { get; }

            public bool IsExpanded
            {
                get => isExpanded;
                set
                {
                    if (isExpanded == value) return;
                    isExpanded = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayText)));
                }
            }

            public string DisplayText => (!CanCollapse || isExpanded) ? FullText : CollapsedText;

            public string FullText => fullTextCache ??= BuildFullText();

            private string CollapsedText => collapsedTextCache ??= BuildCollapsedText();

            public event PropertyChangedEventHandler? PropertyChanged;

            public LogItemViewModel(LogEntry entry)
            {
                Entry = entry;
                LevelBrush = entry.Level switch
                {
                    0 => DebugBrush,
                    1 => InfoBrush,
                    2 => WarningBrush,
                    3 => ErrorBrush,
                    _ => DefaultBrush
                };

                string msg = entry.Message ?? string.Empty;
                int lines = 1;
                for (int i = 0; i < msg.Length; i++)
                {
                    if (msg[i] == '\n')
                    {
                        lines++;
                    }
                    else if (msg[i] == '\r')
                    {
                        lines++;
                        if (i + 1 < msg.Length && msg[i + 1] == '\n') i++;
                    }
                }

                lineCount = lines;
                CanCollapse = lineCount > 1 || msg.Length > CollapseLengthThreshold;
            }

            private string BuildHeaderPrefix()
            {
                string levelStr = Entry.Level switch
                {
                    0 => "DEBUG",
                    1 => "INFO",
                    2 => "WARN",
                    3 => "ERROR",
                    _ => "UNKNOWN"
                };

                string remote = Entry.Remote ? "[R] " : "";
                string countStr = Entry.Count > 1 ? $"(x{Entry.Count})" : "";

                if (Entry.Level > 1 && !string.IsNullOrEmpty(Entry.CallerFile))
                    return $"[{Entry.Time:yyyy-MM-dd HH:mm:ss.fff}] {remote}[{levelStr}]{countStr} [{Entry.CallerFile}:{Entry.CallerLine} -> {Entry.CallerMember}] ";
                else
                    return $"[{Entry.Time:yyyy-MM-dd HH:mm:ss.fff}] {remote}[{levelStr}]{countStr} ";
            }

            private string BuildFullText()
            {
                return BuildHeaderPrefix() + (Entry.Message ?? string.Empty);
            }

            private string BuildCollapsedText()
            {
                string msg = Entry.Message ?? string.Empty;

                // 取第一行内容作为预览
                int firstNewLine = msg.IndexOfAny(['\r', '\n']);
                int previewLen = firstNewLine >= 0 ? Math.Min(firstNewLine, CollapseLengthThreshold) : Math.Min(msg.Length, CollapseLengthThreshold);
                string preview = msg.Substring(0, previewLen);

                string hint = lineCount > 1
                    ? $" ... [共 {lineCount} 行，点击展开]"
                    : $" ... [共 {msg.Length} 字符，点击展开]";

                return BuildHeaderPrefix() + preview + hint;
            }
        }

        // ==========================================
        // 支持批量通知的 ObservableCollection（避免大批日志刷新卡顿）
        // ==========================================
        private sealed class RangeObservableCollection<T> : ObservableCollection<T>
        {
            public void AddRange(IEnumerable<T> items)
            {
                CheckReentrancy();
                foreach (var item in items)
                {
                    Items.Add(item);
                }
                OnReset();
            }

            public void ReplaceAll(IEnumerable<T> items)
            {
                CheckReentrancy();
                Items.Clear();
                foreach (var item in items)
                {
                    Items.Add(item);
                }
                OnReset();
            }

            public void RemoveHeadRange(int count)
            {
                if (count <= 0) return;
                if (count == 1)
                {
                    RemoveAt(0);
                    return;
                }

                CheckReentrancy();
                if (Items is List<T> list)
                {
                    list.RemoveRange(0, count);
                }
                else
                {
                    for (int i = 0; i < count; i++) Items.RemoveAt(0);
                }
                OnReset();
            }

            private void OnReset()
            {
                OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
                OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
                OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
            }
        }
    }
}