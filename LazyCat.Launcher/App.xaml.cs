using System.Windows;

namespace LazyCat.Launcher
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            XmlDocReader.Init(["LazyCat.Launcher.xml"]);
        }
    }

}
