using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using Path = System.IO.Path;

namespace LazyCat.Launcher
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public ObservableCollection<ProjectInfo> Projects { get; set; } = [];

        public MainWindow()
        {
            InitializeComponent();
            LoadProjects();
            ProjectListBox.ItemsSource = Projects;
        }

        private static string GetText(LangKey key) => XmlDocReader.T(key);

        private void LoadProjects()
        {
            var pros = ConfigManager.LoadProjects();

            Projects = new ObservableCollection<ProjectInfo>(pros);

        }

        // 处理“打开项目”点击
        private void BtnOpen_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var project = btn.Tag as ProjectInfo;

            if (project != null)
            {
                LaunchEditor(project);
            }
        }

        private void LaunchEditor(ProjectInfo project)
        {
            // Debugger.Launch();

            try
            {
#if DEBUG
                string editorExe = @"E:\VSProjects\LazyCat\LazyCat-Editor\LazyCat.Editor\bin\Debug\net10.0-windows\LazyCat.Editor.exe";
#else
                string editorExe = @"Editor\LazyCat.Editor.exe";
#endif

                var fi = new FileInfo(editorExe);

                if (!fi.Exists)
                {
                    MessageBox.Show(string.Format(GetText(LangKey.MainWindow_Error_EditorNotFound), editorExe));
                    return;
                }

                var p = Path.Combine(project.ProjectPath, project.ProjectName + ".csproj");

                var startInfo = new ProcessStartInfo
                {
                    FileName = fi.FullName,
                    Arguments = $"\"{p}\"",
                    // 设为 true 让系统使用 Shell 启动（独立 GUI 进程）
                    UseShellExecute = true,
                    // 必须为 false，否则编辑器界面不会显示
                    CreateNoWindow = false,
                    WorkingDirectory = Path.GetDirectoryName(fi.FullName)
                };

                using var readyEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "LazyCat_Editor_Ready_Signal");

                Process process = Process.Start(startInfo);

                // 最多等待 10 秒，看编辑器有没有发来“我准备好了”的信号
                bool isSuccess = readyEvent.WaitOne(10000);

                if (isSuccess && !process.HasExited)
                {
                    // 编辑器启动成功并通知了 Launcher
                    Application.Current.Shutdown();
                }
                else
                {
                    MessageBox.Show(GetText(LangKey.MainWindow_Error_EditorTimeout));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(GetText(LangKey.MainWindow_Error_LaunchException), ex.Message));
            }
        }

        private void BtnNewProject_Click(object sender, RoutedEventArgs e)
        {
            NewProjectWindow dialog = new();
            dialog.Owner = this; // 设置所有者，窗口居中对齐

            if (dialog.ShowDialog() == true)
            {
                // 获取新创建的项目信息并添加到列表
                var newItem = new ProjectInfo
                {
                    ProjectName = Path.GetFileName(dialog.CreatedProjectPath),
                    ProjectPath = dialog.CreatedProjectPath,
                    LastModified = DateTime.Now
                };

                Projects.Add(newItem);

                ConfigManager.SaveProjects(Projects);

                MessageBox.Show(string.Format(GetText(LangKey.MainWindow_Info_ProjectCreated), newItem.ProjectName));
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {

        }

        private void BtnAddProject_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = GetText(LangKey.MainWindow_AddProjectDialog_Title),
                Filter = "LazyCat Project (*.csproj)|*.csproj",
                Multiselect = false,
                CheckFileExists = true
            };

            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            string csprojPath = dialog.FileName;

            // 1. 校验是否为有效的 LazyCat 项目（不满足则直接拒绝）
            if (!IsValidLazyCatProject(csprojPath, out string errorMsg))
            {
                MessageBox.Show(
                    this,
                    string.Format(GetText(LangKey.MainWindow_Error_InvalidLazyCatProject), errorMsg),
                    GetText(LangKey.MainWindow_Title),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            string projectName = Path.GetFileNameWithoutExtension(csprojPath);
            string projectDir = Path.GetDirectoryName(csprojPath)!;
            string normalizedTarget = NormalizePath(csprojPath);

            // 2. 查重（忽略大小写和末尾斜杠差异）
            bool alreadyExists = Projects.Any(p =>
                !string.IsNullOrWhiteSpace(p.ProjectPath) &&
                !string.IsNullOrWhiteSpace(p.ProjectName) &&
                string.Equals(
                    NormalizePath(Path.Combine(p.ProjectPath, p.ProjectName + ".csproj")),
                    normalizedTarget,
                    StringComparison.OrdinalIgnoreCase));

            if (alreadyExists)
            {
                MessageBox.Show(
                    this,
                    string.Format(GetText(LangKey.MainWindow_Info_ProjectAlreadyExists), projectName),
                    GetText(LangKey.MainWindow_Title),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            // 3. 添加到列表顶部并保存配置
            var newItem = new ProjectInfo
            {
                ProjectName = projectName,
                ProjectPath = projectDir,
                LastModified = DateTime.Now
            };

            Projects.Insert(0, newItem);
            ConfigManager.SaveProjects(Projects);

            MessageBox.Show(
                this,
                string.Format(GetText(LangKey.MainWindow_Info_ProjectAdded), newItem.ProjectName),
                GetText(LangKey.MainWindow_Title),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private static bool IsValidLazyCatProject(string csprojPath, out string errorMessage)
        {
            if (!File.Exists(csprojPath) ||
                !string.Equals(Path.GetExtension(csprojPath), ".csproj", StringComparison.OrdinalIgnoreCase))
            {
                errorMessage = GetText(LangKey.MainWindow_Error_NotCsprojFile);
                return false;
            }

            XDocument doc;
            try
            {
                doc = XDocument.Load(csprojPath);
            }
            catch
            {
                errorMessage = GetText(LangKey.MainWindow_Error_InvalidCsprojXml);
                return false;
            }

            var root = doc.Root;
            if (root == null || !string.Equals(root.Name.LocalName, "Project", StringComparison.OrdinalIgnoreCase))
            {
                errorMessage = GetText(LangKey.MainWindow_Error_InvalidCsprojXml);
                return false;
            }

            // 检查是否引用了 LazyCat（兼容 NuGet 包引用、本地项目引用、DLL 直接引用）
            bool hasPackageRef = root.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference")
                .Any(e =>
                {
                    var include = e.Attribute("Include")?.Value;
                    return string.Equals(include, "LazyCat", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(include, "LazyCat.Base", StringComparison.OrdinalIgnoreCase);
                });

            bool hasProjectRef = root.Descendants()
                .Where(e => e.Name.LocalName == "ProjectReference")
                .Any(e =>
                {
                    var include = e.Attribute("Include")?.Value;
                    if (string.IsNullOrWhiteSpace(include)) return false;
                    var refName = Path.GetFileNameWithoutExtension(include);
                    return string.Equals(refName, "LazyCat", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(refName, "LazyCat.Base", StringComparison.OrdinalIgnoreCase);
                });

            bool hasAssemblyRef = root.Descendants()
                .Where(e => e.Name.LocalName == "Reference")
                .Any(e =>
                {
                    var include = e.Attribute("Include")?.Value;
                    if (string.IsNullOrWhiteSpace(include)) return false;
                    var asmName = include.Split(',')[0].Trim();
                    return string.Equals(asmName, "LazyCat", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(asmName, "LazyCat.Base", StringComparison.OrdinalIgnoreCase);
                });

            if (!hasPackageRef && !hasProjectRef && !hasAssemblyRef)
            {
                errorMessage = GetText(LangKey.MainWindow_Error_MissingLazyCatReference);
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        private static string NormalizePath(string path)
        {
            return Path.GetFullPath(path)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        // 处理“删除项目”点击（仅从最近项目列表中移除）
        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: ProjectInfo project })
            {
                var result = MessageBox.Show(
                    string.Format(GetText(LangKey.MainWindow_Confirm_DeleteProject), project.ProjectName),
                    GetText(LangKey.MainWindow_Confirm_Title),
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    Projects.Remove(project);
                    ConfigManager.SaveProjects(Projects);
                }
            }
        }
    }
}