using LazyCat.Core.Dto;
using LazyCat.Editor.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace LazyCat.Editor.ViewModel
{


    public abstract class ViewModelBase : INotifyPropertyChanged
    {

        [MethodImpl(methodImplOptions: MethodImplOptions.AggressiveInlining)]
        virtual public void OnNeedUpdate() { }

        public ViewModelBase()
        {

        }

        protected bool IsInternalUpdate;

        protected void OnPropertyChanged([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public event PropertyChangedEventHandler? PropertyChanged;

    }
}
