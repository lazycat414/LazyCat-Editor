using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.UI;
using System.IO.Compression;
using System.Text;
using File = System.IO.File;
using ResourceManager = LazyCat.Core.ResourceManager;

namespace LazyCat.EditorImplement
{
    internal class ResPackager : IResPackager
    {
        static AssetMananger AM => (AssetMananger)IAssetManager.Instance;

        class ExportContext : IDisposable
        {
            public ResPackageHeader header = new();

            public ResourceCollContext res_coll = new();
            public ObjectRefCollContext obj_coll = new();

            public FileStream fs;

            public ZipArchive za;

            public void Dispose()
            {
                za?.Dispose();
                fs?.Dispose();
            }
        }

        static void AddCS(ResPath path, ExportContext context)
        {
            string structPath = ReplaceTopLevelFolder(path.fp, "Export");

            WriteFileToZip(context.za, path.FileInfo.FullName, structPath);

            context.header.infos.Add(new ResInfo
            {
                type = TypeMapper.Map<Script>(),
                name = structPath,
                rid = LCID.Zero,
                rt = ResourceType.CSharpScript
            });
        }

        const CompressionLevel CLevel = CompressionLevel.Optimal;

        static void WriteFileToZip(ZipArchive zip, string fileToAdd, string entryName)
        {
            zip.CreateEntryFromFile(fileToAdd, entryName, CLevel);
        }

        static void AddResource(LCID rid, ExportContext context)
        {
            if (!MDB.Instance.Resource.Query(rid, out var record))
            {
                ILogger.GlobalLogger.Warning($"{rid} is lost");
                return;
            }

            var resource = ResourceManager.Instance.Load(rid);

            if (resource == null)
            {
                ILogger.GlobalLogger.Error("?????", 55554);
                return;
            }

            ResDto rd = new(record);

            ResPackData rpd = new();

            rpd.rid = resource.ResID;
            rpd.type = TypeMapper.Map(resource);
            rpd.rt = (ushort)resource.ResourceType;
            rpd.name = ReplaceTopLevelFolder(rd.rdata.fp, "Export");
            rpd.rdata = File.ReadAllText(rd.rdata.fp);

            if (!string.IsNullOrEmpty(rd.source.fp))
            {
                if (rd.source.FileInfo?.Exists == true)
                {
                    rpd.source = File.ReadAllBytes(rd.source.FileInfo.FullName);
                }
            }

            if (!string.IsNullOrEmpty(rd.imported.fp))
            {
                if (rd.imported.FileInfo?.Exists == true)
                {
                    rpd.imported = File.ReadAllBytes(rd.imported.FileInfo.FullName);
                }
            }

            if (!string.IsNullOrEmpty(rd.thum.fp))
            {
                if (rd.thum.FileInfo?.Exists == true)
                {
                    rpd.thum = File.ReadAllBytes(rd.thum.FileInfo.FullName);
                }
            }

            string structPath = ReplaceTopLevelFolder(rd.rdata.fp, "Export");

            WriteRPD(context.za, rpd, structPath);

            context.header.infos.Add(new ResInfo
            {
                name = structPath,
                type = TypeMapper.Map(resource),
                rid = resource.ResID,
                rt = resource.ResourceType
            });
        }

        static void WriteRPD(ZipArchive zip, ResPackData rpd, string entryName)
        {
            var entry = zip.CreateEntry(entryName);

            using var entryStream = entry.Open();
            using var writer = new BinaryWriter(entryStream, Encoding.UTF8);

            writer.Write(rpd.rid.High);
            writer.Write(rpd.rid.Low);
            writer.Write(rpd.rt);

            WriteNullableString(writer, rpd.name);
            WriteNullableString(writer, rpd.type);
            WriteNullableString(writer, rpd.rdata);

            WriteNullableByteArray(writer, rpd.thum);
            WriteNullableByteArray(writer, rpd.imported);
            WriteNullableByteArray(writer, rpd.source);
        }

        static ResPackData ReadRPD(ZipArchiveEntry entry)
        {
            using var stream = entry.Open();
            using var reader = new BinaryReader(stream, Encoding.UTF8);

            var rpd = new ResPackData();

            var h = reader.ReadUInt64();
            var l = reader.ReadUInt64();
            rpd.rid = new LCID(h, l);
            rpd.rt = reader.ReadInt32();

            rpd.name = ReadNullableString(reader);
            rpd.type = ReadNullableString(reader);
            rpd.rdata = ReadNullableString(reader);

            rpd.thum = ReadNullableByteArray(reader);
            rpd.imported = ReadNullableByteArray(reader);
            rpd.source = ReadNullableByteArray(reader);

            return rpd;
        }

        private static byte[] ReadNullableByteArray(BinaryReader reader)
        {
            int length = reader.ReadInt32();
            if (length == -1)
            {
                return null;
            }
            if (length == 0)
            {
                return Array.Empty<byte>(); // 或者返回 new byte[0] (取决于您的.NET版本)
            }
            return reader.ReadBytes(length);
        }

        private static string ReadNullableString(BinaryReader reader)
        {
            bool hasValue = reader.ReadBoolean();
            return hasValue ? reader.ReadString() : null;
        }

        private static void WriteNullableByteArray(BinaryWriter writer, byte[] array)
        {
            if (array == null)
            {
                writer.Write(-1); // 长度为 -1 代表 null
            }
            else
            {
                writer.Write(array.Length);
                if (array.Length > 0)
                {
                    writer.Write(array);
                }
            }
        }

        private static void WriteNullableString(BinaryWriter writer, string value)
        {
            if (value == null)
            {
                writer.Write(false); // 标记为 null
            }
            else
            {
                writer.Write(true);  // 标记非 null
                writer.Write(value);
            }
        }

        static string ReplaceTopLevelFolder(string path, string newRoot)
        {
            if (string.IsNullOrEmpty(path)) return path;

            // TrimStart(string) 是按字符集裁剪（work_dir 中任意字符开头的部分都会被删掉），
            // 必须按完整目录前缀裁剪；且要求前缀后紧跟路径分隔符，
            // 避免 "E:\proj" 误匹配 "E:\projX" 这类兄弟目录
            var work_dir = EngineShared.Project.work_dir;

            if (!string.IsNullOrEmpty(work_dir) && path.StartsWith(work_dir, StringComparison.OrdinalIgnoreCase))
            {
                var rest = path[work_dir.Length..];

                if (rest.Length == 0 || rest[0] is '/' or '\\')
                {
                    path = rest;
                }
            }

            // 统一使用正斜杠并去除开头的斜杠
            string normalized = path.Replace('\\', '/').TrimStart('/');
            int firstSlashIdx = normalized.IndexOf('/');

            if (firstSlashIdx == -1)
            {
                // 如果没有子目录（例如直接是 "MyScript.cs" 或 "Assets"）
                return $"{newRoot.TrimEnd('/')}/{normalized}";
            }

            // 提取第一个斜杠后面的所有路径内容
            // 例如 "Assets/Folder/Sub/File.res" -> "/Folder/Sub/File.res"
            string subPath = normalized.Substring(firstSlashIdx);

            return $"{newRoot.TrimEnd('/')}{subPath}";
        }

        public void Export(string exportPath, IEnumerable<string> resources)
        {
            using ExportContext context = new();

            context.header.PackageName = Path.GetFileNameWithoutExtension(exportPath);

            context.fs = new FileStream(exportPath, FileMode.CreateNew);
            context.za = new ZipArchive(context.fs, ZipArchiveMode.Create);

            var arr = resources.ToArray();

            try
            {
                for (int i = 0; i < arr.Length; i++)
                {
                    AM.JobsCount = arr.Length - i;

                    var respath = new ResPath(arr[i]);

                    if (!(respath.FileInfo?.Exists == true)) continue;

                    if (respath.FileInfo.Extension == ".res")
                    {
                        var r = Core.ResourceManager.Instance.Load(respath.rp);

                        CollRes(r, context);
                    }
                    else if (respath.FileInfo.Extension == ".cs")
                    {
                        AddCS(respath, context);
                    }
                }

                context.header.ress = context.res_coll.ids.Where(t => t.IsValid && !t.IsBuiltIn).ToList();
                context.header.ids = context.res_coll.ids.Concat(context.obj_coll.ids).Distinct().Where(t => t.IsValid && !t.IsBuiltIn).ToList();

                for (int i = 0; i < context.header.ress.Count; i++)
                {
                    AM.JobsCount = context.header.ress.Count - i;

                    var rid = context.header.ress[i];

                    if (rid.IsBuiltIn) continue;

                    AddResource(rid, context);
                }

                context.za.WriteString(CEM.Serialize(context.header), "Header");

            }
            catch (Exception ex)
            {
                ILogger.GlobalLogger.Error(ex, 545);
            }
            finally
            {
                AM.JobsCount = 0;
            }

            ILogger.GlobalLogger.Info($"Export Package Success: '{exportPath}' (Total files: {context.header.infos.Count})");
        }

        static void CollRes(Resource r, ExportContext context)
        {
            if (r == null) return;

            if (r is SceneBase s)
            {
                context.res_coll.Coll(s);

                foreach (var n in s.nodes)
                {
                    if (n.IsEditorOnly) continue;

                    context.obj_coll.Coll(n);
                }
            }
            else
            {
                context.res_coll.Coll(r);
            }

        }

        class ImportContext : IDisposable
        {
            required public ImportConfig config;

            required public HashSet<string> items;

            required public bool built_in;

            public readonly Dictionary<LCID, LCID> map = [];

            public readonly List<(string old, string ne)> rl = [];

            public readonly HashSet<LCID> imported = [];

            public int job_count;

            public ZipArchive zip;

            public ResPackageHeader header;

            public void Dispose()
            {
                zip?.Dispose();
            }
        }

        public void Import(ImportConfig config, string package_fp, IEnumerable<string> items)
        {
            _Import(config, package_fp, items, false);
        }

        void IResPackager.ImportBuiltIn(ImportConfig config, string package)
        {
            _Import(config, package, null, true);
        }

        static void _Import(ImportConfig config, string package_fp, IEnumerable<string> items, bool built_in)
        {
            using ImportContext context = new()
            {
                items = items?.ToHashSet(),
                built_in = built_in,
                config = config,
            };

            context.zip = ZipFile.OpenRead(package_fp);

            var Header = CEM.DeSerialize<ResPackageHeader>(context.zip.ReadString("Header"));

            context.header = Header;

            try
            {
                context.job_count = Header.infos.Count;

                if (config.as_copy)
                {
                    var guid = DateTime.Now.ToString("yyMMddHHmmss");

                    Header.PackageName = string.IsNullOrEmpty(Header.PackageName) ? $"Package_{guid}" : $"{Header.PackageName}_{guid}";

                    foreach (var id in Header.ids)
                    {
                        if (id.IsZero || id.IsBuiltIn)
                        {
                            ILogger.GlobalLogger.Error("wtf?", 654);
                            continue;
                        }

                        var map_id = LCID.NewID();

                        context.map[id] = map_id;
                        context.rl.Add(($"\"{id}\"", $"\"{map_id}\""));
                        context.rl.Add(($"\\\"{id}\\\"", $"\\\"{map_id}\\\""));
                    }
                }

                Import<Texture>(context);
                Import<Geometry>(context);
                Import<AudioData>(context);
                Import<Font>(context);
                Import<Animation>(context);
                Import<LodSetting>(context);
                Import<PathResource>(context);
                Import<TerrainData>(context);

                Import<Material>(context);

                Import<Core.Environment>(context);
                Import<Core.IBL>(context);

                ImportOtherSimple(context);

                Import<Prefab>(context);
                Import<Scene>(context);

                ImportCSS(context);
            }
            finally
            {
                context.job_count = 0;
                AM.JobsCount = context.job_count;
            }

            ILogger.GlobalLogger.Info($"Import Package Finish");

        }

        static void ImportCSS(ImportContext context)
        {
            foreach (var info in context.header.infos)
            {
                if (info.type != TypeMapper.Map<Script>()) continue;

                if (context.items != null && context.items.Contains(info.name) == false) continue;

                var en = context.zip.GetEntry(info.name);

                if (en == null) continue;

                var code = context.zip.ReadString(info.name);

                AM.ImportCS(context.built_in, context.header.PackageName, info.name, code);

                UpdateJob(context);
            }
        }

        static bool Check(ResInfo rpd, ImportContext context, Type target_type, bool no_scene)
        {
            if (rpd.type == TypeMapper.Map<Script>()) return false;

            if (context.items != null && context.items.Contains(rpd.name) == false) return false;

            if (context.imported.Contains(rpd.rid)) return false;

            var type = TypeMapper.Map(rpd.type);

            if (type == null)
            {
                ILogger.GlobalLogger.Warning($"type {rpd.type} is missing. skip.");
                return false;
            }

            if (target_type != null)
            {
                if (type.IsAssignableTo(target_type) == false) return false;
            }

            if (no_scene)
            {
                if (type.IsAssignableTo(typeof(SceneBase))) return false;
            }

            if (MDB.Instance.Resource.Query(rpd.rid, out var _))
            {
                if (context.config.DoReplace() == false)
                {
                    ILogger.GlobalLogger.Warning($"{rpd.name}({rpd.rid}) is existed. skip.");
                    return false;
                }
            }

            return true;
        }
        static void Import<T>(ImportContext context) where T : Resource => Import(context, typeof(T), false);

        /// <summary>
        /// no SceneBase
        /// </summary>
        /// <param name="package"></param>
        /// <param name="context"></param>
        static void ImportOtherSimple(ImportContext context) => Import(context, null, true);

        static void Import(ImportContext context, Type type, bool no_scene)
        {
            using var sc = StackContext.NewWhenCurrEmpty(false);

            foreach (var info in context.header.infos)
            {
                if (!Check(info, context, type, no_scene)) continue;

                var en = context.zip.GetEntry(info.name);

                if (en == null) continue;

                var rpd = ReadRPD(en);

                if (context.config.as_copy)
                {
                    if (context.map.TryGetValue(rpd.rid, out var map_id))
                    {
                        if (!rpd.rid.IsBuiltIn)
                        {
                            rpd.rid = map_id;
                        }
                        else
                        {
                            ILogger.GlobalLogger.Error("wtf?", 655);
                        }
                    }

                    foreach (var (old, ne) in context.rl)
                    {
                        rpd.rdata = rpd.rdata.Replace(old, ne);
                    }
                }

                var sd = CEM.ReadSD(rpd.rdata);

                Resource new_res = CEM.CreateResource(sd);

                if (MDB.Instance.Resource.Query(rpd.rid, out var _))
                {
                    if (context.config.DoReplace())
                    {
                        IAssetManager.Instance.UpdateRes(new_res);
                        ResourceManager.Instance.RemoveCache(rpd.rid);

                        ILogger.GlobalLogger.Warning($"{rpd.name}({rpd.rid.ShortName}) is replaced. Loaded one is old until it be reloaded");
                    }
                }
                else
                {
                    AM.RawImport(context.built_in, context.header.PackageName, new_res, rpd);
                }

                context.imported.Add(rpd.rid);

                if (new_res is IDisposable d)
                {
                    d.Dispose();
                }

                UpdateJob(context);
            }
        }

        static void UpdateJob(ImportContext context)
        {
            context.job_count--;
            AM.JobsCount = context.job_count;
        }

    }



    internal class ResPackData
    {
        public LCID rid;

        public int rt;


        /// <summary>
        /// full_name
        /// </summary>
        public string name;

        public string type;

        public string rdata;

        public byte[] thum;

        public byte[] imported;

        public byte[] source;
    }




    internal class ResPackageHeader
    {
        public string PackageName;

        public List<ResInfo> infos = [];

        public List<LCID> ids = [];

        public List<LCID> ress = [];
    }

    public struct ResInfo
    {
        public string type;

        /// <summary>
        /// full name
        /// </summary>
        public string name;

        public LCID rid;

        public ResourceType rt;

    }

}
