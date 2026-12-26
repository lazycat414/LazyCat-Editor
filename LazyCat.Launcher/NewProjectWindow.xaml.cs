using Microsoft.Win32;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using Path = System.IO.Path;

namespace LazyCat.Launcher
{
    /// <summary>
    /// NewProjectWindow.xaml 的交互逻辑
    /// </summary>
    public partial class NewProjectWindow : Window
    {
        public NewProjectWindow()
        {
            InitializeComponent();
        }

        private static string GetText(LangKey key) => XmlDocReader.T(key);

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog(); // .NET 6/7/8 环境下可用
            if (dialog.ShowDialog() == true)
            {
                TxtProjectPath.Text = dialog.FolderName;
            }
        }

        public string CreatedProjectPath { get; private set; }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private bool IsValidCSharpProjectName(string name, out string errorMessage)
        {
            // 1. 长度限制（防止路径过长）
            if (name.Length > 100)
            {
                errorMessage = GetText(LangKey.NewProjectWindow_Error_NameTooLong);
                return false;
            }

            // 2. 检查是否包含文件系统非法字符 (如 \ / : * ? " < > | 等)
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                errorMessage = GetText(LangKey.NewProjectWindow_Error_InvalidFileNameChars);
                return false;
            }

            // 3. 检查 Windows 系统保留名称（Windows 中以保留字开头加点也不行，如 CON.App）
            string firstPart = name.Split('.')[0];
            if (WindowsReservedNames.Contains(firstPart))
            {
                errorMessage = string.Format(GetText(LangKey.NewProjectWindow_Error_WindowsReservedName), firstPart);
                return false;
            }

            // 4. 不能以点开头或结尾，不能出现连续的点
            if (name.StartsWith(".") || name.EndsWith(".") || name.Contains(".."))
            {
                errorMessage = GetText(LangKey.NewProjectWindow_Error_InvalidDots);
                return false;
            }

            // 5. 按 '.' 拆分命名空间分段，检查每一段是否符合 C# 标识符规范且不是 C# 关键字
            string[] segments = name.Split('.');
            foreach (string segment in segments)
            {
                // 只允许字母或下划线开头，后跟字母、数字或下划线
                if (!Regex.IsMatch(segment, @"^[a-zA-Z_][a-zA-Z0-9_]*$"))
                {
                    errorMessage = string.Format(GetText(LangKey.NewProjectWindow_Error_InvalidCSharpIdentifier), segment);
                    return false;
                }

                if (CSharpKeywords.Contains(segment))
                {
                    errorMessage = string.Format(GetText(LangKey.NewProjectWindow_Error_CSharpKeyword), segment);
                    return false;
                }
            }

            errorMessage = string.Empty;
            return true;
        }

        private void BtnCreate_Click(object sender, RoutedEventArgs e)
        {
            string projectName = TxtProjectName.Text.Trim();
            string folderPath = TxtProjectPath.Text.Trim();

            if (string.IsNullOrEmpty(projectName) || string.IsNullOrEmpty(folderPath))
            {
                MessageBox.Show(GetText(LangKey.NewProjectWindow_Error_EmptyNameOrPath));
                return;
            }

            if (!IsValidCSharpProjectName(projectName, out string errorMsg))
            {
                MessageBox.Show(string.Format(GetText(LangKey.NewProjectWindow_Error_InvalidProjectName), errorMsg));
                return;
            }

            try
            {
                // 1. 创建文件夹
                string projectDir = Path.Combine(folderPath, projectName);
                if (Directory.Exists(projectDir))
                {
                    MessageBox.Show(GetText(LangKey.NewProjectWindow_Error_FolderAlreadyExists));
                    return;
                }
                Directory.CreateDirectory(projectDir);

                // 2. 创建 .csproj 文件 (标准的 SDK 格式 C# DLL)
                string csprojContent =
$@"<Project Sdk=""Microsoft.NET.Sdk"">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
	
	<Import Project=""Plugin\Plugins.targets"" Condition=""Exists('Plugin\Plugins.targets')"" />
	
	<ItemGroup>
	  <Compile Remove=""Plugin\**"" />
	  <EmbeddedResource Remove=""Plugin\**"" />
	  <None Remove=""Plugin\**"" />
	</ItemGroup>

	<ItemGroup>
		<None Remove=""Resources\**\*"" />
		<Content Remove=""Resources\**\*"" />
	</ItemGroup>

	<ItemGroup>
	  <PackageReference Include=""LazyCat.Core"" Version=""1.0.173"" />
	</ItemGroup>
</Project>
";

                File.WriteAllText(Path.Combine(projectDir, $"{projectName}.csproj"), csprojContent);

                // 3. 创建一个初始的 Class1.cs
                string classContent =
                $@"namespace {projectName}
{{
    public class Class1
    {{
    
    }}
}}";

                File.WriteAllText(Path.Combine(projectDir, "Class1.cs"), classContent);

                string classContent2 =
$@"
using LazyCat.Base;
[assembly: LazyCatElements]
";

                File.WriteAllText(Path.Combine(projectDir, "GN.cs"), classContent2);

                EM.WriteGitignore(projectDir, projectName);

                // 写入插件使用说明（中英双语，英文在前）到 Plugin 目录
                EM.WritePluginReadme(projectDir);

                // 自动解压内置的 RedPanda 插件到 Plugin 目录；失败不影响项目创建，仅提示
                try
                {
                    EM.ExtractBundledPlugins(projectDir);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(string.Format(GetText(LangKey.NewProjectWindow_Warning_ExtractPluginFailed), ex.Message));
                }

                CreatedProjectPath = projectDir;
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(GetText(LangKey.NewProjectWindow_Error_CreateFailed), ex.Message));
            }
        }
    }

    public partial class NewProjectWindow
    {
        private static readonly HashSet<string> WindowsReservedNames = new(StringComparer.OrdinalIgnoreCase)
{
    "CON", "PRN", "AUX", "NUL",
    "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
    "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
};

        private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
{
    "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
    "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
    "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
    "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
    "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
    "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
    "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this",
    "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
    "using", "virtual", "void", "volatile", "while"
};
    }

}
