using LazyCat.Editor.Controls;
using LazyCat.Editor.ViewModel;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor
{

    abstract public class MenuVM : ViewModelBase
    {
        //临时
        public object Data { get; set; }

        public ICommand Command { get; set; }

        abstract public string Header { get; }

        virtual public Visibility Visible => Visibility.Visible;

        public MenuVM()
        {
            Command = new RelayCommand(OnClick);
        }

        abstract protected void OnClick(object data);

        public List<MenuVM> Children { get; set; } = new List<MenuVM>();
    }


    internal class SeparatorVM : MenuVM
    {
        public override string Header => "";

        protected override void OnClick(object data)
        {

        }
    }

    internal class SubMenuVM : MenuVM
    {
        public override string Header => SubTitle;

        public string SubTitle { get; set; }

        protected override void OnClick(object data)
        {

        }
    }


}
