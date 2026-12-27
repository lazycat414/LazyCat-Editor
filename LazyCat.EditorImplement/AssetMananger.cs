using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using LazyCat.Core.Settings;
using LazyCat.Graphic;
using System.Collections.Concurrent;
using System.Numerics;
using Font = LazyCat.Core.UI.Font;

namespace LazyCat.EditorImplement
{
  
    internal class AssetMananger : BasicSystem
        , IAssetManager
        , IEventHandler<ImportEvent>
    {

        static MDB DB => MDB.Instance;

        public void Init()
        {
            CreateDir();
            CreateBuiltin();
        }

        public void DeleteRes(LCID rid)
        {
            if(MDB.Instance.Resource.Query(rid,out var r))
            {
                var rd = new ResDto(r);

                rd.Delete();

                MDB.Instance.Resource.Delete(r);

                ResourceManager.Instance.RemoveCache(rid);
            }
        }

        public int JobsCount { get; internal set; }

        static void CreateDir()
        {
            if (EngineShared.RunningMode!=RunningMode.Editor) return;

            {
                var t = Directory.CreateDirectory(CEM.ToFilePath(CONS.ResDir));
            }

            {
                var t = Directory.CreateDirectory(CEM.ToFilePath(CONS.GenDir));
                t.Attributes |= FileAttributes.Hidden;
            }

            {
                var t = Directory.CreateDirectory(CEM.ToFilePath(CONS.ImportedDir));
                t.Attributes |= FileAttributes.Hidden;
            }

            {
                var t = Directory.CreateDirectory(CEM.ToFilePath(CONS.BuiltInResDir));
                t.Attributes |= FileAttributes.Hidden;
            }

            {
                var t = Directory.CreateDirectory(CEM.ToFilePath(CONS.SettingDir));
                t.Attributes |= FileAttributes.Hidden;
            }

            {
                var t = Directory.CreateDirectory(CEM.ToFilePath(CONS.RawFileDir));
            }
        }

        static void CreateBuiltin()
        {
            if (EngineShared.RunningMode != RunningMode.Editor) return;

            if (DB.Resource.Query($"{CONS.BuiltInResDir}/DefaultFont.res", out var r) == false)
            {
                IResPackager.Instance.ImportBuiltIn(new ImportConfig { as_copy = false, replace_existed = true }, "Assets/BuiltinRes.package");
            }
        }

        public void Handle(ImportEvent e)
        {
            jobs.Enqueue(e.job);
        }

        public override void Update()
        {
            JobsCount = jobs.Count;

            if (jobs.TryPeek(out var job))
            {
                if (MDB.Instance.Resource.Query(job.record.ID, out var r) && r.is_saving)
                {
                    ILogger.GlobalLogger.Debug($"{job.record.ID} is saving.try again later");
                    return;
                }

                if (jobs.TryDequeue(out var dequeuedJob))
                {
                    _Import(dequeuedJob);
                }
            }
        }

        void _Import(ImportJob job)
        {
            if (job.rid.IsBuiltIn || job.record.rid.IsBuiltIn)
            {
                ILogger.GlobalLogger.Error("target is built_in res", 981);
                return;
            }

            if (job.type == 0)
            {
                if (job.force)
                    ReImportTexture(job.record.rid, job.format);
                else
                    ImportOrUpdateTexture(job.path,job.save_path);
            }
            else if (job.type == 1)
            {
                if (job.force)
                    ReImportAudio(job.record.rid);
                else
                    ImportOrUpdateAudio(job.path,job.save_path);
            }
            else if (job.type == 2)
            {
                if (job.force)
                {
                    ReImportCubemap(job.record.rid, job.format);
                }
                else
                {
                    var rid = ImportCubemap(job.paths, job.save_path);

                    if (job.ibl)
                    {
                        var path = job.save_path.Replace(".res", "_IBL.res");
                        GenIBL(rid, 512, path);
                    }
                }
            }
            else if (job.type == 3)
            {
                ImportScene(job.path, job.save_path, job.mesh_optimize_target_error);
            }
            else if (job.type == 4)
            {
                ImportFont(job.path, job.save_path);
            }
            else if (job.type == 5)
            {
                if (job.force)
                {
                    ReImportTexture2DArray(job.record.rid, job.format);
                }
                else
                {
                    ImportTexture2DArray(job.paths, job.save_path, (ushort)job.size.X, (ushort)job.size.Y);
                }
            }
            else if (job.type == 6)
            {
                SimplifyMesh(job.rid, job.mesh_optimize_target_error);
            }
        }


        static LCID SavePFEM(TextureCubeMap tex, string _path, string end = null)
        {
            var path = _path.Replace(".res", end ?? "_PFEM.res");

            var rd = ResDto.CreateFromRdataPath(path);

            IImageImporter.Instance.SaveToBC6H(tex, rd.imported.fp);

            RResource new_record = new RResource(
               tex.ResID
             , MDB.Instance.ProjectGuid
             , Path.GetFileNameWithoutExtension(rd.rdata.rp)
             , tex.ResourceType
             , rd.rdata.rp
             , rd.imported.rp
             , ""
             , rd.thum.rp
             , 0
             , 0
             , "");

            new_record.tgs = tex.GetTagGroupData();

            DB.Resource.Insert(new_record);

            var old = tex.format;

            tex.format = TextureFormat.BC6H;

            CEM.Save(tex, rd, new_record);

            tex.format = old;

            return tex.ResID;
        }

        static void GenIBL(LCID sky_box_rid, ushort pfem_size, string path)
        {
            var sky = ResourceManager.Instance.Load<TextureCubeMap>(sky_box_rid);

            sky.LoadImmediately();

            GenIBL(sky, pfem_size, path);
        }

        static void GenIBL(TextureCubeMap sky, ushort pfem_size, string path)
        {

            var rd = ResDto.CreateFromRdataPath(path);

            using var pefm = IBLGener.Instance.GenPFEM(sky, null, pfem_size);

            var face_bytes = pefm.GetCubeFaceBytes(0, 0);

            var dsh = IBLGener.Instance.GenIM(sky);

           // SavePFEM(sky, path, "_SKY.res");

            var pfem_rid = SavePFEM(pefm, path);

            IImageImporter.Instance.GenThumbnail(face_bytes, pefm.Size, pefm.Size, pefm.Format, rd.thum.fp, 64);

            IBL ibl = new IBL();

            ibl.PFEM = pefm;
            ibl.IM = dsh;

            var r = NewRResource(ibl, rd, "");

            CEM.Save(ibl, rd, r);
        }



        public IReadOnlyCollection<ImportJob> Jobs => jobs;

        readonly ConcurrentQueue<ImportJob> jobs = new();


        static string EnsureNewPath(string path)
        {
            var fi=new FileInfo(path);

            if (fi.Exists == false) return path;

            var fn = Path.GetFileNameWithoutExtension(path);
            var dir = fi.DirectoryName;
            var ext = fi.Extension;

            for (int i = 0; i < 10000; i++)
            {
                var new_path = Path.Combine(dir, $"{fn}_{i}{ext}");

                if (File.Exists(new_path) == false) return new_path;
            }

            throw new Exception("wtf?");
        }

        public void MoveFolder(string from, string to,bool is_rename)
        {
            if (from == to) return;

            DirectoryInfo form_dir = new DirectoryInfo(from);

            if (form_dir.Exists == false) return;

            var to_dir = new DirectoryInfo(to);

            if(!is_rename)
            {
                if (CEM.IsSubDirectoryOf(form_dir.FullName, to_dir.FullName))
                {
                    ILogger.GlobalLogger.Error("不能移动到本身。", 123456);
                    return;
                }

                if (to_dir.Exists)
                {
                    ILogger.GlobalLogger.Error("目标文件夹已存在。", 123456);
                    return;
                }
            }

            if (to_dir.Parent == null) return;

            foreach (var f in form_dir.GetFiles("*.res", SearchOption.AllDirectories))
            {
                var head = CEM.ReadHeader(f.FullName);

                MDB.Instance.Resource.Delete(head.rid);
            }

            form_dir.MoveTo(to_dir.FullName);

            MDB.Instance.ScanRes(to_dir.FullName);
        }

        public void MoveScript(string from, string to)
        {
            if (from == to) return;

            if (string.IsNullOrEmpty(to)) return;

            if (string.IsNullOrEmpty(Path.GetExtension(to)))
            {
                to = $"{to}.cs";
            }

            File.Move(from, to);
        }

        public void MoveResource(string from, string to)
        {
            if (from == to) return;

            if (string.IsNullOrEmpty(to)) return;

            if(string.IsNullOrEmpty(Path.GetExtension(to)))
            {
                to = $"{to}.res";
            }

            var to_fi = new FileInfo(to);

            RResource record = CEM.ReadHeader(from);
            var old_rd = new ResDto(record);

            RResource new_record = record;      

            // 3. 计算并确保新路径
            var new_path = EnsureNewPath(Path.Combine(to_fi.Directory.FullName, to_fi.Name));
            var new_name_without_ext = Path.GetFileNameWithoutExtension(new_path);

            new_record.rdata = CEM.ToResPath(new_path);
            new_record.name = new_name_without_ext;

            if (old_rd.source.FileInfo?.Exists == true)
            {
                string fpA = Path.ChangeExtension(old_rd.rdata.fp, null);
                string fpB = Path.ChangeExtension(old_rd.source.fp, null);

                if (string.Equals(fpA, fpB, StringComparison.OrdinalIgnoreCase))
                {
                    new_record.src_path = Path.ChangeExtension(new_record.rdata, old_rd.source.FileInfo.Extension);
                    File.Move(old_rd.source.FileInfo.FullName, CEM.ToFilePath(new_record.src_path));
                }
            }

            var new_rd= new ResDto(new_record);
            // 4. 执行文件移动
            File.Move(old_rd.rdata.fp, new_rd.rdata.fp, true);

            CEM.WriteHeader(new_record, new_rd.rdata.fp);
            DB.Resource.Update(new_record);
        }


        public void RemoveInvalidResources()
        {
            Dictionary<string, RResource> path = [];

            foreach (var record in DB.Resource.GetAll())
            {
                var rd = new ResDto(record);

                if (!string.IsNullOrEmpty(rd.imported.fp))
                {
                    path[rd.imported.fp] = record;
                }

                if (!string.IsNullOrEmpty(rd.thum.fp))
                {
                    path[rd.thum.fp] = record;
                }
            }

            List<string> targets = [];

            targets.AddRange(Directory.GetFiles(CEM.ToFilePath(CONS.ImportedDir)));

            targets.AddRange(Directory.GetFiles(CEM.ToFilePath($"{CONS.GenDir}/thum")));

            List<string> need_del = targets.Except(path.Keys).ToList();

            long deleted_size = 0;

            foreach (var n in need_del)
            {
                var fi = new FileInfo(n);

                var size = fi.Length;

                try
                {
                    fi.Delete();
                    deleted_size += size;
                    ILogger.GlobalLogger.Debug($"delete {fi.FullName}");
                }
                catch (Exception ex)
                {
                    ILogger.GlobalLogger.Error(ex, 54545);
                }
            }

            ILogger.GlobalLogger.Debug($"total delete {deleted_size / 1024 / 1024}MB");
        }

        public void UpdateRes(Resource r)
        {
            if (DB.Resource.Query(r.ResID, out var record) == false) return;

            record.tgs = r.GetTagGroupData();

            DB.Resource.Update(record);

            var rd = new ResDto(record);

            if (r is Scene sb)
            {
                var (l, fov) = sb.CollRes();

                sb.static_ress = l.ToArray();
                sb.ini_info.fov = fov;
            }

            CEM.Save(r, rd.rdata.fp, record);

            if (r is Prefab prefab)
            {
                PrefabSystem.Instance.NoteChanged(prefab);
            }
        }

        public void UpdateResAsync(Resource r)
        {
            if (DB.Resource.Query(r.ResID, out var record) == false) return;

            record.tgs = r.GetTagGroupData();
            record.is_saving = true;

            DB.Resource.Update(record);

            var rd = new ResDto(record);

            CEM.SaveASync(r, rd.rdata.fp, record);

            if (r is Prefab prefab)
            {
                PrefabSystem.Instance.NoteChanged(prefab);
            }
        }

        public void SaveRes(Resource r, string path) => SaveRes(r, new ResPath(path));



        public void SaveRes(Resource r, ResPath path)
        {
            if (path.rp == null)
                throw new Exception("Not valid path");

            var ext = path.Ext;

            if (!string.IsNullOrEmpty(ext) && ext != ".res")
            {
                throw new Exception("ext should be .res");
            }

            path.CreateDir();

            if (DB.Resource.Query(t => t.rdata == path.rp && t.rid != r.ResID, out var old))
            {
                DB.Resource.Delete(old);
                ILogger.GlobalLogger.Warning($"{old.rid}({old.type}) is replace by {r.ResID}({r.ResourceType})");
            }

            if (DB.Resource.Query(t => t.rid == r.ResID, out var record))
            {
                record.rdata = path.rp;
                DB.Resource.Update(record);
            }
            else
            {
                var rd = ResDto.CreateFromRdataPath(path.rp);

                var new_record = NewRResource(r, rd, "");

                record = new_record;
            }

            if (r is SceneBase sb)
            {
                var (l, fov) = sb.CollRes();

                sb.static_ress = l.ToArray();
                sb.ini_info.fov = fov;
            }

            CEM.Save(r, path.fp, record);

            if (r is Prefab prefab)
            {
                PrefabSystem.Instance.NoteChanged(prefab);
            }
        }

        #region Import

        internal void ImportCS(bool built_in, string package_name, string name, string code)
        {
            ResPath rdata;

            if (built_in)
            {
                rdata = new ResPath($"{CONS.BuiltInResDir}/{Path.GetFileName(name)}");
            }
            else
            {
                rdata = new ResPath($"{CONS.ResDir}/{EIEM.CovPackagePath(package_name, name)}");
            }

            rdata.CreateDir();

            File.WriteAllText(rdata.fp, code);
        }

        internal void RawImport(bool built_in, string package_name, Resource res, ResPackData rpd)
        {
            ResPath rdata;

            if(built_in)
            {
                rdata= new ResPath($"{CONS.BuiltInResDir}/{Path.GetFileName(rpd.name)}");
            }
            else
            {
                rdata = new ResPath($"{CONS.ResDir}/{EIEM.CovPackagePath(package_name, rpd.name)}");
            }

            rdata.CreateDir();

            ResDto rd = ResDto.CreateFromRdataPath(rdata.fp);

            if (rpd.imported != null)
            {
                File.WriteAllBytes(rd.imported.fp, rpd.imported);
            }

            string hash = "";

            if (rpd.source != null)
            {
                ResPath source = new ResPath($"{CONS.GenDir}/package/{Guid.NewGuid()}");

                if (source.FileInfo.Directory.Exists == false) source.FileInfo.Directory.Create();

                rd.source = source;
                File.WriteAllBytes(rd.source.fp, rpd.source);

                hash = CEM.GetFileHash(rd.source.fp);
            }

            if (rpd.thum != null)
            {
                //ResPath source = new ResPath($"{CONS.GenDir}/thum/{Guid.NewGuid()}");

                //if (source.FileInfo.Directory.Exists == false) source.FileInfo.Directory.Create();

                rd.thum.CreateDir();

                File.WriteAllBytes(rd.thum.fp, rpd.thum);
            }

            var r = NewRResource(res, rd, hash);
            CEM.Save(res, rd, r);
        }


        public void SimplifyMesh(LCID rid, float mesh_optimize_target_error)
        {
            if (DB.Resource.Query(rid, out var record) == false)
            {
                ILogger.GlobalLogger.Error($"SimplifyMesh fail. {rid} not exist", 8548);
                return;
            }

            var soucre_md = IMeshReader.Instance.LoadMesh(record.imported);

            if (soucre_md == null)
            {
                ILogger.GlobalLogger.Error($"SimplifyMesh fail. {record.rdata} load fail", 8548);
                return;
            }

            var new_md = IMeshImporter.Instance.Simplify(soucre_md, mesh_optimize_target_error);

            if (new_md == null)
            {
                ILogger.GlobalLogger.Error($"SimplifyMesh fail.", 8548);
                return;
            }

            var name = DateTime.Now.ToString("yyyyMMddHHmmssfff") + ".res";

            ResDto rd = ResDto.CreateFromRdataPath($"{CONS.ResDir}/{name}");

            IMeshImporter.Instance.Write(rd.imported.fp, new_md);

            var mesh = new Mesh();
            mesh.Bounds = Mesh.RecalculateBounds(new_md.GetVertexSpan());

            var r = NewRResource(mesh, rd,"");

            CEM.Save(mesh, rd, r);

            ILogger.GlobalLogger.Info($"SimplifyMesh Success. Save to {rd.rdata.rp}");
        }

        public LCID ImportMesh(string source_path)
        {
            var rd = new ResDto(source_path);
            IMeshImporter.Instance.Import(rd.source.fp, rd.imported.fp);
            var mesh = new Mesh();
            var r= NewRResource(mesh, rd, CEM.GetFileHash(rd.source.fp));
            CEM.Save(mesh, rd,r);

            return mesh.ResID;
        }

        public void ImportScene(string source_path, string save_dir, float mesh_optimize_target_error = -1)
        {
            IMeshImporter.Instance.ImportScene(source_path, save_dir, "prefab.res", mesh_optimize_target_error);
        }


        public void ImportOrUpdateMesh(string source_path)
        {
            var rd = new ResDto(source_path);
            if (DB.Resource.Query(t => t.src_path == rd.source.rp, out var r) == false)
            {
                ImportMesh(source_path);
                return;
            }

            var fi = rd.source.FileInfo;

            if (!(r.source_write_time == fi.LastWriteTime.Ticks && r.source_length == fi.Length))
            {
                var hash = CEM.GetFileHash(rd.source.fp);

                if (hash == r.source_hash)
                {
                    r.source_write_time = fi.LastWriteTime.Ticks;
                    r.source_length = fi.Length;

                    DB.Resource.Update(r);
                    return;
                }
                else
                {
                    ReImportMesh(r.rid);
                    return;
                }
            }
        }

        public void ReImportMesh(LCID rid)
        {
            if (DB.Resource.Query(rid, out var r))
            {
                var res = CEM.LoadResource(r);

                if (res is Mesh mesh)
                {
                    var rd = new ResDto(r);

                    IMeshImporter.Instance.Import(rd.source.fp, rd.imported.fp);

                    r.source_write_time = rd.source.FileInfo.LastWriteTime.Ticks;
                    r.source_length = rd.source.FileInfo.Length;
                    r.source_hash = CEM.GetFileHash(rd.source.fp);

                    // 6. 更新数据库记录
                    DB.Resource.Update(r);

                    CEM.Save(mesh, rd, r);

                    ResourceManager.Instance.UnLoad(mesh.ResID);
                }
            }
        }

        static RResource NewRResource(Resource resource, ResDto rd, string hash, LCID? copy_from = null)
        {
            var fi = rd.source.FileInfo;

            RResource new_record = new RResource(
                      resource.ResID
                    , MDB.Instance.ProjectGuid
                    , Path.GetFileNameWithoutExtension(rd.rdata.rp)
                    , resource.ResourceType
                    , rd.rdata.rp
                    , rd.imported.rp
                    , rd.source.rp ?? rd.source.fp
                    , rd.thum.rp
                    , fi?.Exists == true ? fi.LastWriteTime.Ticks : 0
                    , fi?.Exists == true ? fi.Length : 0
                    , hash);

            new_record.tgs = resource.GetTagGroupData();

            new_record.copy_from = copy_from ?? LCID.Zero;

            DB.Resource.Insert(new_record);

            return new_record;
        }


        static string CombineFP(IEnumerable<ResPath> paths) => CombinePath(paths.Select(t => t.fp));

        static string CombinePath(IEnumerable<string> paths)
        {
            return string.Join(',',paths);
        }

        static string[] SplitPath(string paths)
        {
            return paths.Split(',');
        }

        public LCID ImportCubemap(string[] _paths, string save_path)
        {
            var paths = _paths.Select(t => new ResPath(t)).ToArray();

            var rd = ResDto.CreateFromRdataPath(save_path); //new ResDto(save_path);

            var setting = MDB.Instance.Settings.Get<TextureImportSetting>();

            var texture_format = (TextureFormat)setting.Format;

            const int mipmap_min_size = 32;

            var re = IImageImporter.Instance.ConvertToDDS(paths.Select(t => t.fp).ToArray(), rd.imported.fp, texture_format, setting.CompressQuality, mipmap_min_size, 1);

            IImageImporter.Instance.GenThumbnail(paths[0].fp, rd.thum.fp, 64);

            CreateTextureCubeInfo info = new CreateTextureCubeInfo()
            {
                size = (ushort)re.width,
                is_readonly = true,
                texture_format = texture_format,
            };

            var tex = new TextureCubeMap(IDSystem.Instance.ObjectID.Next(), 0, info);

            RResource new_record = new RResource(
                   tex.ResID
                 , MDB.Instance.ProjectGuid
                 , Path.GetFileNameWithoutExtension(rd.rdata.rp)
                 , tex.ResourceType
                 , rd.rdata.rp
                 , rd.imported.rp
                 , CombineFP(paths)
                 , rd.thum.rp
                 , 0
                 , 0
                 , "");

            new_record.tgs = tex.GetTagGroupData();

            DB.Resource.Insert(new_record);

            CEM.Save(tex, rd,new_record);

            ILogger.GlobalLogger.Info($"ImportCubemap Success {rd.rdata.rp}");

            return tex.ResID;
        }


        public void UpdateTerrainData(TerrainData td)
        {
            if (DB.Resource.Query(td.ResID, out var r))
            {
                var rd = new ResDto(r);

                if (!string.IsNullOrEmpty(rd.imported.fp))
                {
                    CEM.WiriteASync(td.GetSaveData(), rd.imported.fp);
                }
            }
        }


        public void ReImportCubemap(LCID res_id, TextureImportFormat format)
        {
            if (DB.Resource.Query(res_id, out var r) == false) return;

            if (string.IsNullOrEmpty(r.src_path))
            {
                ILogger.GlobalLogger.Error($"ReImportCubemap fail.src_path is null", 5646);
                return;
            }

            var paths = SplitPath(r.src_path).Select(t => new ResPath(t)).ToArray();

            foreach (var p in paths)
            {
                if (!p.FileInfo.Exists)
                {
                    ILogger.GlobalLogger.Error($"ReImportCubemap fail.{p} not exist", 5646);
                    return;
                }
            }

            const int mipmap_min_size = 32;

            var tex = ResourceManager.Instance.Load<TextureCubeMap>(res_id);

            var setting = MDB.Instance.Settings.Get<TextureImportSetting>();

            var texture_format = (TextureFormat)format;

            var rd = new ResDto(r);

            var size = IImageImporter.Instance.ConvertToDDS(paths.Select(t => t.fp).ToArray(), rd.imported.fp, texture_format, setting.CompressQuality, mipmap_min_size, 1);

            IImageImporter.Instance.GenThumbnail(paths[0].fp, rd.thum.fp, 64);

            tex.format = (TextureFormat)format;

            CEM.Save(tex, rd, r);

            tex.Unload(false);

            ILogger.GlobalLogger.Info($"ReImportCubemap Success {rd.rdata.rp}");
        }


        public void ReImportTexture2DArray(LCID res_id,TextureImportFormat format)
        {
            if (DB.Resource.Query(res_id, out var r) == false) return;

            if (string.IsNullOrEmpty(r.src_path))
            {
                ILogger.GlobalLogger.Error($"ReImportTexture2DArray fail.src_path is null", 5646);
                return;
            }

            var paths = SplitPath(r.src_path).Select(t=>new ResPath(t)).ToArray();

            foreach (var p in paths)
            {
                if (p.FileInfo.Exists==false)
                {
                    ILogger.GlobalLogger.Error($"ReImportTexture2DArray fail.{p} not exist", 5646);
                    return;
                }
            }

            var tex = ResourceManager.Instance.Load<Texture2DArray>(res_id);

            var setting = MDB.Instance.Settings.Get<TextureImportSetting>();

            var texture_format = (TextureFormat)format;

            const int mipmap_min_size = 32;

            var rd = new ResDto(r);

            var size = IImageImporter.Instance.ConvertToDDS(paths.Select(t=>t.fp).ToArray(), rd.imported.fp, texture_format, setting.CompressQuality, mipmap_min_size, 2, new Vector2(tex.Width, tex.Height));

            tex.format = (TextureFormat)format;

            try
            {
                IImageImporter.Instance.GenThumbnail(paths[0].fp, rd.thum.fp, 64);
            }
            catch (Exception ex)
            {
                ILogger.GlobalLogger.Warning(ex.Message);
            }

            CEM.Save(tex, rd, r);

            tex.Unload(false);

            ILogger.GlobalLogger.Info($"ReImportTexture2DArray Success {rd.rdata.rp}");
        }

        public LCID ImportTexture2DArray(string[] _paths, string save_path,ushort width,ushort height)
        {
           var paths = _paths.Select(t => new ResPath(t)).ToArray();

            var rd = ResDto.CreateFromRdataPath(save_path);

            var setting = MDB.Instance.Settings.Get<TextureImportSetting>();

            var texture_format = (TextureFormat)setting.Format;

            const int mipmap_min_size = 32;

            var size = IImageImporter.Instance.ConvertToDDS(paths.Select(t => t.fp).ToArray(), rd.imported.fp, texture_format, setting.CompressQuality, mipmap_min_size, 2, new Vector2(width, height));

            IImageImporter.Instance.GenThumbnail(paths[0].fp, rd.thum.fp, 64);

            CreateTexture2DArrayInfo info = new()
            {
                width = width,
                height = height,
                layer = (ushort)paths.Length,
                is_readonly = true,
                texture_format = texture_format,
            };

            var tex = new Texture2DArray(IDSystem.Instance.ObjectID.Next(), 0, info);

            RResource new_record = new RResource(
                   tex.ResID
                 , MDB.Instance.ProjectGuid
                 , Path.GetFileNameWithoutExtension(rd.rdata.rp)
                 , tex.ResourceType
                 , rd.rdata.rp
                 , rd.imported.rp
                 , CombineFP(paths)
                 , rd.thum.rp
                 , 0
                 , 0
                 , "");

            new_record.tgs = tex.GetTagGroupData();

            DB.Resource.Insert(new_record);

            CEM.Save(tex, rd, new_record);

            ILogger.GlobalLogger.Info($"ImportTexture2DArray Success {rd.rdata.rp}");

            return tex.ResID;
        }

        public void ImportOrUpdateAudio(string source_path, string save_path)
        {
            var rd = CreateResDto(source_path, save_path);

            if (string.IsNullOrEmpty(rd.source.rp) || DB.Resource.Query(t => t.src_path == rd.source.rp, out var r) == false)
            {
                ImportAudio(source_path, save_path);
                return;
            }

            var fi = rd.source.FileInfo;

            if (!(r.source_write_time == fi.LastWriteTime.Ticks && r.source_length == fi.Length))
            {
                var hash = CEM.GetFileHash(rd.source.fp);

                if (hash == r.source_hash)
                {
                    r.source_write_time = fi.LastWriteTime.Ticks;
                    r.source_length = fi.Length;

                    DB.Resource.Update(r);
                    return;
                }
                else
                {
                    ReImportAudio(r.rid);
                    return;
                }
            }
        }

        public void ReImportAudio(LCID res_id, AudioData ad)
        {
            if (DB.Resource.Query(res_id, out var r))
            {
                var rd = new ResDto(r);

                IAudioImporter.Instance.Import(rd.source.fp, rd.imported.fp, ad.AudioType);

                r.source_write_time = rd.source.FileInfo.LastWriteTime.Ticks;
                r.source_length = rd.source.FileInfo.Length;
                r.source_hash = CEM.GetFileHash(rd.source.fp);

                DB.Resource.Update(r);

                CEM.Save(ad, rd,r);
            }
        }

        public void ReImportAudio(LCID rid)
        {
            if (DB.Resource.Query(rid, out var r))
            {
                var res = CEM.LoadResource(r);

                if (res is AudioData audio)
                {
                    ReImportAudio(rid, audio);
                }
            }
        }


        public LCID ImportFont(string source_path,string save_path)
        {
            var rd = ResDto.CreateFromRdataPath(new ResPath(save_path).rp); // new ResDto(source_path);

            File.Copy(source_path, rd.imported.fp, true);

            string hash = CEM.GetFileHash(source_path);

            var res = new Font();

            var r= NewRResource(res, rd, hash);

            CEM.Save(res, rd, r);

            ILogger.GlobalLogger.Info($"ImportFont Success.{rd.rdata.rp}");

            return res.ResID;

        }

        public void ReImportFont(LCID rid)
        {
            if (DB.Resource.Query(rid, out var r))
            {
                var res = CEM.LoadResource(r);

                if (res is Font font)
                {
                    var rd = new ResDto(r);

                    // 根据你的 ImportFont 逻辑，字体文件直接覆盖拷贝即可
                    File.Copy(rd.source.fp, rd.imported.fp, true);

                    r.source_write_time = rd.source.FileInfo.LastWriteTime.Ticks;
                    r.source_length = rd.source.FileInfo.Length;
                    r.source_hash = CEM.GetFileHash(rd.source.fp);

                    DB.Resource.Update(r);
                }
            }
        }


        public void ReImportTexture(LCID rid, TextureImportFormat? format = null)
        {
            if (DB.Resource.Query(rid, out RResource r) == false) return;

            if (string.IsNullOrEmpty(r.src_path))
            {
                ILogger.GlobalLogger.Error($"ReImportTexture fail.src_path is null", 5646);
                return;
            }

            UpdateSourcePath(ref r);

            var res = ResourceManager.Instance.Load<Texture2D>(rid);

            if (res is Texture tex)
            {
                var rd = new ResDto(r);
                rd.NewThum();

                var setting = MDB.Instance.Settings.Get<TextureImportSetting>();

                var re = IImageImporter.Instance.ConvertToDDS([rd.source.fp], rd.imported.fp, format.HasValue ? (TextureFormat)format.Value : tex.Format, setting.CompressQuality, setting.MinMipmapSize, 0);

                rd.thum.CreateDir();
                IImageImporter.Instance.GenThumbnail(rd.source.fp, rd.thum.fp, 64);

                r.source_write_time = rd.source.FileInfo.LastWriteTime.Ticks;
                r.source_length = rd.source.FileInfo.Length;
                r.source_hash = CEM.GetFileHash(rd.source.fp);
                r.thum = rd.thum.rp;

                DB.Resource.Update(r);

                if (format.HasValue)
                {
                    tex.format = (TextureFormat)format;
                }

                CEM.Save(tex, rd, r);

                tex.Unload(false);

                ILogger.GlobalLogger.Info("ReImportTexture Success");
            }
        }

        static void UpdateSourcePath(ref RResource r)
        {
            if (r.copy_from.IsZero) return;

            var sp = GetSourcePath(r, 0);

            if (r.src_path != sp)
            {
                r.src_path = sp;

                MDB.Instance.Resource.Update(r);
            }
        }

        static string GetSourcePath(RResource r,int loop_times)
        {
            if (loop_times++ >= 100) throw new StackOverflowException("detected ring call");

            if (r.copy_from.IsValid)
            {
                if (MDB.Instance.Resource.Query(r.copy_from, out var c_r))
                {
                    var path = GetSourcePath(c_r, loop_times);

                    if (!string.IsNullOrEmpty(path)) return path;
                }
            }

            if (!string.IsNullOrEmpty(r.src_path))
            {
                var fp = CEM.ToFilePath(r.src_path);

                if (File.Exists(fp))
                {
                    return r.src_path;
                }
            }

            return null;
        }

        public void ImportOrUpdateTexture(string source_path,string save_path)
        {
            var rd = CreateResDto(source_path, save_path);

            if (string.IsNullOrEmpty(rd.source.rp) || DB.Resource.Query(t => t.src_path == rd.source.rp, out var r) == false)
            {
                ImportTexture(source_path, save_path);
                return;
            }

            var fi = rd.source.FileInfo;

            if (!(r.source_write_time == fi.LastWriteTime.Ticks && r.source_length == fi.Length))
            {
                var hash = CEM.GetFileHash(rd.source.fp);

                if (hash == r.source_hash)
                {
                    r.source_write_time = fi.LastWriteTime.Ticks;
                    r.source_length = fi.Length;

                    DB.Resource.Update(r);
                    return;
                }
                else
                {
                    ReImportTexture(r.rid);
                    return;
                }
            }
        }

        public LCID ImportTexture(string source_path, string save_path)
        {
            var rd = CreateResDto(source_path, save_path);

            var setting = MDB.Instance.Settings.Get<TextureImportSetting>();

            var texture_format = setting.Format;

            var re = IImageImporter.Instance.ConvertToDDS(
                [rd.source.fp],
                rd.imported.fp,
                (TextureFormat)texture_format,
                setting.CompressQuality,
                setting.MinMipmapSize,
                0);

            var tex = new Texture2D(IDSystem.Instance.ObjectID.Next(), 0, new CreateTexture2DInfo
            {
                texture_format = (TextureFormat)texture_format,
                width = (ushort)re.width,
                height = (ushort)re.height,
            });

            rd.thum.CreateDir();

            IImageImporter.Instance.GenThumbnail(rd.source.fp, rd.thum.fp, 64);

            var r = NewRResource(tex, rd, CEM.GetFileHash(rd.source.fp));

            CEM.Save(tex, rd, r);

            return tex.ResID;
        }

        public LCID ImportAudio(string source_path, string save_path)
        {
            var rd = CreateResDto(source_path, save_path);

            var res = new AudioData();

            IAudioImporter.Instance.Import(rd.source.fp, rd.imported.fp, res.AudioType);

            var r = NewRResource(res, rd, CEM.GetFileHash(rd.source.fp));

            CEM.Save(res, rd, r);

            return res.ResID;
        }

        private static ResDto CreateResDto(string source_path, string save_path)
        {
            if (string.IsNullOrEmpty(save_path))
            {
                return new ResDto(source_path);
            }

            var rd = ResDto.CreateFromRdataPath(save_path);
            rd.source = new ResPath(source_path);
            return rd;
        }

        public void CopyFolder(string from, string to)
        {
            DirectoryInfo form_dir = new DirectoryInfo(from);

            if (!form_dir.Exists)
            {
                ILogger.GlobalLogger.Error($"源文件夹不存在: {from}", 4564);
                return;
            }

            foreach (var f in form_dir.GetFiles("*.res", SearchOption.AllDirectories))
            {
                // 1. 计算当前文件相对于源文件夹的相对路径
                string relativePath = Path.GetRelativePath(from, f.FullName);

                // 2. 将相对路径组合到目标文件夹路径中
                string targetPath = Path.Combine(to, relativePath);

                // 3. 确保目标文件的父目录已创建
                string targetDir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }

                // 4. 调用您编写的 CopyResource 方法
                CopyResource(f.FullName, targetPath);
            }
        }

        public void CopyResource(string from, string to)
        {           
            var rdata = CEM.ToResPath(from);

            if (DB.Resource.Query(rdata, out var from_record) == false) return;

            ResDto from_rd = new(from_record);

            ResDto to_rd = ResDto.CreateFromRdataPath(to);
            to_rd.source = new ResPath(from_rd.source.fp);

            var sd = CEM.LoadSD(from_rd.rdata.fp);

            var type = TypeMapper.Map(sd.type);

            if(type==null)
            {
                ILogger.GlobalLogger.Error($"copy fail. {sd.type} is missing",555);
                return;
            }

            if(type.IsAssignableTo(typeof(SceneBase)))
            {
                SceneBase old = CEM.CreateResource(sd) as SceneBase;

                var clone= PrefabSynchronizer.Clone(old);

                var new_res = clone.scene;

                var new_record = NewRResource(new_res, to_rd, from_record.source_hash, from_record.rid);

                CEM.Save(new_res, to_rd, new_record);

                new_res.Dispose();
            }
            else
            {
                sd.kvs["ResID"] = IDSystem.Instance.ObjectID.Next();

                using var sc = StackContext.NewWhenCurrEmpty(false);

                Resource new_res = CEM.CreateResource(sd);

                if (!string.IsNullOrEmpty(from_rd.imported.fp))
                {
                    if (from_rd.imported.FileInfo?.Exists == true)
                    {
                        File.Copy(from_rd.imported.fp, to_rd.imported.fp);
                    }
                }

                if (!string.IsNullOrEmpty(from_rd.thum.fp))
                {
                    if (from_rd.thum.FileInfo?.Exists == true)
                    {
                        File.Copy(from_rd.thum.fp, to_rd.thum.fp);
                    }
                }

                var new_record = NewRResource(new_res, to_rd, from_record.source_hash, from_record.rid);

                CEM.Save(new_res, to_rd, new_record);
            }
        }

        public void ImageGrid(string[] _paths, string save_path, int row, int col, Vector2 grid_size)
        {
            var paths = _paths.Select(t => new ResPath(t)).ToArray();

            var rd = new ResDto(save_path);

            var setting = MDB.Instance.Settings.Get<TextureImportSetting>();

            var texture_format = setting.Format;

            const int mipmap_min_size = 32;

            var re = IImageImporter.Instance.ImageGrid(paths.Select(t => t.fp).ToArray(), rd.imported.fp, row, col, grid_size, (TextureFormat)texture_format, setting.CompressQuality, mipmap_min_size);

            IImageImporter.Instance.GenThumbnail(paths[0].fp, rd.thum.fp, 64);

            CreateTexture2DArrayInfo info = new()
            {
                width = re.width,
                height = re.height,
                layer = 1,
                is_readonly = true,
                texture_format = (TextureFormat)texture_format,
            };

            var tex = new Texture2DArray(IDSystem.Instance.ObjectID.Next(), 0, info);

            RResource new_record = new RResource(
                   tex.ResID
                 , MDB.Instance.ProjectGuid
                 , Path.GetFileNameWithoutExtension(rd.rdata.rp)
                 , tex.ResourceType
                 , rd.rdata.rp
                 , rd.imported.rp
                 , CombineFP(paths)
                 , rd.thum.rp
                 , 0
                 , 0
                 , "");

            new_record.tgs = tex.GetTagGroupData();

            DB.Resource.Insert(new_record);

            CEM.Save(tex, rd, new_record);

            ILogger.GlobalLogger.Info($"ImageGrid Success {rd.rdata.rp}");
        }

        void IAssetManager.GenIBL(TextureCubeMap sky, ushort pfem_size, string path)
        {
            AssetMananger.GenIBL(sky, pfem_size, path);
        }

        void IAssetManager.Import(ImportJob job)
        {
            _Import(job);
        }

        public void SaveAsMeshAsset(IMeshData md,string path)
        {
            var rd = ResDto.CreateFromRdataPath(path);

            IMeshImporter.Instance.Write(rd.imported.fp, md);

            var mesh = new Mesh
            {
                Bounds = Mesh.RecalculateBounds(md.GetVertexSpan())
            };

            var r = NewRResource(mesh, rd, "");

            CEM.Save(mesh, rd.rdata.fp, r);
        }

        public bool TryGetSourceImage(string res_url, out string[] file_path)
        {
            if (MDB.Instance.Resource.Query(res_url, out var r))
            {
                if (!string.IsNullOrEmpty(r.src_path))
                {
                    var temp = r.src_path.Split(',');

                    var re = new List<string>();

                    foreach(var t in temp)
                    {
                        var rp = new ResPath(t);

                        if(rp.FileInfo?.Exists==true)
                        {
                            re.Add(rp.fp);
                        }
                    }

                    if (re.Count > 0)
                    {
                        file_path = re.ToArray();
                        return true;
                    }
                }
            }

            file_path = [];
            return false;
        }

        #endregion
    }
}
