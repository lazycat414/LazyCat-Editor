using LazyCat.Core;
using System.Xml.Linq;

namespace LazyCat.EditorImplement
{
    internal class ReferenceHandler : IDisposable
    {
        readonly string path;
        XDocument doc;

        public ReferenceHandler()
            : this(Path.Combine(EngineShared.Project.work_dir, @"Plugin\Plugins.targets"))
        {
        }

        public ReferenceHandler(string path)
        {
            this.path = path;
            InitDocument();
        }

        /// <summary>
        /// 初始化文档，若文件不存在或内容为空，则创建标准 MSBuild XML 结构
        /// </summary>
        private void InitDocument()
        {
            var fileInfo = new FileInfo(path);

            // 只有当文件存在，且文件大小 > 0 时才去解析
            if (fileInfo.Exists && fileInfo.Length > 0)
            {
                try
                {
                    doc = XDocument.Load(path);
                }
                catch (Exception ex)
                {
                    ILogger.GlobalLogger.Warning($"targets 文件解析失败，将重置为标准格式。原因: {ex.Message}");
                    doc = CreateDefaultDocument();
                }
            }
            else
            {
                // 文件不存在，或者文件大小为 0（空文件）
                doc = CreateDefaultDocument();
            }

            // 双重保障：确保 Root 必须存在且为 <Project>
            if (doc.Root == null)
            {
                doc.Add(new XElement("Project"));
            }
        }

        /// <summary>
        /// 创建带有 <Project> 根节点的基础 MSBuild 文档
        /// </summary>
        private static XDocument CreateDefaultDocument()
        {
            return new XDocument(
                new XDeclaration("1.0", "utf-8", "yes"),
                new XElement("Project")
            );
        }

        public void Save()
        {
            if (doc == null) return;

            // 确保目标文件夹存在
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            doc.Save(path);
        }

        /// <summary>
        /// 增加一个 <Reference> 节点
        /// </summary>
        public void AddReference(PluginItem item, string isPrivate = "false")
        {
            AddReference(item.plugin_info.name, $"$(MSBuildThisFileDirectory){Path.Combine(item.dir, item.plugin_info.main_dll)}", isPrivate);
        }

        /// <summary>
        /// 增加一个 <Reference> 节点
        /// </summary>
        public void AddReference(string includeName, string hintPath, string isPrivate = "false")
        {
            // 查找是否已经存在该引用，避免重复添加
            bool exists = doc.Descendants("Reference")
                             .Any(r => (string)r.Attribute("Include") == includeName);
            if (exists)
            {
                ILogger.GlobalLogger.Info($"引用 '{includeName}' 已存在，跳过添加。");
                return;
            }

            // 优先找到包含 Reference 的 ItemGroup，若没有则找任意 ItemGroup，再没有就新建 ItemGroup
            XElement itemGroup = doc.Root.Elements("ItemGroup")
                .FirstOrDefault(ig => ig.Elements("Reference").Any())
                ?? doc.Root.Element("ItemGroup");

            if (itemGroup == null)
            {
                itemGroup = new XElement("ItemGroup");
                doc.Root.Add(itemGroup);
            }

            // 构建新的 <Reference> 节点
            XElement newRef = new XElement("Reference"
                , new XAttribute("Include", includeName)
                , new XElement("HintPath", hintPath)
            //, new XElement("Private", isPrivate)
            );

            // 添加到 ItemGroup 中
            itemGroup.Add(newRef);
        }

        public void RemoveReference(PluginItem item) => RemoveReference(item.plugin_info.name);

        /// <summary>
        /// 删除指定的 <Reference> 节点
        /// </summary>
        public void RemoveReference(string includeName)
        {
            // 根据 Include 属性查找匹配的 Reference 节点
            XElement targetRef = doc.Descendants("Reference")
                                    .FirstOrDefault(r => (string)r.Attribute("Include") == includeName);

            if (targetRef != null)
            {
                // 从父节点中移除
                targetRef.Remove();
                ILogger.GlobalLogger.Debug($"成功删除引用: {includeName}");
            }
            else
            {
                ILogger.GlobalLogger.Debug($"未找到要删除的引用: {includeName}");
            }
        }

        public void Dispose()
        {
            Save();
            doc = null;
        }
    }

}
