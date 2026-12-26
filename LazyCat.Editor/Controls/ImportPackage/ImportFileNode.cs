using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.EditorImplement;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LazyCat.Editor.Controls
{



    public class ImportFileNode : INotifyPropertyChanged, IRTNode
    {
        private string _name;
        private bool _isDir;
        private bool? _isChecked = true; // 导入时默认全选，可自行调整为 false

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public bool IsDir
        {
            get => _isDir;
            set { _isDir = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// 叶子节点对应的包内资源数据，文件夹节点此项为 null
        /// </summary>
        public ResInfo PackageData { get; set; }

        public ImportFileNode Parent { get; set; }

         

        public ObservableCollection<ImportFileNode> Children { get; } = new ObservableCollection<ImportFileNode>();

        public bool? IsChecked
        {
            get => _isChecked;
            set => SetIsChecked(value, true, true);
        }

        ResourceType IRTNode.RT => PackageData.rt;

        private void SetIsChecked(bool? value, bool updateChildren, bool updateParent)
        {
            if (value == _isChecked) return;

            _isChecked = value;
            OnPropertyChanged(nameof(IsChecked));

            // 向下传递：勾选/取消勾选整个文件夹下的所有子项
            if (updateChildren && _isChecked.HasValue && IsDir)
            {
                foreach (var child in Children)
                {
                    child.SetIsChecked(_isChecked, true, false);
                }
            }

            // 向上反馈：更新父文件夹的半选/全选状态
            if (updateParent && Parent != null)
            {
                Parent.VerifyCheckedState();
            }
        }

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
                    state = null; // 半选状态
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