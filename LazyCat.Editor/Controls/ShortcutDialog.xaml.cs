using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Settings;
using LazyCat.Implement;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Xml.Linq;
using CKey = LazyCat.Core.Key;
using SKey = System.Windows.Input.Key;

namespace LazyCat.Editor.Controls
{
    public partial class ShortcutDialog : Window, INotifyPropertyChanged
    {

        private ShortcutSetting _setting = new();
        private readonly ShortcutSetting _defaultSetting = new();

        private readonly List<ShortcutItemVM> _allItems = [];

        public ObservableCollection<ShortcutCategoryVM> Categories { get; } = [];
        public ObservableCollection<ShortcutItemVM> FilteredItems { get; } = [];

        private ShortcutCategoryVM? _selectedCategory;
        public ShortcutCategoryVM? SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                if (_selectedCategory == value) return;
                _selectedCategory = value;
                OnPropertyChanged();
                ApplyFilter();
            }
        }

        private string _searchText = string.Empty;
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText == value) return;
                _searchText = value;
                OnPropertyChanged();
                ApplyFilter();
            }
        }

        public ShortcutDialog()
        {
            InitializeComponent();
            DataContext = this;
            Loaded += ShortcutDialog_Loaded;
        }

        private void ShortcutDialog_Loaded(object sender, RoutedEventArgs e)
        {
            LoadSettingFromDB();
            BuildByReflection();
            CheckConflicts();
            ApplyFilter();
        }

        private void LoadSettingFromDB()
        {
            _setting = DB.Settings.Get<ShortcutSetting>();
        }

        /// <summary>
        /// 直接反射 ShortcutSetting 生成分类与条目，不用 GetEPS
        /// </summary>
        private void BuildByReflection()
        {
            _allItems.Clear();
            Categories.Clear();

            var allCategory = new ShortcutCategoryVM { Name = T(LangKey.Editor_ShortcutDialog_All), IsAll = true };
            Categories.Add(allCategory);

            var rootProps = typeof(ShortcutSetting).GetProperties(BindingFlags.Public | BindingFlags.Instance);

            foreach (var prop in rootProps)
            {
                if (!prop.CanRead || !prop.CanWrite) continue;

                // 情况1：直接挂在 ShortcutSetting 上的 KeyShortcut 属性
                if (prop.PropertyType == typeof(KeyShortcut))
                {
                    string catName = T(LangKey.Editor_ShortcutDialog_General);
                    EnsureCategory(catName);
                    AddItem(catName, _setting, _defaultSetting, prop);
                    continue;
                }

                // 情况2：分组子对象（例如 GeneralShortcuts / ViewportShortcuts / Other）
                if (prop.PropertyType.IsClass && prop.PropertyType != typeof(string))
                {
                    var groupObj = prop.GetValue(_setting);
                    if (groupObj == null)
                    {
                        groupObj = Activator.CreateInstance(prop.PropertyType);
                        prop.SetValue(_setting, groupObj);
                    }

                    var defaultGroupObj = prop.GetValue(_defaultSetting)
                        ?? Activator.CreateInstance(prop.PropertyType);

                    if (groupObj == null || defaultGroupObj == null) continue;

                    var catName = GetFriendlyName(prop);
                    EnsureCategory(catName);

                    var subProps = prop.PropertyType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
                    foreach (var subProp in subProps)
                    {
                        if (subProp.PropertyType == typeof(KeyShortcut) && subProp.CanRead && subProp.CanWrite)
                        {
                            AddItem(catName, groupObj, defaultGroupObj, subProp);
                        }
                    }
                }
            }

            SelectedCategory = allCategory;
        }

        private void EnsureCategory(string name)
        {
            if (Categories.All(c => c.Name != name))
            {
                Categories.Add(new ShortcutCategoryVM { Name = name });
            }
        }

        private void AddItem(string categoryName, object targetObj, object defaultObj, PropertyInfo prop)
        {
            var current = (KeyShortcut)prop.GetValue(targetObj)!;
            var def = (KeyShortcut)prop.GetValue(defaultObj)!;

            _allItems.Add(new ShortcutItemVM
            {
                CategoryName = categoryName,
                DisplayName = GetFriendlyName(prop),
                TargetObject = targetObj,
                Property = prop,
                DefaultValue = def,
                Value = current
            });
        }

        #region XML <name> 注释读取


        private static string GetFriendlyName(PropertyInfo m) => T($"P:{m.DeclaringType.FullName}.{m.Name}");

        #endregion

        private void ApplyFilter()
        {
            FilteredItems.Clear();
            var keyword = SearchText?.Trim() ?? string.Empty;

            foreach (var item in _allItems)
            {
                if (SelectedCategory is { IsAll: false } && item.CategoryName != SelectedCategory.Name)
                    continue;

                if (!string.IsNullOrEmpty(keyword))
                {
                    bool matchName = item.DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase);
                    bool matchKey = item.Value.ToString().Contains(keyword, StringComparison.OrdinalIgnoreCase);
                    if (!matchName && !matchKey) continue;
                }

                FilteredItems.Add(item);
            }
        }

        private void CheckConflicts()
        {
            var groups = _allItems
                .Where(x => !x.Value.IsEmpty)
                .GroupBy(x => x.Value)
                .Where(g => g.Count() > 1)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var item in _allItems)
            {
                if (!item.Value.IsEmpty && groups.TryGetValue(item.Value, out var conflictList))
                {
                    var others = conflictList
                        .Where(x => x != item)
                        .Select(x => $"[{x.CategoryName}] {x.DisplayName}");
                    item.SetConflict(true, $"{T(LangKey.Editor_ShortcutDialog_ConflictTooltip)}\n{string.Join("\n", others)}");
                }
                else
                {
                    item.SetConflict(false, null);
                }
            }
        }

        private void SaveSetting()
        {

            DB.Settings.Set(_setting, true);
            (_setting as ISetting)?.OnUpdate();
        }

        #region 按键录制逻辑

        private void HotkeyBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is TextBox tb && tb.DataContext is ShortcutItemVM vm)
            {
                vm.StartRecording();
                tb.Focus();
                e.Handled = true;
            }
        }

        private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (sender is not TextBox tb || tb.DataContext is not ShortcutItemVM vm || !vm.IsRecording)
                return;

            e.Handled = true;

            var key = e.Key == SKey.System ? e.SystemKey : e.Key;
            if (key == SKey.ImeProcessed) key = e.ImeProcessedKey;

            // Esc 取消录制
            if (key == SKey.Escape)
            {
                vm.CancelRecording();
                Keyboard.ClearFocus();
                return;
            }

            var mods = EEM.GetCurrentModifiers();

            // 如果只按了修饰键，显示中间态（如 "Ctrl+..."）但不结束录制
            if (EEM.IsModifierKey(key))
            {
                vm.UpdateRecordingPreview(mods);
                return;
            }

            if (EEM.TryConvertKey(key, out var keyCode))
            {
                vm.CommitRecording(new KeyShortcut(mods, keyCode));
                CheckConflicts();
                SaveSetting();
                Keyboard.ClearFocus();
            }
        }

        private void HotkeyBox_PreviewKeyUp(object sender, KeyEventArgs e)
        {
            if (sender is TextBox tb && tb.DataContext is ShortcutItemVM vm && vm.IsRecording)
            {
                vm.UpdateRecordingPreview(EEM.GetCurrentModifiers());
                e.Handled = true;
            }
        }

        private void HotkeyBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is TextBox tb && tb.DataContext is ShortcutItemVM vm && vm.IsRecording)
            {
                vm.CancelRecording();
            }
        }


        #endregion

        #region 按钮事件

        private void ClearItem_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is ShortcutItemVM vm)
            {
                vm.CommitRecording(KeyShortcut.Empty);
                CheckConflicts();
                SaveSetting();
            }
        }

        private void ResetItem_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is ShortcutItemVM vm)
            {
                vm.CommitRecording(vm.DefaultValue);
                CheckConflicts();
                SaveSetting();
            }
        }

        private void ResetAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _allItems)
            {
                item.CommitRecording(item.DefaultValue);
            }
            CheckConflicts();
            SaveSetting();
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        #endregion

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class ShortcutCategoryVM
    {
        public string Name { get; set; } = string.Empty;
        public bool IsAll { get; set; }
    }

    public class ShortcutItemVM : INotifyPropertyChanged
    {
        public string CategoryName { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public required object TargetObject { get; set; }
        public required PropertyInfo Property { get; set; }
        public KeyShortcut DefaultValue { get; set; }

        private KeyShortcut _value;
        public KeyShortcut Value
        {
            get => _value;
            set
            {
                _value = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayShortcut));
                OnPropertyChanged(nameof(IsModified));
            }
        }

        private bool _isRecording;
        public bool IsRecording
        {
            get => _isRecording;
            private set
            {
                _isRecording = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayShortcut));
            }
        }

        private string? _recordingPreview;

        public bool IsModified => Value != DefaultValue;

        public string DisplayShortcut => IsRecording
            ? (_recordingPreview ?? T(LangKey.Editor_ShortcutDialog_PressKey))
            : Value.ToString();

        private bool _hasConflict;
        public bool HasConflict
        {
            get => _hasConflict;
            private set
            {
                _hasConflict = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ConflictVisibility));
            }
        }

        private string? _conflictTooltip;
        public string? ConflictTooltip
        {
            get => _conflictTooltip;
            private set { _conflictTooltip = value; OnPropertyChanged(); }
        }

        public Visibility ConflictVisibility => HasConflict ? Visibility.Visible : Visibility.Collapsed;

        public void StartRecording()
        {
            _recordingPreview = null;
            IsRecording = true;
        }

        public void UpdateRecordingPreview(LModifierKeys mods)
        {
            if (mods == LModifierKeys.None)
            {
                _recordingPreview = T(LangKey.Editor_ShortcutDialog_PressKey);
            }
            else
            {
                var p = "";
                if (mods.HasFlag(LModifierKeys.Control)) p += "Ctrl+";
                if (mods.HasFlag(LModifierKeys.Shift)) p += "Shift+";
                if (mods.HasFlag(LModifierKeys.Alt)) p += "Alt+";
                _recordingPreview = p + "...";
            }
            OnPropertyChanged(nameof(DisplayShortcut));
        }

        public void CommitRecording(KeyShortcut newValue)
        {
            IsRecording = false;
            _recordingPreview = null;
            Value = newValue;
            Property.SetValue(TargetObject, newValue);
        }

        public void CancelRecording()
        {
            IsRecording = false;
            _recordingPreview = null;
        }

        public void SetConflict(bool conflict, string? tooltip)
        {
            HasConflict = conflict;
            ConflictTooltip = tooltip;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}