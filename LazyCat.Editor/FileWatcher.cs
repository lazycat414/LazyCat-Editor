using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using System.Collections.Concurrent;
using System.IO;

namespace LazyCat.Editor
{
    // 定义一个统一的资源树刷新事件
    public class FileTreeChangedEvent:IEvent
    {
        public string ParentPath { get; set; }
    }

    internal class FileWatcher
    {
        public static FileWatcher Instance { get; private set; }

        public static void Init()
        {
            Instance = new FileWatcher();
            Instance.Watch();
        }

        private FileSystemWatcher watcher;
        private readonly List<ImportWatcher> ws = new List<ImportWatcher>();

        // 线程安全集合，用于合并去重高频的父目录刷新请求
        private readonly ConcurrentDictionary<string, byte> pendingFolderRefreshes = new();
        private Timer debounceTimer;

        void Watch()
        {
          //  ws.Add(new FontWatcher());
            ws.Add(new ImageWatcher());
            ws.Add(new AudioWatcher());

            var rootPath = CEM.ToFilePath(CONS.ResDir);
            var dir = new DirectoryInfo(rootPath);

            watcher = new FileSystemWatcher(dir.FullName);

            // 包含目录和文件名变更，从而支持“文件夹发现”
            watcher.NotifyFilter = NotifyFilters.DirectoryName
                                 | NotifyFilters.FileName
                                 | NotifyFilters.LastWrite
                                 | NotifyFilters.CreationTime;

            watcher.Created += Watcher_Event;
            watcher.Deleted += Watcher_Event;
            watcher.Changed += Watcher_Event;
            watcher.Renamed += Watcher_Renamed;
            watcher.Error += Watcher_Error;

            watcher.IncludeSubdirectories = true;
            watcher.EnableRaisingEvents = true;

            // 200ms 防抖定时器
            debounceTimer = new Timer(OnDebounceTick, null, Timeout.Infinite, Timeout.Infinite);
        }

        private void Watcher_Event(object sender, FileSystemEventArgs e)
        {
            ProcessPathChange(e.FullPath, e.ChangeType);
        }

        private void Watcher_Renamed(object sender, RenamedEventArgs e)
        {
            // 重命名相当于旧路径删除、新路径创建，两个父目录都需要刷新
            ProcessPathChange(e.OldFullPath, WatcherChangeTypes.Deleted);
            ProcessPathChange(e.FullPath, WatcherChangeTypes.Created);
        }

        public void Scan(string dir)
        {
            var fs = Directory.GetFiles(dir);

            foreach(var f in fs)
            {
                var fi = new FileInfo(f);

                var ext = fi.Extension;

                foreach (var w in ws)
                {
                    if (w.Exts.Contains(ext))
                    {
                        w.Import(fi.FullName);
                    }
                }
            }
        }

        private void ProcessPathChange(string fullPath, WatcherChangeTypes changeType)
        {
            // 1. 提取受影响的父级目录，并放入待刷新队列
            string parentDir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                pendingFolderRefreshes.TryAdd(parentDir, 0);
                // 重置防抖定时器，200ms后触发
                debounceTimer.Change(200, Timeout.Infinite);
            }

            // 2. 资源导入逻辑（仅针对文件创建/修改，避开文件夹）
            if (changeType == WatcherChangeTypes.Created || changeType == WatcherChangeTypes.Changed)
            {
                if (File.Exists(fullPath))
                {
                    var ext = Path.GetExtension(fullPath).ToLower();
                    foreach (var w in ws)
                    {
                        if (w.Exts.Contains(ext))
                        {
                            w.Import(fullPath);
                        }
                    }
                }
            }
        }

        private void OnDebounceTick(object state)
        {
            var foldersToRefresh = pendingFolderRefreshes.Keys.ToList();

            pendingFolderRefreshes.Clear();

            foreach (var folder in foldersToRefresh)
            {
                // 发送统一的父目录改变事件
                EditorShared.EventBus.Publish(new FileTreeChangedEvent { ParentPath = folder });
            }
        }

        private void Watcher_Error(object sender, ErrorEventArgs e)
        {
            // 容错处理
        }

        // --- 导入逻辑保持相对独立，仅在需要导入时调用数据库校验 ---
        abstract class ImportWatcher
        {
            abstract public string[] Exts { get; }
            abstract public byte Type { get; }

            public void Import(string fullPath)
            {
                try
                {
                    var fi = new FileInfo(fullPath);
                    if (!fi.Exists || fi.Length == 0) return;

                    // 导入器的增量过滤（保留原数据库机制）
                    if (ChangeCheck(fi))
                    {
                        var rd = new ResDto(fullPath);

                        if(rd.rdata.FileInfo?.Exists==true)
                        {
                            var header = CEM.ReadHeader(rd.rdata.fp);

                            if(DB.Resource.Query(header.rid,out var t))
                            {
                                return;
                            }
                        }

                        EditorShared.EventBus.Publish(new ImportEvent { job = new ImportJob { type = Type, path = fullPath } });
                    }
                }
                catch
                {
                    // 忽略文件锁定占用的临时异常
                }
            }

            private bool ChangeCheck(FileInfo fi)
            {
                if (DB.FileChanges.Query(t => t.path == fi.FullName, out var record))
                {
                    if (fi.LastWriteTime.Ticks - record.last_write_time < 100 * TimeSpan.TicksPerMillisecond)
                    {
                        return false;
                    }
                    record.last_write_time = fi.LastWriteTime.Ticks;
                    DB.FileChanges.Update(record);
                }
                else
                {
                    DB.FileChanges.Insert(new FileChange { path = fi.FullName, last_write_time = fi.LastWriteTime.Ticks });
                }
                return true;
            }
        }

        [Obsolete]
        class FontWatcher : ImportWatcher
        {
            public override string[] Exts => [".ttc", ".ttf"];
            public override byte Type => 4;
        }

        class ImageWatcher : ImportWatcher
        {
            public override string[] Exts => [".jpg", ".png", ".bmp"];
            public override byte Type => 0;
        }


        class AudioWatcher : ImportWatcher
        {
            public override string[] Exts => [".mp3", ".wav"];
            public override byte Type => 1;
        }
    }
}


