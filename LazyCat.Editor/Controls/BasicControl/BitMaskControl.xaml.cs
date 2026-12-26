using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// BitMaskControl.xaml 的交互逻辑
    /// </summary>
    public partial class BitMaskControl : UserControl
    {
        public BitMaskControl()
        {
            InitializeComponent();

            this.Loaded += BitMaskControl_Loaded;
        }

        private void BitMaskControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (BitItems.Count == 0) 
            {
                InitializeBits();
            }
        }

        public static readonly DependencyProperty BatchableProperty = DependencyProperty.Register(nameof(Batchable), typeof(bool), typeof(BitMaskControl), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public bool Batchable
        {
            get => (bool)GetValue(BatchableProperty);
            set => SetValue(BatchableProperty, value);
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register("Value", typeof(uint), typeof(BitMaskControl), new FrameworkPropertyMetadata(0u, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public static readonly DependencyProperty BitCountProperty = DependencyProperty.Register("BitCount", typeof(int), typeof(BitMaskControl),new PropertyMetadata(20, OnBitCountChanged));


        public int BitCount
        {
            get => (int)GetValue(BitCountProperty);
            set => SetValue(BitCountProperty, value);
        }

        public uint Value
        {
            get => (uint)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        // 内部显示的列表
        public ObservableCollection<BitItem> BitItems { get; set; } = new ObservableCollection<BitItem>();

        // --- 修改 InitializeBits ---
        private void InitializeBits()
        {
            BitItems.Clear(); // 清空旧数据
            for (int i = 0; i < BitCount; i++)
            {
                var item = new BitItem { Index = i, Name = $"Layer {i}" };
                item.PropertyChanged += OnBitItemChanged;
                BitItems.Add(item);
            }

            // 如果 itemsControl 还没初始化（比如在构造函数调用时），需要判空
            if (itemsControl != null && itemsControl.ItemsSource == null)
            {
                itemsControl.ItemsSource = BitItems;
            }

            // 可选：确保重新生成后同步一下当前 Value 的状态
            SyncBitsFromValue();
        }

        private static void OnBitCountChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var ctrl = (BitMaskControl)d;
            ctrl.InitializeBits();
        }


        private void SyncBitsFromValue()
        {
            uint val = Value;
            foreach (var item in BitItems)
            {
                bool isSet = (val & (1u << item.Index)) != 0;
                item.IsInternalUpdate = true;
                item.IsChecked = isSet;
                item.IsInternalUpdate = false;
            }
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var ctrl = (BitMaskControl)d;
            ctrl.SyncBitsFromValue();
        }

        private void OnBitItemChanged(object sender, PropertyChangedEventArgs e)
        {
            var item = (BitItem)sender;
            if (e.PropertyName == nameof(BitItem.IsChecked) && !item.IsInternalUpdate)
            {
                uint currentVal = Value;
                if (item.IsChecked)
                    currentVal |= (1u << item.Index); // 置 1
                else
                    currentVal &= ~(1u << item.Index); // 置 0
                Value = currentVal;
            }
        }
    }

    public class BitItem : INotifyPropertyChanged
    {
        public int Index { get; set; }
        public string Name { get; set; }

        public int ShowIndex => Index + 1;

        private bool _isChecked;
        public bool IsChecked
        {
            get => _isChecked;
            set { _isChecked = value; OnPropertyChanged(nameof(IsChecked)); }
        }

        public bool IsInternalUpdate { get; set; } // 防止循环触发

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

