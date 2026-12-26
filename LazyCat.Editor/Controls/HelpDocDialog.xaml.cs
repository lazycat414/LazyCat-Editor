using LazyCat.Core;
using LazyCat.Core.Multilingual;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace LazyCat.Editor.Controls
{
    public partial class HelpDocDialog : Window
    {
        private readonly HelpDocDialogViewModel _vm;

        static HelpDocDialog Instance;

        public HelpDocDialog()
        {
            InitializeComponent();
            _vm = new HelpDocDialogViewModel(Dispatcher);
            DataContext = _vm;
            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            await _vm.LoadAsync();
            SearchBox.Focus();
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            _vm.Dispose();
        }

        public static void _Show()
        {
            Instance ??= new HelpDocDialog();
            Instance.Owner = MainWindow.Instance;
            Instance.Show();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            Hide();
            e.Cancel = true;
            return;
            //base.OnClosing(e);
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.Escape && SearchBox.IsKeyboardFocused && !string.IsNullOrEmpty(_vm.SearchText))
            {
                _vm.SearchText = string.Empty;
                e.Handled = true;
            }
        }

        private void ClearSearch_Click(object sender, RoutedEventArgs e)
        {
            _vm.SearchText = string.Empty;
            SearchBox.Focus();
        }

        private void TypeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            DetailScrollViewer.ScrollToTop();
        }

        private void CopyTypeDoc_Click(object sender, RoutedEventArgs e)
        {
            if (_vm.CurrentDetail == null) return;
            TryCopyToClipboard(_vm.CurrentDetail.RawDoc.ToPlainText());
        }

        private void CopySignature_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: HelpMemberItemVm member })
            {
                TryCopyToClipboard(member.DisplayName);
            }
        }

        private void TryCopyToClipboard(string text)
        {
            try
            {
                Clipboard.SetText(text);
                _vm.ShowTransientStatus(LanguageHandler.T(LangKey.Editor_HelpDocDialog_Copied));
            }
            catch
            {
                // 忽略剪贴板短暂被占用导致的异常
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }

    internal sealed class HelpDocDialogViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly string _allNamespaceLabel = LanguageHandler.T(LangKey.Editor_HelpDocDialog_AllNamespaces);
        private readonly DispatcherTimer _searchTimer;
        private readonly DispatcherTimer _statusTimer;

        private IReadOnlyList<HelpTypeDoc> _allDocs = [];
        private bool _isLoading;
        private bool _isUninitialized;
        private bool _isDisposed;

        private string _searchText = "";
        private string _selectedNamespace;
        private bool _showInherited = true;
        private HelpTypeItemVm? _selectedType;
        private HelpTypeDetailVm? _currentDetail;
        private string _footerStatus = "";
        private string _defaultStats = "";

        public ObservableCollection<string> Namespaces { get; } = [];
        public ObservableCollection<HelpTypeItemVm> FilteredTypes { get; } = [];

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText == value) return;
                _searchText = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasSearchText));
                RestartSearchTimer();
            }
        }

        public bool HasSearchText => !string.IsNullOrEmpty(_searchText);

        public string SelectedNamespace
        {
            get => _selectedNamespace;
            set
            {
                if (_selectedNamespace == value) return;
                _selectedNamespace = value;
                OnPropertyChanged();
                ApplyFilter();
            }
        }

        public bool ShowInherited
        {
            get => _showInherited;
            set
            {
                if (_showInherited == value) return;
                _showInherited = value;
                OnPropertyChanged();
                ApplyFilter();
            }
        }

        public HelpTypeItemVm? SelectedType
        {
            get => _selectedType;
            set
            {
                if (ReferenceEquals(_selectedType, value)) return;
                _selectedType = value;
                OnPropertyChanged();
                RebuildCurrentDetail();
            }
        }

        public HelpTypeDetailVm? CurrentDetail
        {
            get => _currentDetail;
            private set
            {
                _currentDetail = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasSelectedDetail));
                OnPropertyChanged(nameof(HasEmptyState));
                OnPropertyChanged(nameof(EmptyMessage));
            }
        }

        public bool HasSelectedDetail => _currentDetail != null && !_isLoading;
        public bool HasEmptyState => !HasSelectedDetail;

        public string EmptyMessage
        {
            get
            {
                if (_isLoading) return LanguageHandler.T(LangKey.Editor_HelpDocDialog_Loading);
                if (_isUninitialized) return LanguageHandler.T(LangKey.Editor_HelpDocDialog_NotInitialized);
                if (FilteredTypes.Count == 0) return LanguageHandler.T(LangKey.Editor_HelpDocDialog_NoResult);
                return LanguageHandler.T(LangKey.Editor_HelpDocDialog_SelectType);
            }
        }

        public string FooterStatus
        {
            get => _footerStatus;
            private set
            {
                if (_footerStatus == value) return;
                _footerStatus = value;
                OnPropertyChanged();
            }
        }

        public HelpDocDialogViewModel(Dispatcher dispatcher)
        {
            _selectedNamespace = _allNamespaceLabel;
            Namespaces.Add(_allNamespaceLabel);

            _searchTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(150)
            };
            _searchTimer.Tick += (_, _) =>
            {
                _searchTimer.Stop();
                ApplyFilter();
            };

            _statusTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
            {
                Interval = TimeSpan.FromSeconds(1.8)
            };
            _statusTimer.Tick += (_, _) =>
            {
                _statusTimer.Stop();
                FooterStatus = _defaultStats;
            };
        }

        public async Task LoadAsync()
        {
            _isLoading = true;
            OnPropertyChanged(nameof(HasSelectedDetail));
            OnPropertyChanged(nameof(HasEmptyState));
            OnPropertyChanged(nameof(EmptyMessage));

            HelpDocCatalog? catalog = HelpDocCatalog.Current;
            if (catalog == null)
            {
                catalog = await Task.Run(HelpDocCatalog.GetOrBuild);
            }

            if (_isDisposed) return;

            _isLoading = false;

            if (catalog == null)
            {
                _isUninitialized = true;
                OnPropertyChanged(nameof(HasSelectedDetail));
                OnPropertyChanged(nameof(HasEmptyState));
                OnPropertyChanged(nameof(EmptyMessage));
                return;
            }

            _allDocs = catalog.Types;

            Namespaces.Clear();
            Namespaces.Add(_allNamespaceLabel);
            foreach (var ns in catalog.Namespaces)
            {
                Namespaces.Add(ns);
            }
            _selectedNamespace = _allNamespaceLabel;
            OnPropertyChanged(nameof(SelectedNamespace));

            ApplyFilter();
        }

        public void ShowTransientStatus(string text)
        {
            _statusTimer.Stop();
            FooterStatus = text;
            _statusTimer.Start();
        }

        private void RestartSearchTimer()
        {
            _searchTimer.Stop();
            _searchTimer.Start();
        }

        private void ApplyFilter()
        {
            var prevXmlId = _selectedType?.Doc.XmlTypeId;
            var keyword = _searchText.Trim();
            var filterAllNs = string.IsNullOrEmpty(_selectedNamespace) || _selectedNamespace == _allNamespaceLabel;

            FilteredTypes.Clear();
            HelpTypeItemVm? toSelect = null;

            foreach (var doc in _allDocs)
            {
                if (!filterAllNs && !string.Equals(doc.Namespace, _selectedNamespace, StringComparison.Ordinal))
                    continue;

                if (string.IsNullOrEmpty(keyword))
                {
                    var item = new HelpTypeItemVm(doc, 0);
                    FilteredTypes.Add(item);
                    if (prevXmlId != null && doc.XmlTypeId == prevXmlId)
                        toSelect = item;
                    continue;
                }

                var typeMatched = Contains(doc.DisplayName, keyword)
                                  || Contains(doc.XmlTypeId, keyword)
                                  || Contains(doc.Name, keyword)
                                  || Contains(doc.Summary, keyword)
                                  || Contains(doc.Remarks, keyword);

                var memberMatchCount = CountMatchedMembers(doc, keyword, _showInherited);
                if (!typeMatched && memberMatchCount == 0)
                    continue;

                var matchedItem = new HelpTypeItemVm(doc, memberMatchCount);
                FilteredTypes.Add(matchedItem);
                if (prevXmlId != null && doc.XmlTypeId == prevXmlId)
                    toSelect = matchedItem;
            }

            _defaultStats = string.Format(
                LanguageHandler.T(LangKey.Editor_HelpDocDialog_Stats),
                _allDocs.Count,
                FilteredTypes.Count);
            if (!_statusTimer.IsEnabled)
                FooterStatus = _defaultStats;

            SelectedType = toSelect ?? FilteredTypes.FirstOrDefault();
            OnPropertyChanged(nameof(HasEmptyState));
            OnPropertyChanged(nameof(EmptyMessage));
        }

        private void RebuildCurrentDetail()
        {
            CurrentDetail = _selectedType != null
                ? new HelpTypeDetailVm(_selectedType.Doc, _searchText.Trim(), _showInherited)
                : null;
        }

        private static int CountMatchedMembers(HelpTypeDoc doc, string keyword, bool showInherited)
        {
            int count = 0;
            count += CountInList(doc.Fields, keyword, showInherited);
            count += CountInList(doc.Properties, keyword, showInherited);
            count += CountInList(doc.Events, keyword, showInherited);
            count += CountInList(doc.Methods, keyword, showInherited);
            return count;
        }

        private static int CountInList(IReadOnlyList<HelpMemberDoc> list, string keyword, bool showInherited)
        {
            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (!showInherited && m.IsInherited) continue;
                if (MatchesMember(m, keyword)) count++;
            }
            return count;
        }

        internal static bool MatchesMember(HelpMemberDoc m, string keyword)
        {
            if (string.IsNullOrEmpty(keyword)) return false;

            if (Contains(m.DisplayName, keyword)
                || Contains(m.Signature, keyword)
                || Contains(m.Name, keyword)
                || Contains(m.Summary, keyword)
                || Contains(m.Remarks, keyword)
                || Contains(m.Returns, keyword))
            {
                return true;
            }

            for (int i = 0; i < m.Params.Count; i++)
            {
                var p = m.Params[i];
                if (Contains(p.Name, keyword) || Contains(p.Desc, keyword))
                    return true;
            }

            return false;
        }

        private static bool Contains(string? source, string keyword)
            => !string.IsNullOrEmpty(source) && source.Contains(keyword, StringComparison.OrdinalIgnoreCase);

        public void Dispose()
        {
            _isDisposed = true;
            _searchTimer.Stop();
            _statusTimer.Stop();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    internal sealed class HelpTypeItemVm
    {
        public HelpTypeDoc Doc { get; }
        public string DisplayName => Doc.DisplayName;
        public string Subtitle { get; }
        public bool HasSubtitle => !string.IsNullOrEmpty(Subtitle);
        public int MatchCount { get; }
        public bool HasMatchCount => MatchCount > 0;

        public HelpTypeItemVm(HelpTypeDoc doc, int matchCount)
        {
            Doc = doc;
            MatchCount = matchCount;
            Subtitle = !string.IsNullOrEmpty(doc.Name) ? doc.Name : doc.Namespace;
        }
    }

    internal sealed class HelpTypeDetailVm
    {
        public HelpTypeDoc RawDoc { get; }
        public string DisplayName => RawDoc.DisplayName;
        public string XmlTypeId => RawDoc.XmlTypeId;
        public string Name => RawDoc.Name;
        public bool HasName => !string.IsNullOrEmpty(RawDoc.Name);
        public string Namespace => RawDoc.Namespace;
        public bool HasNamespace => !string.IsNullOrEmpty(RawDoc.Namespace);
        public string InheritLine { get; }
        public bool HasInheritLine => !string.IsNullOrEmpty(InheritLine);
        public string SummaryOrDefault { get; }
        public string Remarks => RawDoc.Remarks;
        public bool HasRemarks => !string.IsNullOrEmpty(RawDoc.Remarks);

        public IReadOnlyList<HelpMemberItemVm> Fields { get; }
        public IReadOnlyList<HelpMemberItemVm> Properties { get; }
        public IReadOnlyList<HelpMemberItemVm> Events { get; }
        public IReadOnlyList<HelpMemberItemVm> Methods { get; }

        public bool HasFields => Fields.Count > 0;
        public bool HasProperties => Properties.Count > 0;
        public bool HasEvents => Events.Count > 0;
        public bool HasMethods => Methods.Count > 0;

        public HelpTypeDetailVm(HelpTypeDoc doc, string keyword, bool showInherited)
        {
            RawDoc = doc;
            InheritLine = doc.BaseChain.Count > 1
                ? $"{LanguageHandler.T(LangKey.XmlDoc_Inherit)}: {string.Join(" -> ", doc.BaseChain)}"
                : "";
            SummaryOrDefault = string.IsNullOrEmpty(doc.Summary)
                ? LanguageHandler.T(LangKey.XmlDoc_NoSummary)
                : doc.Summary;

            Fields = BuildList(doc.Fields, keyword, showInherited);
            Properties = BuildList(doc.Properties, keyword, showInherited);
            Events = BuildList(doc.Events, keyword, showInherited);
            Methods = BuildList(doc.Methods, keyword, showInherited);
        }

        private static List<HelpMemberItemVm> BuildList(IReadOnlyList<HelpMemberDoc> src, string keyword, bool showInherited)
        {
            var list = new List<HelpMemberItemVm>(src.Count);
            foreach (var m in src)
            {
                if (!showInherited && m.IsInherited) continue;
                var matched = !string.IsNullOrEmpty(keyword) && HelpDocDialogViewModel.MatchesMember(m, keyword);
                list.Add(new HelpMemberItemVm(m, matched));
            }
            return list;
        }
    }

    internal sealed class HelpMemberItemVm
    {
        public string DisplayName { get; }
        public string Name { get; }
        public bool HasName => !string.IsNullOrEmpty(Name);
        public string Summary { get; }
        public bool HasSummary => !string.IsNullOrEmpty(Summary);
        public string SummaryOrNone { get; }
        public string Remarks { get; }
        public bool HasRemarks => !string.IsNullOrEmpty(Remarks);
        public string Returns { get; }
        public bool HasReturns => !string.IsNullOrEmpty(Returns);
        public bool HasOverrideTag { get; }
        public string SourceTagText { get; }
        public bool HasSourceTag => !string.IsNullOrEmpty(SourceTagText);
        public bool IsMatched { get; }
        public IReadOnlyList<HelpParamItemVm> Params { get; }
        public bool HasParams => Params.Count > 0;

        public HelpMemberItemVm(HelpMemberDoc doc, bool isMatched)
        {
            DisplayName = doc.DisplayName;
            Name = doc.Name;
            Summary = doc.Summary;
            SummaryOrNone = string.IsNullOrEmpty(doc.Summary)
                ? LanguageHandler.T(LangKey.XmlDoc_None)
                : doc.Summary;
            Remarks = doc.Remarks;
            Returns = doc.Returns;
            HasOverrideTag = doc.IsOverride;
            SourceTagText = doc.SourceTypeName != null
                ? $"{LanguageHandler.T(LangKey.XmlDoc_BaseClass)}: {doc.SourceTypeName}"
                : "";
            IsMatched = isMatched;
            Params = doc.Params.Select(p => new HelpParamItemVm(p)).ToList();
        }
    }

    internal sealed class HelpParamItemVm
    {
        public string Name { get; }
        public string DescOrDefault { get; }

        public HelpParamItemVm(HelpParamDoc p)
        {
            Name = p.Name;
            DescOrDefault = string.IsNullOrEmpty(p.Desc)
                ? LanguageHandler.T(LangKey.XmlDoc_NoDesc)
                : p.Desc;
        }
    }
}