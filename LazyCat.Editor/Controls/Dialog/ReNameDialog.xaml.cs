using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// ReNameDialog.xaml 的交互逻辑
    /// </summary>
    public partial class ReNameDialog : Window
    {
        // 获取或设置最终输入的名称
        public string NewName { get; set; }

        public ReNameDialog(string initialName)
        {
            InitializeComponent();

            // 初始化显示名称
            InputTextBox.Text = initialName;
            NewName = initialName;

            // 窗口加载后自动聚焦并全选
            Loaded += (s, e) =>
            {
                InputTextBox.Focus();
                InputTextBox.SelectAll();
            };
        }

        private void InputTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                // 按下回车，保存并关闭
                NewName = InputTextBox.Text;
                this.DialogResult = true;
                this.Close();
            }
            else if (e.Key == Key.Escape)
            {
                // 按下ESC，放弃修改
                this.DialogResult = false;
                this.Close();
            }
        }

        private void InputTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // 可选逻辑：如果点击对话框外，自动关闭（类似重命名文件的体验）
            // this.Close(); 
        }

    }
}
