using LazyCat.Core;
using LazyCat.EditorImplement;
using LazyCat.Shared;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    public partial class PluginDialog : Window, INotifyPropertyChanged
    {
        private ObservableCollection<PluginItemVM> _allPlugins = [];
        private ObservableCollection<PluginItemVM> _filteredPlugins = [];
        private PluginItemVM _selectedPlugin;
        private string _searchText = string.Empty;
        private bool _isRestartRequired;

        private ObservableCollection<string> _pluginUrls = [];
        private string _newPluginUrl = string.Empty;

        public ObservableCollection<PluginItemVM> FilteredPlugins
        {
            get => _filteredPlugins;
            set { _filteredPlugins = value; OnPropertyChanged(); }
        }

        public PluginItemVM SelectedPlugin
        {
            get => _selectedPlugin;
            set { _selectedPlugin = value; OnPropertyChanged(); }
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText != value)
                {
                    _searchText = value;
                    OnPropertyChanged();
                    ApplyFilter();
                }
            }
        }

        /// <summary>
        /// 是否需要重启编辑器（当插件启停状态发生改变时为 True）
        /// </summary>
        public bool IsRestartRequired
        {
            get => _isRestartRequired;
            set
            {
                if (_isRestartRequired != value)
                {
                    _isRestartRequired = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// 可用插件地址列表
        /// </summary>
        public ObservableCollection<string> PluginUrls
        {
            get => _pluginUrls;
            set { _pluginUrls = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// 输入框中的新插件 URL
        /// </summary>
        public string NewPluginUrl
        {
            get => _newPluginUrl;
            set
            {
                if (_newPluginUrl != value)
                {
                    _newPluginUrl = value;
                    OnPropertyChanged();
                }
            }
        }

        public PluginDialog()
        {
            InitializeComponent();
            LoadData();
            LoadPluginUrls();
        }

        private void LoadData()
        {
            var set = DB.Settings.Get<PluginSetting>();

            _allPlugins.Clear();
            if (set?.Plugins != null)
            {
                foreach (var kvp in set.Plugins)
                {
                    var vm = new PluginItemVM(kvp.Key, kvp.Value);
                    // 监听每个插件的属性改变
                    vm.PropertyChanged += OnPluginItemPropertyChanged;
                    _allPlugins.Add(vm);
                }
            }

            ApplyFilter();

            if (FilteredPlugins.Count > 0)
            {
                SelectedPlugin = FilteredPlugins[0];
            }
        }

        private void LoadPluginUrls()
        {
            PluginUrls.Clear();
            var urls = LoadPluginUrlsFromTxt();
            if (urls != null)
            {
                foreach (var url in urls)
                {
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        PluginUrls.Add(url.Trim());
                    }
                }
            }
        }

        private void OnPluginItemPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            // 当插件的 Enable 改变时，检查是否有任意插件的启停状态不同于初始状态
            if (e.PropertyName == nameof(PluginItemVM.Enable))
            {
                IsRestartRequired = _allPlugins.Any(p => p.Enable != p.InitialEnable);
            }
        }

        private void ApplyFilter()
        {
            if (string.IsNullOrWhiteSpace(SearchText))
            {
                FilteredPlugins = new ObservableCollection<PluginItemVM>(_allPlugins);
            }
            else
            {
                var query = SearchText.Trim().ToLower();
                var filtered = _allPlugins.Where(p =>
                    (p.Name != null && p.Name.ToLower().Contains(query)) ||
                    (p.Code != null && p.Code.ToLower().Contains(query)) ||
                    (p.MainDll != null && p.MainDll.ToLower().Contains(query))
                );
                FilteredPlugins = new ObservableCollection<PluginItemVM>(filtered);
            }

            if (SelectedPlugin != null && !FilteredPlugins.Contains(SelectedPlugin))
            {
                SelectedPlugin = FilteredPlugins.FirstOrDefault();
            }
        }

        /// <summary>
        /// 点击【立即重启】按钮
        /// </summary>
        private void OnRestartClicked(object sender, RoutedEventArgs e)
        {
            // 1. 保存当前配置
            SaveSettings();

            // 2. 启动新的编辑器进程并关闭当前进程
            var currentExecutable = Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(currentExecutable))
            {
                Process.Start(currentExecutable);
                Application.Current.Shutdown();
            }
        }

        #region 可用插件地址 Tab 交互与读写留空

        private void OnAddUrlClicked(object sender, RoutedEventArgs e)
        {
            AddNewUrl();
        }

        private void OnNewUrlKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                AddNewUrl();
            }
        }

        private void AddNewUrl()
        {
            var url = NewPluginUrl?.Trim();
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            if (!PluginUrls.Contains(url))
            {
                PluginUrls.Add(url);
                SavePluginUrlsToTxt(PluginUrls);
            }

            NewPluginUrl = string.Empty;
        }

        private void OnDownloadUrlClicked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is string url && !string.IsNullOrWhiteSpace(url))
            {
                 DownloadPluginFromUrl(url);
            }
        }

        private void OnRemoveUrlClicked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is string url)
            {
                if (PluginUrls.Remove(url))
                {
                    SavePluginUrlsToTxt(PluginUrls);
                }
            }
        }

        /// <summary>
        /// 从本地 txt 文件读取可用插件地址列表（留空待实现）
        /// </summary>
        private IEnumerable<string> LoadPluginUrlsFromTxt()
        {    
            return File.ReadAllLines(GetPluginList().FullName).Where(t => !string.IsNullOrWhiteSpace(t));
        }

        static FileInfo GetPluginList()
        {
            var path = Path.Combine(SharedCom.Project.work_dir, "plugins.txt");

            var fi = new FileInfo(path);

            if (fi.Exists == false)
            {
                using var s = fi.Create();
            }

            return fi;
        }

        /// <summary>
        /// 将可用插件地址列表写入本地 txt 文件（留空待实现）
        /// </summary>
        private void SavePluginUrlsToTxt(IEnumerable<string> urls)
        {
            File.WriteAllLines(GetPluginList().FullName, urls);
        }

        public bool Downloading
        {
            get => !CanDownload;

            set
            {
                CanDownload = !value;
            }
        }

        public bool CanDownload
        {
            get => _CanDownload;

            set { _CanDownload = value; OnPropertyChanged(); }
        }
        bool _CanDownload = true;

        /// <summary>
        /// 点击列表中某条 URL 的下载按钮时触发（留空待实现）
        /// </summary>
        private async Task DownloadPluginFromUrl(string url)
        {
            if (Downloading)
            {
                ILogger.GlobalLogger.Error("plugin downloading!", 444);
                return;
            }

            try
            {
                Downloading = true;

                var bytes = await Download(url);

                if (bytes.Length == 0) return;

                using (var fs = new MemoryStream(bytes))
                {
                    var fp = CEM.ToFilePath(CONS.PluginDir);

                    ZipFile.ExtractToDirectory(fs, fp);
                }

                SharedCom.RescanPlugin();

                LoadData();
            }
            catch(Exception ex)
            {
                ILogger.GlobalLogger.Error(ex, 887441);
            }
            finally
            {
                Downloading = false;
            }
        }

        static async Task<byte[]> Download(string url)
        {
            HttpClient c = new();
            return await c.GetByteArrayAsync(url);

            //await Task.Delay(10000);
            //return File.ReadAllBytes(@"E:\VSProjects\RedPanda\RedPanda.WPF\bin\Debug\Rep2.zip");
        }

        #endregion

        /// <summary>
        /// 保存配置到数据库
        /// </summary>
        private void SaveSettings()
        {
            var set = DB.Settings.Get<PluginSetting>();

            if (set != null)
            {
                set.Plugins ??= new Dictionary<string, PluginItem>();

                foreach (var vm in _allPlugins)
                {
                    set.Plugins[vm.DictKey] = vm.ToStruct();
                }

                DB.Settings.Set(set, true);

                SaveRef(set);
            }
        }

        static void SaveRef(PluginSetting set)
        {
            using ReferenceHandler rh = new ReferenceHandler();

            foreach (var vm in set.Plugins)
            {
                var item = vm.Value;

                if (item.enable && item.plugin_info.work_on != PluginWorkon.Editor)
                {
                    rh.AddReference(item);
                }
                else
                {
                    rh.RemoveReference(item);
                }
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            // 解绑事件处理，防止内存泄漏
            foreach (var vm in _allPlugins)
            {
                vm.PropertyChanged -= OnPluginItemPropertyChanged;
            }

            // 窗口关闭时自动保存设置
            SaveSettings();

            base.OnClosed(e);
        }

        #region INotifyPropertyChanged Implementation
        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion


    }

    /// <summary>
    /// ViewModel：包装 struct 类型的 PluginItem 与 PluginInfo
    /// </summary>
    public class PluginItemVM : INotifyPropertyChanged, IAdaptiveControlCompatible
    {
        public string DictKey { get; private set; }

        /// <summary>
        /// 记录初始启停状态，用以比对是否修改
        /// </summary>
        public bool InitialEnable { get; private set; }

        private bool _enable;
        public bool Enable
        {
            get => _enable;
            set { if (_enable != value) { _enable = value; OnPropertyChanged(); } }
        }

        private string _code;
        public string Code
        {
            get => _code;
            set { if (_code != value) { _code = value; OnPropertyChanged(); } }
        }

        public PluginInfo PluginInfo { get; private set; }

        public string Name => PluginInfo.name;
        public string MainDll => PluginInfo.main_dll;
        public int Version => PluginInfo.version;
        public Guid Guid => PluginInfo.guid;
        public string Url => PluginInfo.url;

        public Visibility Removeable => Visibility.Collapsed;

        public Visibility Cloneable => Visibility.Collapsed;

        public ICommand RemoveCommand => null;

        public ICommand CopyCommand => null;

        public PluginItemVM(string dictKey, PluginItem item)
        {
            DictKey = dictKey;
            InitialEnable = item.enable; // 记录最开始的状态
            _enable = item.enable;
            _code = item.dir;
            PluginInfo = item.plugin_info;
        }

        public PluginItem ToStruct()
        {
            return new PluginItem
            {
                plugin_info = this.PluginInfo,
                enable = this.Enable,
                dir = this.Code
            };
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}