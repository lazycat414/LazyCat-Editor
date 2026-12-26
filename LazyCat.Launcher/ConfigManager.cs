using System.IO;
using System.Text.Json;

namespace LazyCat.Launcher
{
    public class ConfigManager
    {
        private static readonly string _configPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "LazyCat", "projects.json");

        private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

        // 保存项目列表
        public static void SaveProjects(IEnumerable<ProjectInfo> projects)
        {
            string? dir = Path.GetDirectoryName(_configPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(projects.ToArray(), _jsonOptions);
            File.WriteAllText(_configPath, json);
        }

        // 加载项目列表
        public static ProjectInfo[] LoadProjects()
        {
            if (!File.Exists(_configPath)) return [];

            try
            {
                string json = File.ReadAllText(_configPath);
                if (string.IsNullOrWhiteSpace(json))
                    return RebuildConfig();

                var projects = JsonSerializer.Deserialize<ProjectInfo[]>(json, _jsonOptions);
                return projects ?? RebuildConfig();
            }
            catch (JsonException)
            {
                // JSON 损坏（格式错误、结构不匹配等）时重建
                return RebuildConfig();
            }
        }

        // 重建配置文件
        private static ProjectInfo[] RebuildConfig()
        {
            SaveProjects([]);
            return [];
        }
    }
}
