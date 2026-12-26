using LazyCat.Core;
using LazyCat.Core.Animations;
using LazyCat.Core.DB;
using LazyCat.Core.Settings;
using LazyCat.Graphic;
using SharpAssimp;
using System.Numerics;
using System.Runtime.InteropServices;
using Mesh = LazyCat.Core.Mesh;

namespace LazyCat.EditorImplement
{
    internal class MeshImporter : IMeshImporter
    {

        class ImportContext
        {
            public SharpAssimp.Scene ascene;

            public readonly Dictionary<int, Mesh> meshs = new();
            public readonly Dictionary<string, Texture> texs = new();
            public readonly Dictionary<int, Core.Material> mats = new();
            public readonly HashSet<SharpAssimp.Node> bones = new();

            public PrefabInfo root_prefab_info;

            //public Skeleton SceneSkeleton;
        }

        static string FindTexture(string modelPath, string rawFilePath)
        {
            string modelDir = Path.GetDirectoryName(modelPath);
            string fileName = Path.GetFileName(rawFilePath);

            // --- 1. 尝试原始相对路径 (针对 ../textures 这种情况) ---
            // Path.Combine 会自动处理 ../ 这种符号
            string path1 = Path.GetFullPath(Path.Combine(modelDir, rawFilePath));
            if (File.Exists(path1)) return path1;

            // --- 2. 尝试在模型同级目录找 ---
            string path2 = Path.Combine(modelDir, fileName);
            if (File.Exists(path2)) return path2;

            string[] guessFolders = [
             "../textures",
             "textures",
             ];

            foreach (var folder in guessFolders)
            {
                string path = Path.GetFullPath(Path.Combine(modelDir, folder, fileName));

                if (File.Exists(path)) return path;
            }

            return null;
        }



        public void ImportScene(string source_path, string save_floder, string name, float mesh_optimize_target_error = -1)
        {
            var setting = MDB.Instance.Settings.Get<TextureImportSetting>();

            using var importer = new AssimpContext();

            SharpAssimp.Scene scene = importer.ImportFile(source_path, PostProcessSteps.Triangulate);

            var sub_folder = save_floder;

            var mesh_dir = Path.Combine(sub_folder, "Meshs");

            var mat_dir = Path.Combine(sub_folder, "Mats");

            var tex_dir = Path.Combine(sub_folder, "Texs");

            var anima_dir = Path.Combine(sub_folder, "Animation");

            ImportContext context = new ImportContext();

            context.ascene = scene;

            for (int i = 0; i < scene.TextureCount; i++)
            {
                var atex = scene.Textures[i];

                var path = Path.Combine(tex_dir, $"Tex_{i}");

                var rd = ResDto.CreateFromRdataPath(path);

                //放外面可能产生没必要的目录
                Directory.CreateDirectory(tex_dir);

                var size= SaveTex(rd, atex, setting);

                var res = CreateTexRes(rd, setting.Format,size);

                context.texs.Add($"*{i}", res);
            }

            var model_dir = Path.GetDirectoryName(source_path);

            for (int i = 0; i < scene.MaterialCount; i++)
            {
                var amat = scene.Materials[i];

                foreach (var t in amat.GetAllMaterialTextures())
                {
                    string raw_path = t.FilePath;

                    if (string.IsNullOrEmpty(raw_path) || raw_path.StartsWith("*")) continue;

                    if (context.texs.ContainsKey(raw_path)) continue;

                    var t_path = FindTexture(model_dir, raw_path);

                    if (t_path != null)
                    {
                        var fi = new FileInfo(t_path);

                        if (fi.Exists)
                        {
                            var path = Path.Combine(tex_dir, $"Tex_{context.texs.Count}");

                            var rd = ResDto.CreateFromRdataPath(path);

                            var size= SaveTex(rd, fi, setting);

                            var res = CreateTexRes(rd, setting.Format,size);

                            context.texs.Add(raw_path, res);
                        }
                    }
                }
            }

            for (int i = 0; i < scene.MaterialCount; i++)
            {
                var amat = scene.Materials[i];

                string safeMatName = amat.Name;
                if (string.IsNullOrEmpty(safeMatName)) safeMatName = $"Mat_{i}";
                else
                {
                    foreach (char c in Path.GetInvalidFileNameChars())
                    {
                        safeMatName = safeMatName.Replace(c, '_');
                    }
                }

                var path = Path.Combine(mat_dir, safeMatName);

                var rd = ResDto.CreateFromRdataPath(path);

                var res = CreateMatRes(rd, amat, context, mat_dir);

                if (res == null) continue;

                context.mats.Add(i, res);
            }

           // SaveSkeleton(context, sub_folder);

            for (int i = 0; i < scene.Meshes.Count; i++)
            {
                var mesh = scene.Meshes[i];

                var path = Path.Combine(mesh_dir, $"{Path.GetFileNameWithoutExtension(mesh.Name)}_{i}");

                var rd = ResDto.CreateFromRdataPath(path);

                Directory.CreateDirectory(mesh_dir);

                var bb= SaveMesh(mesh, context, rd.imported.fp, mesh_optimize_target_error);
              
                var res = CreateMeshRes(rd,bb);

                context.meshs.Add(i, res);

            }

            for (int i = 0; i < scene.Animations.Count; i++)
            {
                var anim= scene.Animations[i];

                string safeAnimName = GetSafeFilename(anim.Name, $"Anim_{i}");

                var path = Path.Combine(anima_dir, safeAnimName);

                var rd = ResDto.CreateFromRdataPath(path);

                var anima = new Core.Animation();
                var r = NewRResource(anima, rd, "");

                ConvertAnimation(anima, anim, context, rd.imported.fp, true);

                Directory.CreateDirectory(anima_dir);

                CEM.Save(anima, rd, r);
            }

            Prefab prefab = new Prefab();

            var s = MDB.Instance.Settings.Get<SceneSetting>();

            prefab.Environment = ResourceManager.Instance.Load<Core.Environment>(s.DefaultEnvironment);

            var root_node = prefab.NewNode();
            root_node.prefab_info = new PrefabInfo
            {
                guid = LCID.NewID(),
                type = 2,
                prefab_res_id = prefab.ResID,
                root_id = root_node.ObjectID,
                version = prefab.Version
            };

            context.root_prefab_info = root_node.prefab_info;

            root_node.Name = "Prefab";

            prefab.Root = root_node;

            var node= root_node.NewChildNode();
            node.Name = "node";
            node.prefab_info = context.root_prefab_info;
            node.prefab_info.guid = LCID.NewID();

            if (context.ascene.Animations.Count != 0)
            {
                node.AddComponent<AnimationPlayer>();
            }

            BuildTree(node, scene.RootNode, context);

            {
                var rd = ResDto.CreateFromRdataPath(Path.Combine(sub_folder, name));
                var r = NewRResource(prefab, rd, "");
                CEM.Save(prefab, rd, r);
            }

            prefab.Dispose();
        }

        private static string GetSafeFilename(string originalName, string fallback)
        {
            if (string.IsNullOrEmpty(originalName)) return fallback;

            // 1. 如果名字里带有路径或后缀（如 .anim），先尝试只取文件名部分
            string safeName = Path.GetFileNameWithoutExtension(originalName);

            // 2. 获取当前操作系统定义的所有非法文件名字符，并统一替换为下划线
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                safeName = safeName.Replace(c, '_');
            }

            return safeName;
        }



        static Vector2 SaveTex(ResDto rd, FileInfo fi, TextureImportSetting setting)
        {

            var re= IImageImporter.Instance.ConvertToDDS([fi.FullName], rd.imported.fp, (TextureFormat)setting.Format, setting.CompressQuality, setting.MinMipmapSize, 0);

            rd.thum.CreateDir();

            IImageImporter.Instance.GenThumbnail(fi.FullName, rd.thum.fp, 64);

            return new Vector2(re.width, re.height);
        }

        static Vector2 SaveTex(ResDto rd, EmbeddedTexture tex, TextureImportSetting setting)
        {
            Vector2 size;

            if (tex.HasCompressedData)
            {
                var ext = tex.CompressedFormatHint;

                string temp_path = Path.Combine(Path.GetTempPath(), "LazyCat", Guid.NewGuid().ToString() + $".{ext}");

                var fi = new FileInfo(temp_path);

                if (fi.Directory.Exists == false) fi.Directory.Create();

                File.WriteAllBytes(temp_path, tex.CompressedData);

                var re= IImageImporter.Instance.ConvertToDDS([temp_path], rd.imported.fp, (TextureFormat)setting.Format, setting.CompressQuality, setting.MinMipmapSize,0);

                size = new Vector2(re.width, re.height);

                rd.thum.CreateDir();

                IImageImporter.Instance.GenThumbnail(fi.FullName, rd.thum.fp, 64);

                fi.Delete();
            }
            else
            {
                var ba = MemoryMarshal.AsBytes(tex.NonCompressedData);

                var re = IImageImporter.Instance.ConvertToDDS(ba, tex.Width, tex.Height, rd.imported.fp, (TextureFormat)setting.Format, setting.CompressQuality, setting.MinMipmapSize);

                size=new Vector2(re.width,re.height);

                rd.thum.CreateDir();

                IImageImporter.Instance.GenThumbnail(ba, tex.Width, tex.Height, TextureFormat.Rgba8, rd.thum.fp, 32);
            }

            return size;
        }

        static void BuildTree(Core.Node cnode, SharpAssimp.Node anode,ImportContext dto)
        {
            cnode.Name = anode.Name;

            {
                var mat = System.Numerics.Matrix4x4.Transpose(anode.Transform);

                System.Numerics.Matrix4x4.Decompose(mat, out var s, out var q, out var p);

                cnode.LocalPosition = p;
                cnode.LocalRotation = q;
                cnode.LocalScale = s;
            }

            if (anode.HasMeshes)
            {
                if (dto.meshs.TryGetValue(anode.MeshIndices[0], out var mesh))
                {
                    Render render;

                    if (dto.ascene.Meshes[anode.MeshIndices[0]].HasBones)
                    {
                        var mr = cnode.AddComponent<SkinnedMeshRender>();

                        mr.Geometry = mesh;

                        render = mr;
                    }
                    else
                    {
                        var mr = cnode.AddComponent<MeshRender>();

                        mr.Geometry = mesh;

                        render = mr;
                    }

                    if (anode.MeshIndices.Count > 1)
                    {
                        ILogger.GlobalLogger.Warning($"mesh {anode.Name} has {anode.MeshIndices.Count} submeshes, only first imported");
                    }

                    var amesh = dto.ascene.Meshes[anode.MeshIndices[0]];

                    if (dto.mats.Count == 0)
                    {
                        if(amesh.HasVertexColors(0))
                        {
                            render.Material = ResourceManager.Instance.Load<Core.Material>(IDSystem.MatVC);
                        }
                    }
                    else
                    {
                        if (amesh.MaterialIndex >= 0)
                        {
                            if (dto.mats.TryGetValue(amesh.MaterialIndex, out var mat))
                            {
                                render.Material = mat;
                            }
                        }
                    }
                }
            }

            for (int i = 0; i < anode.ChildCount; i++)
            {
                var child = cnode.NewChildNode();

                child.prefab_info = dto.root_prefab_info;
                child.prefab_info.guid = LCID.NewID();

                if (dto.bones.Contains(anode.Children[i]))
                {
                    child.AddComponent<Core.Bone>();
                }

                BuildTree(child, anode.Children[i], dto);
            }
        }

        static Core.Material CreateMatRes(ResDto rd, SharpAssimp.Material amat, ImportContext dto,string mat_dir)
        {
            ShaderBase shader;

            if(amat.GetAllMaterialTextures().Any()==false)
            {
                return null;
            }
            else
            {
                shader = ResourceManager.Instance.LoadShader<PBRShader>();
            }

            var mat = new Core.Material();
            mat.Shader = shader;
            var r = NewRResource(mat, rd, "");

            if (amat.HasTextureDiffuse && dto.texs.TryGetValue(amat.TextureDiffuse.FilePath, out var albedo))
            {
                mat.SetPara(nameof(PBRShader.ALBEDO_TEX), albedo);
            }

            if (amat.HasTextureNormal && dto.texs.TryGetValue(amat.TextureNormal.FilePath, out var normal))
            {
                mat.SetPara(nameof(PBRShader.NORMAL_TEX), normal);
            }

            if (amat.HasTextureAmbient && dto.texs.TryGetValue(amat.TextureAmbient.FilePath, out var ao))
            {
                mat.SetPara(nameof(PBRShader.AO_TEX), ao);
            }


            Directory.CreateDirectory(mat_dir);

            CEM.Save(mat, rd, r);

            return mat;
        }

        static Texture2D CreateTexRes(ResDto rd, TextureImportFormat f,Vector2 size)
        {
            var mesh = new Texture2D(IDSystem.Instance.ObjectID.Next(), 0, new CreateTexture2DInfo
            {
                height = (ushort)size.Y,
                width = (ushort)size.X,
                texture_format = (TextureFormat)f,
            });

            var r = NewRResource(mesh, rd, "");
            CEM.Save(mesh, rd, r);

            return mesh;
        }

        static Mesh CreateMeshRes(ResDto rd, Core.BoundingBox bb)
        {
            var mesh = new Mesh();
            mesh.Bounds = bb;
            var r = NewRResource(mesh, rd, "");
            CEM.Save(mesh, rd, r);

            return mesh;
        }

        static RResource NewRResource(Resource resource, ResDto rd, string hash)
        {
            var fi = rd.source.FileInfo;

            RResource new_record = new RResource(
                  resource.ResID
                , MDB.Instance.ProjectGuid
                , Path.GetFileNameWithoutExtension(rd.rdata.rp)
                , resource.ResourceType
                , rd.rdata.rp
                , rd.imported.rp
                , rd.source.rp
                , rd.thum.rp
                , fi?.Exists == true ? fi.LastWriteTime.Ticks : 0
                , fi?.Exists == true ? fi.Length : 0
                , hash);

            new_record.tgs = resource.GetTagGroupData();

            MDB.Instance.Resource.Insert(new_record);

            return new_record;
        }

        static void ConvertAnimation(
           Core.Animation canima,
           SharpAssimp.Animation aanima,
           ImportContext context,
           string save_path,
           bool enableKeyframeReduction = false,
           float vector3Tolerance = 0.001f,
           float quaternionTolerance = 0.001f)
        {
            // 1. 设置动画基础属性
            double ticksPerSecond = aanima.TicksPerSecond > 0 ? aanima.TicksPerSecond : 30.0;
            canima.FPS = aanima.TicksPerSecond > 0 ? (int)Math.Round(aanima.TicksPerSecond) : 30;

            canima.Duration = (int)Math.Round((aanima.DurationInTicks / ticksPerSecond) * canima.FPS);
            canima.WrapMode = AnimationWrapMode.Loop;
            canima.EnableRootMotion = false;
            canima.IsAdditive = false;

            var v3TracksList = new List<AnimationTrackV3>();
            var rotationTracksList = new List<AnimationTrackQ>();

            // 2. 转换 SharpAssimp 节点的动画通道
            if (aanima.NodeAnimationChannels != null)
            {
                foreach (var channel in aanima.NodeAnimationChannels)
                {
                    string nodeName = channel.NodeName;
                    bool isRoot = IsRootNode(nodeName, context);

                    // 转换平移 (Position Keys) -> AnimationTrackV3
                    if (channel.PositionKeyCount > 0)
                    {
                        var track = new AnimationTrackV3
                        {
                            Path = GetPositionPath(nodeName, context),
                            Interpolate = AnimInterpolation.Linear,
                            Type = isRoot ? (byte)2 : (byte)0
                        };
                        track.PathHash = CEM.GetDeterministicHashCode(track.Path);

                        int keyCount = channel.PositionKeyCount;
                        var tempValues = new Vector3[keyCount];
                        var tempFrames = new int[keyCount];

                        for (int i = 0; i < keyCount; i++)
                        {
                            var key = channel.PositionKeys[i];
                            tempValues[i] = new Vector3((float)key.Value.X, (float)key.Value.Y, (float)key.Value.Z);

                            double timeInSeconds = key.Time / ticksPerSecond;
                            tempFrames[i] = (int)Math.Round(timeInSeconds * canima.FPS);
                        }

                        // 进行关键帧稀疏化
                        if (enableKeyframeReduction)
                        {
                            SimplifyVector3Track(tempValues, tempFrames, vector3Tolerance, out track.Values, out track.Frames);
                        }
                        else
                        {
                            track.Values = tempValues;
                            track.Frames = tempFrames;
                        }

                        v3TracksList.Add(track);
                    }

                    // 转换旋转 (Rotation Keys) -> AnimationTrackQ
                    if (channel.RotationKeyCount > 0)
                    {
                        var track = new AnimationTrackQ
                        {
                            Path = GetRotationPath(nodeName, context),
                            Type = isRoot ? (byte)1 : (byte)0
                        };
                        track.PathHash = CEM.GetDeterministicHashCode(track.Path);

                        int keyCount = channel.RotationKeyCount;
                        var tempValues = new System.Numerics.Quaternion[keyCount];
                        var tempFrames = new int[keyCount];

                        for (int i = 0; i < keyCount; i++)
                        {
                            var key = channel.RotationKeys[i];
                            tempValues[i] = new System.Numerics.Quaternion((float)key.Value.X, (float)key.Value.Y, (float)key.Value.Z, (float)key.Value.W);

                            double timeInSeconds = key.Time / ticksPerSecond;
                            tempFrames[i] = (int)Math.Round(timeInSeconds * canima.FPS);
                        }

                        // 进行关键帧稀疏化
                        if (enableKeyframeReduction)
                        {
                            SimplifyQuaternionTrack(tempValues, tempFrames, quaternionTolerance, out track.Values, out track.Frames);
                        }
                        else
                        {
                            track.Values = tempValues;
                            track.Frames = tempFrames;
                        }

                        rotationTracksList.Add(track);
                    }

                    // 转换缩放 (Scaling Keys) -> AnimationTrackV3
                    if (channel.ScalingKeyCount > 0)
                    {
                        var track = new AnimationTrackV3
                        {
                            Path = GetScalePath(nodeName, context),
                            Interpolate = AnimInterpolation.Linear,
                            Type = 0
                        };
                        track.PathHash = CEM.GetDeterministicHashCode(track.Path);

                        int keyCount = channel.ScalingKeyCount;
                        var tempValues = new Vector3[keyCount];
                        var tempFrames = new int[keyCount];

                        for (int i = 0; i < keyCount; i++)
                        {
                            var key = channel.ScalingKeys[i];
                            tempValues[i] = new Vector3((float)key.Value.X, (float)key.Value.Y, (float)key.Value.Z);

                            double timeInSeconds = key.Time / ticksPerSecond;
                            tempFrames[i] = (int)Math.Round(timeInSeconds * canima.FPS);
                        }

                        // 进行关键帧稀疏化
                        if (enableKeyframeReduction)
                        {
                            SimplifyVector3Track(tempValues, tempFrames, vector3Tolerance, out track.Values, out track.Frames);
                        }
                        else
                        {
                            track.Values = tempValues;
                            track.Frames = tempFrames;
                        }

                        v3TracksList.Add(track);
                    }
                }
            }

            canima.V3Tracks = v3TracksList.ToArray();
            canima.RotationTracks = rotationTracksList.ToArray();

            canima.V2Tracks = Array.Empty<AnimationTrackV2>();
            canima.V4Tracks = Array.Empty<AnimationTrackV4>();
            canima.FloatTracks = Array.Empty<AnimationTrackF>();
            canima.DiscreteTracks = Array.Empty<AnimationTrackL>();

            // 3. 计算简易包围盒
            Vector3 min = new Vector3(float.MaxValue);
            Vector3 max = new Vector3(float.MinValue);
            bool hasPoints = false;

            foreach (var track in v3TracksList)
            {
                if (track.Path.EndsWith($"{PropertyPathHandler.PRO_MARK}{nameof(Core.Node.LocalPosition)}"))
                {
                    foreach (var val in track.Values)
                    {
                        min = Vector3.Min(min, val);
                        max = Vector3.Max(max, val);
                        hasPoints = true;
                    }
                }
            }

            canima.Bounds = hasPoints ? new Core.BoundingBox(min, max) : new Core.BoundingBox(new Vector3(-1), new Vector3(1));
        }


        #region 补全的辅助方法

        /// <summary>
        /// 对 Vector3 轨道（平移、缩放）执行前向贪婪稀疏化简化算法
        /// </summary>
        private static void SimplifyVector3Track(
            Vector3[] srcValues,
            int[] srcFrames,
            float tolerance,
            out Vector3[] dstValues,
            out int[] dstFrames)
        {
            int count = srcValues.Length;
            if (count <= 2)
            {
                dstValues = srcValues;
                dstFrames = srcFrames;

                // 如果输入正好是 2 帧，且两帧数值几乎相同，则允许只保留首帧（时间对准第 0 帧）
                if (count == 2 && Vector3.Distance(srcValues[0], srcValues[1]) <= tolerance)
                {
                    dstValues = new Vector3[] { srcValues[0] };
                    dstFrames = new int[] { 0 };
                }
                return;
            }

            var keep = new List<int> { 0 };
            int lastKept = 0;

            for (int next = 2; next < count; next++)
            {
                bool canDrop = true;
                // 检查在 lastKept 和 proposed next 之间的所有关键帧
                // 如果丢弃它们，依靠线性插值重建的误差是否在容差范围内
                for (int mid = lastKept + 1; mid < next; mid++)
                {
                    float t = (float)(srcFrames[mid] - srcFrames[lastKept]) / (srcFrames[next] - srcFrames[lastKept]);
                    Vector3 interp = Vector3.Lerp(srcValues[lastKept], srcValues[next], t);

                    if (Vector3.Distance(srcValues[mid], interp) > tolerance)
                    {
                        canDrop = false;
                        break;
                    }
                }

                if (!canDrop)
                {
                    // 说明 next - 1 帧是关键帧，不能再合并了，必须强制保留
                    keep.Add(next - 1);
                    lastKept = next - 1;
                }
            }

            // 始终保留最后一帧
            keep.Add(count - 1);

            // 组装压缩后的输出数据
            int keptCount = keep.Count;
            dstValues = new Vector3[keptCount];
            dstFrames = new int[keptCount];
            for (int i = 0; i < keptCount; i++)
            {
                dstValues[i] = srcValues[keep[i]];
                dstFrames[i] = srcFrames[keep[i]];
            }

            // 新增：如果最终保留的只有首尾两帧，且两帧数值在容差内几乎相同，则允许进一步极限压缩至仅保留首帧
            if (dstValues.Length == 2 && Vector3.Distance(dstValues[0], dstValues[1]) <= tolerance)
            {
                dstValues = new Vector3[] { dstValues[0] };
                dstFrames = new int[] { 0 };
            }
        }

        /// <summary>
        /// 对 Quaternion 轨道（旋转）执行基于 Slerp 和绝对点积偏差的前向贪婪稀疏化简化算法
        /// </summary>
        private static void SimplifyQuaternionTrack(
            System.Numerics.Quaternion[] srcValues,
            int[] srcFrames,
            float tolerance,
            out System.Numerics.Quaternion[] dstValues,
            out int[] dstFrames)
        {
            int count = srcValues.Length;
            if (count <= 2)
            {
                dstValues = srcValues;
                dstFrames = srcFrames;

                // 如果输入正好是 2 帧，且两帧数值几乎相同，则允许只保留首帧（时间对准第 0 帧）
                if (count == 2)
                {
                    float dot = Math.Abs(System.Numerics.Quaternion.Dot(srcValues[0], srcValues[1]));
                    if (1.0f - dot <= tolerance)
                    {
                        dstValues = new System.Numerics.Quaternion[] { srcValues[0] };
                        dstFrames = new int[] { 0 };
                    }
                }
                return;
            }

            var keep = new List<int> { 0 };
            int lastKept = 0;

            for (int next = 2; next < count; next++)
            {
                bool canDrop = true;
                for (int mid = lastKept + 1; mid < next; mid++)
                {
                    float t = (float)(srcFrames[mid] - srcFrames[lastKept]) / (srcFrames[next] - srcFrames[lastKept]);
                    // 使用球面线性插值 Slerp
                    var interp = System.Numerics.Quaternion.Slerp(srcValues[lastKept], srcValues[next], t);

                    // 计算四元数间的绝对点积。Math.Abs 用于处理四元数表示旋转时的 Antipodal 双重覆盖特性
                    float dot = Math.Abs(System.Numerics.Quaternion.Dot(srcValues[mid], interp));

                    // 绝对点积为 1.0f 时代表完美对齐，1.0f - dot 代表误差分量
                    if (1.0f - dot > tolerance)
                    {
                        canDrop = false;
                        break;
                    }
                }

                if (!canDrop)
                {
                    keep.Add(next - 1);
                    lastKept = next - 1;
                }
            }

            keep.Add(count - 1);

            int keptCount = keep.Count;
            dstValues = new System.Numerics.Quaternion[keptCount];
            dstFrames = new int[keptCount];
            for (int i = 0; i < keptCount; i++)
            {
                dstValues[i] = srcValues[keep[i]];
                dstFrames[i] = srcFrames[keep[i]];
            }

            // 新增：如果最终保留的只有首尾两帧，且两帧旋转非常接近，则允许进一步极限压缩至仅保留首帧
            if (dstValues.Length == 2)
            {
                float dot = Math.Abs(System.Numerics.Quaternion.Dot(dstValues[0], dstValues[1]));
                if (1.0f - dot <= tolerance)
                {
                    dstValues = new System.Numerics.Quaternion[] { dstValues[0] };
                    dstFrames = new int[] { 0 };
                }
            }
        }

        private static string GetPositionPath(string nodeName, ImportContext context)
        {
            var node = FindNode(context.ascene.RootNode, nodeName);
            string relPath = node != null ? GetRelativePath(node, context.ascene.RootNode) : nodeName;
            return $"{relPath}{PropertyPathHandler.PRO_MARK}{nameof(Core.Node.LocalPosition)}";
        }

        private static string GetRotationPath(string nodeName, ImportContext context)
        {
            var node = FindNode(context.ascene.RootNode, nodeName);
            string relPath = node != null ? GetRelativePath(node, context.ascene.RootNode) : nodeName;
            return $"{relPath}{PropertyPathHandler.PRO_MARK}{nameof(Core.Node.LocalRotation)}";
        }

        private static string GetScalePath(string nodeName, ImportContext context)
        {
            var node = FindNode(context.ascene.RootNode, nodeName);
            string relPath = node != null ? GetRelativePath(node, context.ascene.RootNode) : nodeName;
            return $"{relPath}{PropertyPathHandler.PRO_MARK}{nameof(Core.Node.LocalScale)}";
        }

        private static bool IsRootNode(string nodeName, ImportContext context)
        {
            if (context == null || context.ascene == null) return false;

            // 1. 如果它是 SharpAssimp 场景的 RootNode
            if (context.ascene.RootNode?.Name == nodeName) return true;

            // 2. 从骨架树结构层级进行分析
            var node = FindNode(context.ascene.RootNode, nodeName);
            if (node != null && context.bones.Contains(node))
            {
                // 如果它的任何祖先节点同样在 bones 集合中，说明它在骨骼链条中并非“最顶端根骨骼”
                var parent = node.Parent;
                while (parent != null)
                {
                    if (context.bones.Contains(parent))
                    {
                        return false;
                    }
                    parent = parent.Parent;
                }
                return true; // 是最顶端的骨骼
            }

            return false;
        }

        #endregion

        /// <summary>
        /// 纯 C# 实现：过滤废弃顶点，重映射索引，并挤压所有顶点流
        /// </summary>
        static void CompactAndRemapInCSharp(
            uint[] simplifiedIndices,
            out uint[] newIndices,
            ref Vector3[] vertices,
            ref Vector2[] uvs,
            ref Vector3[] normals,
            ref Vector4[] colors,
            ref Vector3[] tangents,
            ref Vector2[] uvs2,
            ref BoneWeights[] bonesData)
        {
            int oldVertexCount = vertices.Length;
            int[] oldToNew = new int[oldVertexCount];
            Array.Fill(oldToNew, -1); // -1 表示此顶点被抛弃

            int newVertexCount = 0;

            // 1. 第一遍遍历索引：标记哪些顶点被留下了，并为其分配全新的连续编号 (0, 1, 2...)
            for (int i = 0; i < simplifiedIndices.Length; i++)
            {
                uint oldIdx = simplifiedIndices[i];
                if (oldToNew[oldIdx] == -1) // 第一次遇到这个顶点
                {
                    oldToNew[oldIdx] = newVertexCount;
                    newVertexCount++;
                }
            }

            // 2. 根据实际留下的新顶点数，创建紧凑的新数组
            Vector3[] newVertices = new Vector3[newVertexCount];
            Vector2[] newUvs = uvs.Length > 0 ? new Vector2[newVertexCount] : [];
            Vector3[] newNormals = normals.Length > 0 ? new Vector3[newVertexCount] : [];
            Vector4[] newColors = colors.Length > 0 ? new Vector4[newVertexCount] : [];
            Vector3[] newTangents = tangents.Length > 0 ? new Vector3[newVertexCount] : [];
            Vector2[] newUvs2 = uvs2.Length > 0 ? new Vector2[newVertexCount] : [];
            BoneWeights[] newBonesData = bonesData.Length > 0 ? new BoneWeights[newVertexCount] : [];

            // 3. 遍历旧顶点：把留下的顶点数据按新编号复制到新数组中
            for (int oldIdx = 0; oldIdx < oldVertexCount; oldIdx++)
            {
                int newIdx = oldToNew[oldIdx];
                if (newIdx != -1) // 这个顶点被用到了！
                {
                    newVertices[newIdx] = vertices[oldIdx];
                    if (uvs.Length > 0) newUvs[newIdx] = uvs[oldIdx];
                    if (normals.Length > 0) newNormals[newIdx] = normals[oldIdx];
                    if (colors.Length > 0) newColors[newIdx] = colors[oldIdx];
                    if (tangents.Length > 0) newTangents[newIdx] = tangents[oldIdx];
                    if (uvs2.Length > 0) newUvs2[newIdx] = uvs2[oldIdx];
                    if (bonesData.Length > 0) newBonesData[newIdx] = bonesData[oldIdx];
                }
            }

            // 4. 重映射索引数组：将旧顶点索引更新为全新的连续索引
            newIndices = new uint[simplifiedIndices.Length];
            for (int i = 0; i < simplifiedIndices.Length; i++)
            {
                newIndices[i] = (uint)oldToNew[simplifiedIndices[i]];
            }

            // 5. 替换原引用 (此时旧的顶点流全被抛弃，等待 GC 回收)
            vertices = newVertices;
            uvs = newUvs;
            normals = newNormals;
            colors = newColors;
            tangents = newTangents;
            uvs2 = newUvs2;
            bonesData = newBonesData;
        }

        static Vector3[] GenNormal(uint[] index, Vector3[] vertex)
        {
            return CEM.CalculateNormal(vertex.AsSpan(), CEM.As<uint,int>(index)).ToArray();
        }


        public unsafe IMeshData Simplify(IMeshData input, float mesh_optimize_target_error, bool color_refer = false)
        {
            if (input == null) return null;

            var srcIndicesSpan = input.GetIndexSpan();
            var srcVerticesSpan = input.GetVertexSpan();
            var srcExSpan = input.GetExDataSpan();
            var srcBonesSpan = input.GetBones();
            var srcOffsetsSpan = input.GetBoneOffsets();
            var srcBoneWeightsSpan = input.GetBoneWeights();

            int srcIndexCount = srcIndicesSpan.Length;
            int srcVertexCount = srcVerticesSpan.Length;

            // 如果未启用简化或网格为空，直接全量复制生成新的 MeshData2
            if (mesh_optimize_target_error <= 0 || srcIndexCount == 0 || srcVertexCount == 0)
            {
                return CloneMeshData(input);
            }

            // 1. 准备源数据与目标索引缓存
            uint[] simplifiedIndices = new uint[srcIndexCount];
            nuint simplifiedIndexCount = 0;
            nuint targetIndexCount = 0; // 0 表示完全由 error 容差阈值驱动

            fixed (int* pSrcIndices = srcIndicesSpan)
            fixed (Vector3* pVertices = srcVerticesSpan)
            fixed (uint* pDstIndices = simplifiedIndices)
            {
                // 尝试从 ExData 中提取顶点颜色（如果有）以进行多属性保真简化
                bool hasColors = false;
                Vector4[] colors = null;

                if (input.HasExData && srcExSpan.Length == srcVertexCount)
                {
                    // 如果你的 MeshDataBlock 中包含 Color 字段，可提取出来：
                    // 此处演示如存在颜色则提取（若无单独颜色字段，可保持 hasColors = false 进入常规几何简化）
                    colors = new Vector4[srcVertexCount];
                    for (int i = 0; i < srcVertexCount; i++)
                    {
                        colors[i] = srcExSpan[i].color; // 请根据你的 MeshDataBlock 实际颜色字段名对应
                        if (colors[i] != Vector4.Zero && colors[i] != Vector4.One)
                        {
                            hasColors = true;
                        }
                    }
                }

                // 情况 A：带有顶点属性/颜色感知简化
                if (color_refer && hasColors && colors != null)
                {
                    Span<float> colorWeights = [1.0f, 1.0f, 1.0f, 1.0f];
                    fixed (Vector4* pColors = colors)
                    fixed (float* pWeights = colorWeights)
                    {
                        simplifiedIndexCount = MeshOptimizer.SimplifyWithAttributes(
                            destination: pDstIndices,
                            indices: (uint*)pSrcIndices,
                            indexCount: (nuint)srcIndexCount,
                            vertexPositions: (float*)pVertices,
                            vertexCount: (nuint)srcVertexCount,
                            vertexPositionsStride: (nuint)sizeof(Vector3),
                            vertexAttributes: (float*)pColors,
                            vertexAttributesStride: (nuint)sizeof(Vector4),
                            attributeWeights: pWeights,
                            attributeCount: 4,
                            vertexLock: null,
                            targetIndexCount: targetIndexCount,
                            targetError: mesh_optimize_target_error,
                            options: 0
                        );
                    }
                }
                // 情况 B：纯位置/几何特征边缘折叠简化
                else
                {
                    simplifiedIndexCount = MeshOptimizer.Simplify(
                        destination: pDstIndices,
                        indices: (uint*)pSrcIndices,
                        indexCount: (nuint)srcIndexCount,
                        vertexPositions: (float*)pVertices,
                        vertexCount: (nuint)srcVertexCount,
                        vertexPositionsStride: (nuint)sizeof(Vector3),
                        targetIndexCount: targetIndexCount,
                        targetError: mesh_optimize_target_error,
                        options: 0
                    );
                }
            }

            // 若未发生删面或简化失败，原样克隆返回
            if (simplifiedIndexCount == 0 || simplifiedIndexCount >= (nuint)srcIndexCount)
            {
                return CloneMeshData(input);
            }

            // 2. 紧凑化与顶点重映射（剔除删面后孤立的废弃顶点，重打包所有顶点数据流）
            int[] oldToNew = new int[srcVertexCount];
            Array.Fill(oldToNew, -1);
            int newVertexCount = 0;

            int finalIndexCount = (int)simplifiedIndexCount;
            int[] newIndices = new int[finalIndexCount];

            for (int i = 0; i < finalIndexCount; i++)
            {
                uint oldIdx = simplifiedIndices[i];
                if (oldToNew[oldIdx] == -1)
                {
                    oldToNew[oldIdx] = newVertexCount;
                    newVertexCount++;
                }
                newIndices[i] = oldToNew[oldIdx];
            }

            // 3. 构建新的 Header
            MeshDataHeader newHeader = new MeshDataHeader();
            newHeader.index_count = finalIndexCount;
            newHeader.vertex_count = newVertexCount;

            if (input.HasExData && srcExSpan.Length == srcVertexCount)
            {
                newHeader.uv_count = newVertexCount;
                newHeader.normal_count = newVertexCount;
                newHeader.color_count = newVertexCount;
                newHeader.tang_count = newVertexCount;
            }

            if (input.HasBone && srcBoneWeightsSpan.Length == srcVertexCount)
            {
                newHeader.skin_weight_count = newVertexCount;
            }

            newHeader.bone_count = srcBonesSpan.Length;

            // 4. 从 ArrayPool 租借并填充 MeshData2 实例
            var output = MeshData2.New(newHeader);

            // 写入压缩后的索引
            newIndices.AsSpan().CopyTo(output.index);

            // 写入重映射后的顶点位置与顶点流
            bool hasExData = input.HasExData && output.ex_data != null;
            bool hasBoneWeights = input.HasBone && output.ex_data2 != null;

            for (int oldIdx = 0; oldIdx < srcVertexCount; oldIdx++)
            {
                int newIdx = oldToNew[oldIdx];
                if (newIdx != -1)
                {
                    output.vertex[newIdx] = srcVerticesSpan[oldIdx];

                    if (hasExData)
                    {
                        output.ex_data[newIdx] = srcExSpan[oldIdx];
                    }

                    if (hasBoneWeights)
                    {
                        output.ex_data2[newIdx] = srcBoneWeightsSpan[oldIdx];
                    }
                }
            }

            // 写入骨骼结构及矩阵
            if (newHeader.bone_count > 0)
            {
                srcBonesSpan.CopyTo(output.bone);
                srcOffsetsSpan.CopyTo(output.bone_offset_matrices);
            }

            return output;
        }


        /// <summary>
        /// 辅助方法：深拷贝一份完整的 MeshData2
        /// </summary>
        static MeshData2 CloneMeshData(IMeshData src)
        {
            var idxSpan = src.GetIndexSpan();
            var vertSpan = src.GetVertexSpan();
            var exSpan = src.GetExDataSpan();
            var boneSpan = src.GetBones();
            var offsetsSpan = src.GetBoneOffsets();
            var weightsSpan = src.GetBoneWeights();

            MeshDataHeader header = new MeshDataHeader
            {
                index_count = idxSpan.Length,
                vertex_count = vertSpan.Length,
                uv_count = exSpan.Length > 0 ? vertSpan.Length : 0,
                normal_count = exSpan.Length > 0 ? vertSpan.Length : 0,
                color_count = exSpan.Length > 0 ? vertSpan.Length : 0,
                tang_count = exSpan.Length > 0 ? vertSpan.Length : 0,
                skin_weight_count = weightsSpan.Length,
                bone_count = boneSpan.Length
            };

            var copy = MeshData2.New(header);

            idxSpan.CopyTo(copy.index);
            vertSpan.CopyTo(copy.vertex);

            if (exSpan.Length > 0 && copy.ex_data != null)
            {
                exSpan.CopyTo(copy.ex_data);
            }

            if (weightsSpan.Length > 0 && copy.ex_data2 != null)
            {
                weightsSpan.CopyTo(copy.ex_data2);
            }

            if (boneSpan.Length > 0 && copy.bone != null)
            {
                boneSpan.CopyTo(copy.bone);
                offsetsSpan.CopyTo(copy.bone_offset_matrices);
            }

            return copy;
        }


        static unsafe Core.BoundingBox SaveMesh(SharpAssimp.Mesh mesh, ImportContext context, string save_path, float mesh_optimize_target_error = -1)
        {
            MeshDataHeader header = new MeshDataHeader();
            uint currentOffset = (uint)sizeof(MeshDataHeader);

            // 提取原始数据
            uint[] indices = mesh.GetUnsignedIndices().ToArray();
            Vector3[] vertices = mesh.Vertices.ToArray();
            Vector2[] uvs = mesh.HasTextureCoords(0) ? mesh.TextureCoordinateChannels[0].Select(ConvertV2).ToArray() : [];
            Vector3[] normals = mesh.HasNormals ? mesh.Normals.ToArray() : [];
            Vector4[] colors = mesh.HasVertexColors(0) ? mesh.VertexColorChannels[0].ToArray() : [];
            Vector3[] tangents = mesh.Tangents.Count > 0 ? mesh.Tangents.ToArray() : [];
            Vector2[] uvs2 = mesh.HasTextureCoords(1) ? mesh.TextureCoordinateChannels[1].Select(ConvertV2).ToArray() : [];

            BoneWeights[] bonesData = [];
            if (mesh.HasBones)
            {
                bonesData = new BoneWeights[vertices.Length];
                int[] boneCounters = new int[vertices.Length];

                for (int boneIdx = 0; boneIdx < mesh.BoneCount; boneIdx++)
                {
                    var bone = mesh.Bones[boneIdx];
                    for (int weightIdx = 0; weightIdx < bone.VertexWeightCount; weightIdx++)
                    {
                        var weightInfo = bone.VertexWeights[weightIdx];
                        int vertexId = weightInfo.VertexID;
                        if (vertexId < vertices.Length)
                        {
                            int slot = boneCounters[vertexId];
                            if (slot < 4)
                            {
                                SetBoneData(ref bonesData[vertexId], slot, boneIdx, weightInfo.Weight);
                                boneCounters[vertexId]++;
                            }
                        }
                    }
                }
                for (int i = 0; i < vertices.Length; i++) NormalizeWeights(ref bonesData[i]);
            }

            // ================== 【精简 + 纯 C# 剔除废弃顶点】 ==================
            if (mesh_optimize_target_error > 0 && indices.Length > 0)
            {
                // 设为 0：代表完全由 targetError 驱动自动减面，不强制限定目标索引数
                nuint targetIndexCount = 0;

                uint[] simplifiedIndices = new uint[indices.Length];

                fixed (uint* pDstIndices = simplifiedIndices)
                fixed (uint* pSrcIndices = indices)
                fixed (Vector3* pVertices = vertices)
                {
                    nuint simplifiedIndexCount = 0;

                    // 情况 A：有顶点颜色数据，综合“位置 + 颜色”误差进行自动塌陷
                    if (colors != null && colors.Length > 0)
                    {
                        // RGBA 4个通道的权重
                        // 如果希望颜色保真度更高，可以加大权重（如 2.0f）
                        float[] colorWeights = new float[] { 1.0f, 1.0f, 1.0f, 1.0f };

                        fixed (Vector4* pColors = colors)
                        fixed (float* pWeights = colorWeights)
                        {
                            simplifiedIndexCount = MeshOptimizer.SimplifyWithAttributes(
                                destination: pDstIndices,
                                indices: pSrcIndices,
                                indexCount: (nuint)indices.Length,
                                vertexPositions: (float*)pVertices,
                                vertexCount: (nuint)vertices.Length,
                                vertexPositionsStride: (nuint)sizeof(Vector3),
                                vertexAttributes: (float*)pColors,              // RGBA 颜色指针
                                vertexAttributesStride: (nuint)sizeof(Vector4), // 16 字节
                                attributeWeights: pWeights,                    // 通道权重
                                attributeCount: 4,                             // 4 通道
                                vertexLock: null,
                                targetIndexCount: targetIndexCount,             // 传入 0
                                targetError: mesh_optimize_target_error,                       // 允许的最大误差上限
                                options: 0                                  // 可选：MeshOptimizer.SimplifyErrorAbsolute
                            );
                        }
                    }
                    // 情况 B：无颜色数据，仅根据“位置/几何”误差进行自动塌陷
                    else
                    {
                        simplifiedIndexCount = MeshOptimizer.Simplify(
                            destination: pDstIndices,
                            indices: pSrcIndices,
                            indexCount: (nuint)indices.Length,
                            vertexPositions: (float*)pVertices,
                            vertexCount: (nuint)vertices.Length,
                            vertexPositionsStride: (nuint)sizeof(Vector3),
                            targetIndexCount: targetIndexCount,                 // 传入 0
                            targetError: mesh_optimize_target_error,                           // 允许的最大误差上限
                            options: 0
                        );
                    }

                    // 如果成功进行了自动优化删面
                    if (simplifiedIndexCount > 0 && simplifiedIndexCount < (nuint)indices.Length)
                    {
                        Array.Resize(ref simplifiedIndices, (int)simplifiedIndexCount);

                        CompactAndRemapInCSharp(
                            simplifiedIndices,
                            out indices,
                            ref vertices,
                            ref uvs,
                            ref normals,
                            ref colors,
                            ref tangents,
                            ref uvs2,
                            ref bonesData
                        );
                    }
                }
            }

            // =================================================================

            if (normals.Length == 0) normals = GenNormal(indices, vertices);

            // 计算 Header (此时 indices 与 vertices 已经被纯 C# 物理裁剪)
            header.index_beg = currentOffset;
            header.index_count = indices.Length;
            currentOffset += (uint)(indices.Length * sizeof(uint));

            header.vertex_beg = currentOffset;
            header.vertex_count = vertices.Length; // 此时已经降到了真正的有效顶点数
            currentOffset += (uint)(vertices.Length * sizeof(Vector3));

            header.uv_beg = uvs.Length > 0 ? currentOffset : 0;
            header.uv_count = uvs.Length;
            currentOffset += (uint)(uvs.Length * sizeof(Vector2));

            header.normal_beg = normals.Length > 0 ? currentOffset : 0;
            header.normal_count = normals.Length;
            currentOffset += (uint)(normals.Length * sizeof(Vector3));

            header.color_beg = colors.Length > 0 ? currentOffset : 0;
            header.color_count = colors.Length;
            currentOffset += (uint)(colors.Length * sizeof(Vector4));

            header.tang_beg = tangents.Length > 0 ? currentOffset : 0;
            header.tang_count = tangents.Length;
            currentOffset += (uint)(tangents.Length * sizeof(Vector3));

            header.uv2_beg = uvs2.Length > 0 ? currentOffset : 0;
            header.uv2_count = uvs2.Length;
            currentOffset += (uint)(uvs2.Length * sizeof(Vector2));

            string[] bone_rela_paths = [];
            BoneNameInfo[] bone_name_infos = [];
            byte[][] pathBytesArray = [];
            int totalPathBytes = 0;
            System.Numerics.Matrix4x4[] offsetMatrices = [];

            if (mesh.HasBones)
            {
                bone_rela_paths = new string[mesh.BoneCount];
                bone_name_infos = new BoneNameInfo[mesh.BoneCount];
                pathBytesArray = new byte[mesh.BoneCount][];
                offsetMatrices = new System.Numerics.Matrix4x4[mesh.BoneCount];

                for (int i = 0; i < mesh.BoneCount; i++)
                {
                    var bone = mesh.Bones[i];
                    var boneNode = FindNode(context.ascene.RootNode, bone.Name);

                    if (boneNode != null) context.bones.Add(boneNode);

                    string relPath = GetRelativePath(boneNode, context.ascene.RootNode);
                    bone_rela_paths[i] = relPath;

                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(relPath);
                    pathBytesArray[i] = bytes;
                    bone_name_infos[i] = new BoneNameInfo { len = bytes.Length };
                    totalPathBytes += bytes.Length;

                    offsetMatrices[i] = System.Numerics.Matrix4x4.Transpose(bone.OffsetMatrix);
                }

                header.skin_weight_beg = currentOffset;
                header.skin_weight_count = bonesData.Length;
                currentOffset += (uint)(bonesData.Length * sizeof(BoneWeights));

                header.bone_count = mesh.BoneCount;
                header.bone_name_beg = currentOffset;
                currentOffset += (uint)(mesh.BoneCount * sizeof(BoneNameInfo));
                currentOffset += (uint)totalPathBytes;

                header.offset_matrix_beg = currentOffset;
                currentOffset += (uint)(mesh.BoneCount * sizeof(System.Numerics.Matrix4x4));
            }
            else
            {
                header.skin_weight_beg = 0;
                header.skin_weight_count = 0;
                header.bone_count = 0;
                header.bone_name_beg = 0;
                header.offset_matrix_beg = 0;
            }

            // 物理写入文件
            using var fs = new FileStream(save_path, FileMode.Create);

            Write(fs, [header]);
            Write(fs, (ReadOnlySpan<uint>)indices);
            Write(fs, (ReadOnlySpan<Vector3>)vertices);
            Write(fs, (ReadOnlySpan<Vector2>)uvs);
            Write(fs, (ReadOnlySpan<Vector3>)normals);
            Write(fs, (ReadOnlySpan<Vector4>)colors);
            Write(fs, (ReadOnlySpan<Vector3>)tangents);
            Write(fs, (ReadOnlySpan<Vector2>)uvs2);




            if (bonesData.Length > 0) Write(fs, (ReadOnlySpan<BoneWeights>)bonesData);

            if (mesh.HasBones)
            {
                Write(fs, bone_name_infos);

                for (int i = 0; i < pathBytesArray.Length; i++)
                {
                    fs.Write(pathBytesArray[i]);
                }

                Write(fs, offsetMatrices);
            }

            fs.Flush();


            Core.BoundingBox bb = Mesh.RecalculateBounds(vertices);

            return bb;
        }

        public unsafe void Write(string save_path,IMeshData md)
        {
            if (md == null) return;

            // 确保保存目录存在
            string dir = Path.GetDirectoryName(save_path);

            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            // 1. 获取基础数据 Span
            var indices = md.GetIndexSpan();
            var vertices = md.GetVertexSpan();
            var exData = md.GetExDataSpan();
            var boneWeights = md.GetBoneWeights();
            var bones = md.GetBones();
            var boneOffsets = md.GetBoneOffsets();

            // 2. 从 ExData 顶点流中解构各属性（如果有）
            int vertexCount = vertices.Length;
            bool hasEx = md.HasExData && exData.Length >= vertexCount;

            Vector2[] uvs = [];
            Vector3[] normals = [];
            Vector4[] colors = [];
            Vector3[] tangents = [];
            Vector2[] uvs2 = [];

            if (hasEx)
            {
                // 如果是 MeshData2 且原 Header 中指定了属性，优先尊重 Header；否则全量解包
                MeshDataHeader? srcHeader = (md is MeshData2 md2) ? md2.header : null;

                bool needUv = srcHeader == null || srcHeader.Value.uv_count > 0;
                bool needNormal = srcHeader == null || srcHeader.Value.normal_count > 0;
                bool needColor = srcHeader == null || srcHeader.Value.color_count > 0;
                bool needTang = srcHeader == null || srcHeader.Value.tang_count > 0;
                bool needUv2 = srcHeader == null || srcHeader.Value.uv2_count > 0;

                if (needUv) uvs = new Vector2[vertexCount];
                if (needNormal) normals = new Vector3[vertexCount];
                if (needColor) colors = new Vector4[vertexCount];
                if (needTang) tangents = new Vector3[vertexCount];
                if (needUv2) uvs2 = new Vector2[vertexCount];

                for (int i = 0; i < vertexCount; i++)
                {
                    var block = exData[i];
                    if (needUv) uvs[i] = block.uv;
                    if (needNormal) normals[i] = block.normal;
                    if (needColor) colors[i] = block.color;
                    if (needTang) tangents[i] = block.tangent;
                    if (needUv2) uvs2[i] = block.uv2;
                }
            }

            // 3. 处理骨骼层级与名称/路径字符串
            int boneCount = bones.Length;
            BoneNameInfo[] boneNameInfos = [];
            byte[][] pathBytesArray = [];
            int totalPathBytes = 0;

            if (boneCount > 0)
            {
                boneNameInfos = new BoneNameInfo[boneCount];
                pathBytesArray = new byte[boneCount][];

                for (int i = 0; i < boneCount; i++)
                {
                    // 兼容 BoneDto 中的 path 或 name 属性
                    string bonePath = bones[i].path ?? string.Empty;
                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(bonePath);
                    pathBytesArray[i] = bytes;
                    boneNameInfos[i] = new BoneNameInfo { len = bytes.Length };
                    totalPathBytes += bytes.Length;
                }
            }

            // 4. 计算 Header 并在内存中排布数据段偏移（Offset）
            MeshDataHeader header = new MeshDataHeader();
            uint currentOffset = (uint)sizeof(MeshDataHeader);

            // 索引
            header.index_beg = currentOffset;
            header.index_count = indices.Length;
            currentOffset += (uint)(indices.Length * sizeof(int));

            // 顶点位置
            header.vertex_beg = currentOffset;
            header.vertex_count = vertices.Length;
            currentOffset += (uint)(vertices.Length * sizeof(Vector3));

            // UV 坐标
            header.uv_beg = uvs.Length > 0 ? currentOffset : 0;
            header.uv_count = uvs.Length;
            currentOffset += (uint)(uvs.Length * sizeof(Vector2));

            // 法线
            header.normal_beg = normals.Length > 0 ? currentOffset : 0;
            header.normal_count = normals.Length;
            currentOffset += (uint)(normals.Length * sizeof(Vector3));

            // 顶点颜色
            header.color_beg = colors.Length > 0 ? currentOffset : 0;
            header.color_count = colors.Length;
            currentOffset += (uint)(colors.Length * sizeof(Vector4));

            // 切线
            header.tang_beg = tangents.Length > 0 ? currentOffset : 0;
            header.tang_count = tangents.Length;
            currentOffset += (uint)(tangents.Length * sizeof(Vector3));

            // 第二套 UV
            header.uv2_beg = uvs2.Length > 0 ? currentOffset : 0;
            header.uv2_count = uvs2.Length;
            currentOffset += (uint)(uvs2.Length * sizeof(Vector2));

            // 骨骼与蒙皮权重
            if (boneCount > 0 || boneWeights.Length > 0)
            {
                header.skin_weight_beg = boneWeights.Length > 0 ? currentOffset : 0;
                header.skin_weight_count = boneWeights.Length;
                currentOffset += (uint)(boneWeights.Length * sizeof(BoneWeights));

                header.bone_count = boneCount;
                header.bone_name_beg = currentOffset;
                currentOffset += (uint)(boneCount * sizeof(BoneNameInfo));
                currentOffset += (uint)totalPathBytes;

                header.offset_matrix_beg = currentOffset;
                currentOffset += (uint)(boneCount * sizeof(Matrix4x4));
            }
            else
            {
                header.skin_weight_beg = 0;
                header.skin_weight_count = 0;
                header.bone_count = 0;
                header.bone_name_beg = 0;
                header.offset_matrix_beg = 0;
            }

            // 5. 顺序物理写入文件
            using var fs = new FileStream(save_path, FileMode.Create, FileAccess.Write, FileShare.None);

            Write(fs, [header]);
            Write(fs, indices);
            Write(fs, vertices);

            if (uvs.Length > 0) Write(fs, (ReadOnlySpan<Vector2>)uvs);
            if (normals.Length > 0) Write(fs, (ReadOnlySpan<Vector3>)normals);
            if (colors.Length > 0) Write(fs, (ReadOnlySpan<Vector4>)colors);
            if (tangents.Length > 0) Write(fs, (ReadOnlySpan<Vector3>)tangents);
            if (uvs2.Length > 0) Write(fs, (ReadOnlySpan<Vector2>)uvs2);

            if (boneWeights.Length > 0)
            {
                Write(fs, boneWeights);
            }

            if (boneCount > 0)
            {
                Write(fs, (ReadOnlySpan<BoneNameInfo>)boneNameInfos);

                for (int i = 0; i < pathBytesArray.Length; i++)
                {
                    fs.Write(pathBytesArray[i]);
                }

                Write(fs, boneOffsets);
            }

            fs.Flush();
        }

        private static SharpAssimp.Node FindNode(SharpAssimp.Node root, string name)
        {
            if (root.Name == name) return root;
            for (int i = 0; i < root.ChildCount; i++)
            {
                var found = FindNode(root.Children[i], name);
                if (found != null) return found;
            }
            return null;
        }

        // 递归辅助：生成自下而上的相对路径
        private static string GetRelativePath(SharpAssimp.Node node, SharpAssimp.Node root)
        {
            if (node == null) return string.Empty;

            List<string> parts = new List<string>();
            SharpAssimp.Node current = node;
            while (current != null)
            {
                parts.Add(current.Name);
                if (current == root) break;
                current = current.Parent;
            }
            parts.Reverse();
            return string.Join(PropertyPathHandler.NODE_SEP, parts);
        }


        // 辅助方法：向自定义 Struct 中安全填充骨骼索引和权重
        private static void SetBoneData(ref BoneWeights block, int slot, int boneIndex, float weight)
        {
            // 注：此处假设您的 Int4 和 Vector4 具有可写的 X, Y, Z, W 字段/属性。
            // 如果为只读或数组形式，请根据实际定义进行适配。
            if (slot == 0)
            {
                block.bone_index.x = boneIndex;
                block.bone_weight.x = weight;
            }
            else if (slot == 1)
            {
                block.bone_index.y = boneIndex;
                block.bone_weight.y = weight;
            }
            else if (slot == 2)
            {
                block.bone_index.z = boneIndex;
                block.bone_weight.z = weight;
            }
            else if (slot == 3)
            {
                block.bone_index.w = boneIndex;
                block.bone_weight.w = weight;
            }
        }

        // 辅助方法：确保单个顶点的 4 个骨骼权重之和精确等于 1.0
        private static void NormalizeWeights(ref BoneWeights block)
        {
            float sum = block.bone_weight.x + block.bone_weight.y + block.bone_weight.z + block.bone_weight.w;
            if (sum > 0.0f)
            {
                block.bone_weight.x /= sum;
                block.bone_weight.y /= sum;
                block.bone_weight.z /= sum;
                block.bone_weight.w /= sum;
            }
        }



        /// <summary>
        /// 读取外部文件,转存为内部自定义格式
        /// </summary>
        /// <param name="source_path"></param>
        /// <param name="save_path"></param>
        unsafe public void Import(string source_path, string save_path)
        {
            using var importer = new AssimpContext();

            var scene = importer.ImportFile(source_path,
                PostProcessSteps.Triangulate);

            if (!scene.HasMeshes) return;

            // 为了演示，我们将场景中的所有 Mesh 合并为一个处理
            // 实际开发中你可以根据需要分开存储
            var mesh = scene.Meshes[0];

            var context = new ImportContext
            {
                ascene = scene
            };

            SaveMesh(mesh, context, save_path);
        }

        static Vector2 ConvertV2(Vector3 v) => new(v.X, v.Y);

        static void Write<T>(FileStream fs, ReadOnlySpan<T> data) where T : unmanaged
        {
            if (data.Length == 0) return;
            fs.Write(MemoryMarshal.AsBytes(data));
        }


       

    }
}
