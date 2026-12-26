using LazyCat.Core;
using LazyCat.Editor.Controls;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace LazyCat.Editor.ViewModel
{


    public class Wrapper<T>
    {
        public T Content;
    }


    public delegate void UpdateRemoteAction(EPNP epnp);


    public class EPNP : INotifyPropertyChanged, IDisposable, IEPNPTrigger
    {
        public EPNP(EPData kv)
        {
            Update(kv, false);

            Name = GetName();

            Tip = GetTip();
        }

        string GetName()
        {
            if (string.IsNullOrEmpty(data.lan_key)) return data.name;

            return T(data.lan_key);
        }

        string GetTip()
        {
            if (string.IsNullOrEmpty(data.lan_key)) return data.name;

            var n = T(data.lan_key);

            if (TT(data.lan_key, out var tip))
            {
                if (!string.IsNullOrEmpty(tip))
                {
                    n = $"{n}\r\n{tip}";
                }
            }

            //if (TT(data.lan_key + "_TIP", out var tip))
            //{
            //    if (!string.IsNullOrEmpty(tip))
            //    {
            //        n = $"{n}\r\n{tip}";
            //    }
            //}

            return n;
        }

        internal EPData data;

        DateTime _lastLocalEditTime = DateTime.MinValue;

        TimeSpan ProtectionInterval
        {
            get
            {
                if(data is ResEPData)
                {
                    return TimeSpan.Zero;
                }
               
                return TimeSpan.FromMilliseconds(300);
            }
        }

        public string Name { get; private set; }

        public string Tip { get; private set; }

        public EPType EPType => data.eptype;

        public string Type => data.type;

        public bool TooBig => data.too_big;

        public bool IsEnabled => !data.read_only;

        public bool IsReadOnly => data.read_only;


        public int DecimalPlaces => data.decimal_places;

        public string Header => Name;

        public string Thumbnail
        {
            get
            {
                if (data is ResEPData rep)
                {
                    return rep.thum;
                }

                return string.Empty;
            }
        }

        public string ResName
        {
            get
            {
                if (data is ResEPData rep)
                {
                    return rep.res_name;
                }

                return string.Empty;
            }
        }

        public ResourceType ResourceType
        {
            get
            {
                if (data is ResEPData rep)
                {
                    return rep.rt;
                }

                return default;
            }
        }

        public object? GetDefaultValue() => data.dv?.Value;

        public string Group
        {
            get
            {
                if (data is GroupEPData rep)
                {
                    return rep.group;
                }

                return string.Empty;
            }
        }

        public float Minimum
        {
            get
            {
                if (data is RangeEPData rep)
                {
                    return rep.min;
                }

                return default;
            }
        }

        public float Maximum
        {
            get
            {
                if (data is RangeEPData rep)
                {
                    return rep.max;
                }

                return default;
            }
        }

        public int BitCount
        {
            get
            {
                if (data is BitMaskEPData rep)
                {
                    return rep.bit_count;
                }

                return default;
            }
        }


        public string DictName { get; set; }

        public bool Snap
        {
            get => _Snap;

            set
            {
                _Snap = value;
            }
        }

        bool _Snap = true;


        public bool Save { get; set; } = true;

        public bool Batchable { get; set; }

        public ObservableCollection<EPNP> Items { get; set; } = [];

        public bool IsSyncing { get; private set; }

        public Wrapper<UpdateRemoteAction> UpdateRemote = new();

        public void CallChanged()
        {
            OnPropertyChanged(nameof(Value));
        }

        public EPData EPData
        {
            get => data;

            set
            {
                data = value;
                OnPropertyChanged(nameof(Value));
            }
        }

        void Update(EPData kv, bool is_update)
        {
            if (is_update) if (data.Equals(kv)) return;

            this.data = kv;

            OnPropertyChanged(nameof(Value));

            if (kv is DictEPData d)
            {
                EEM.UpdateItem(Items, kv, d.kvs, UpdateRemote);

                OnPropertyChanged(nameof(Items));
            }
            else if (kv is ResEPData resep)
            {
                OnPropertyChanged(nameof(ResName));
                OnPropertyChanged(nameof(Thumbnail));
                OnPropertyChanged(nameof(ResourceType));
            }
            else if (kv is RangeEPData rep)
            {
                OnPropertyChanged(nameof(Minimum));
                OnPropertyChanged(nameof(Maximum));
            }
            else if (kv is BitMaskEPData bep)
            {
                OnPropertyChanged(nameof(BitCount));
            }
            else if (kv is GroupEPData gep)
            {
                OnPropertyChanged(nameof(Group));

                EEM.UpdateItem(Items, kv, gep.kvs, UpdateRemote);
                OnPropertyChanged(nameof(Items));
            }
            else if(kv is FunCellEPData ep)
            {
                Command = new RelayCommand(Call);
            }
        }

        void Call(object obj)
        {
            OnPropertyChanged(nameof(Value));
        }
        

        public string Yaml
        {
            get => EEM.ToYaml(data.GetValue());

            set
            {
                try
                {
                    data.SetValue(EEM.FromYaml(value, data.type), data.type);
                }
                catch (Exception ex)
                {
                    GlobalLogger.Error(ex, 1545);
                }

                OnPropertyChanged(nameof(Yaml));
            }
        }

        public object Value
        {
            get
            {
                if (data == null)
                {
                    return null;
                }

                return data.GetValue();
            }

            set
            {
                if (data.read_only) return;

                _lastLocalEditTime = DateTime.Now;

                data.SetValue(value, data.to.Type);

                OnPropertyChanged(nameof(Value));
            }
        }

        public void UpdateValueFromRemote(EPData epdata,bool log=false)
        {
            IsSyncing = true;

            try
            {
                // 核心逻辑：如果在保护期内，则跳过远程更新
                if (DateTime.Now - _lastLocalEditTime < ProtectionInterval)
                {
                    // 进阶优化：如果拉取到的值已经和本地修改后的值一致了，可以提前解除锁定
                    if (data.Equals(epdata))
                    {
                        _lastLocalEditTime = DateTime.MinValue;
                    }

                    return; // 屏蔽覆盖
                }

                Update(epdata, true);

            }
            finally
            {
                IsSyncing = false;
            }

        }

        public ICommand Command { get; set; }


        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string name = null)
        {   
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

            if (!IsSyncing && data?.read_only == false)
            {
                UpdateRemote?.Content?.Invoke(this);
            }
        }

        public void Dispose()
        {
            PropertyChanged = null;
            UpdateRemote = null;
        }
    }
}
