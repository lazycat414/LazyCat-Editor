using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Graphic;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;

namespace LazyCat.Editor.Controls
{
    public class ExportFileNode : INotifyPropertyChanged, IRTNode
    {
        private string _name;
        private string _filePath;
        private bool _isDir;
        private bool? _isChecked = false; // 支持 Nullable 三态
        private ResourceType _rt;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public string FilePath
        {
            get => _filePath;
            set { _filePath = value; OnPropertyChanged(); }
        }

        public bool IsDir
        {
            get => _isDir;
            set { _isDir = value; OnPropertyChanged(); }
        }

        public ExportFileNode Parent { get; set; }

        public ResourceType RT
        {
            get => _rt;
            set { _rt = value; OnPropertyChanged(); }
        }


        public ObservableCollection<ExportFileNode> Children { get; } = new ObservableCollection<ExportFileNode>();

        // 联动逻辑核心：设置状态时向下和向上递归更新
        public bool? IsChecked
        {
            get => _isChecked;
            set => SetIsChecked(value, true, true);
        }

        private void SetIsChecked(bool? value, bool updateChildren, bool updateParent)
        {
            if (value == _isChecked) return;

            _isChecked = value;
            OnPropertyChanged(nameof(IsChecked));

            // 1. 向下传递：如果是目录且用户改变了状态，同步所有子节点
            if (updateChildren && _isChecked.HasValue && IsDir)
            {
                foreach (var child in Children)
                {
                    child.SetIsChecked(_isChecked, true, false);
                }
            }

            // 2. 向上反馈：更新父节点的状态
            if (updateParent && Parent != null)
            {
                Parent.VerifyCheckedState();
            }
        }

        // 校验并更新父节点的状态
        private void VerifyCheckedState()
        {
            bool? state = null;
            for (int i = 0; i < Children.Count; ++i)
            {
                bool? current = Children[i].IsChecked;
                if (i == 0)
                {
                    state = current;
                }
                else if (state != current)
                {
                    state = null; // 如果子节点状态不一致，父节点设为半选（Indeterminate）
                    break;
                }
            }

            SetIsChecked(state, false, true);
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
