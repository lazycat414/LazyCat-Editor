using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    public class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Predicate<object> _canExecute;

        // 构造函数
        public RelayCommand(Action<object> execute, Predicate<object> canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;

        }

        // 是否可以执行（比如没有选中物体时，删除按钮是灰色的）
        public bool CanExecute(object parameter) => _canExecute == null || _canExecute(parameter);

        // 执行逻辑
        public void Execute(object parameter) => _execute(parameter);

        // 当 CanExecute 状态变化时，通知 UI 刷新按钮的 禁用/启用 状态
        public event EventHandler CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }
    }
}
