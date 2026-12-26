using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using LazyCat.Graphic;
using LazyCat.Net;

namespace LazyCat.Services
{

  

    public class TagUpdatedNote : Note, IEvent
    {
        public LCID rid;

        public RResource record;

    }

    /// <summary>
    /// 资源核心业务服务层
    /// 统一管理资源查询与列表过滤、属性提取与预览注入、属性修改与持久化、标签与分组维护
    /// </summary>
    internal static class ResourceService
    {
        #region 1. 资源加载与列表检索 (Query & List)

        /// <summary>
        /// 加载指定 RID 的资源实例
        /// </summary>
        public static Resource LoadResource(LCID resId, bool required = false)
        {
            var res = ResourceManager.Instance.Load(resId);
            if (res == null && required)
            {
                throw new InvalidOperationException($"Resource not found by res_id: {resId}");
            }
            return res;
        }

        /// <summary>
        /// 综合检索资源库（支持资源类型、关键词搜索、目录层级过滤）
        /// 修复了原 GetResourceListCMD 中定义了参数但未实际过滤的遗留缺陷
        /// </summary>
        public static IEnumerable<ResourceItemDto> QueryResources(
            string resType = null,
            string search = null)
        {
            var all = MDB.Instance.Resource.GetAll();

            IEnumerable<RResource> query = all;

            // 1. 资源类型筛选
            if (!string.IsNullOrEmpty(resType))
            {
                query = query.Where(t => string.Equals(t.type.ToString(), resType, StringComparison.OrdinalIgnoreCase));
            }

            // 2. 关键词检索（匹配名字或路径）
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(t =>
                    (t.name != null && t.name.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                    (t.rdata != null && t.rdata.Contains(search, StringComparison.OrdinalIgnoreCase)));
            }

            return query.Select(t => new ResourceItemDto
            {
                res_id = t.rid,
                name = t.name,
                path = t.rdata,
                res_type = t.type.ToString()
            });
        }

        #endregion

        #region 2. 资源详情展开与预览注入 (Inspect & Details)

        /// <summary>
        /// 获取资源全量展平属性详情（供控制台 / AI / 属性检查器读取）
        /// </summary>
        public static ResourceDetailDto GetResourceDetail(LCID resId)
        {
            var r = LoadResource(resId, required: true);

            return new ResourceDetailDto
            {
                res_id = r.ResID,
                name = r.Name,
                res_type = r.ResourceType.ToString(),
                pros = REM.ExtractFlattenedProps(r)
            };
        }

     
        /// <summary>
        /// 获取资源 Inspector 属性列表，并自动注入对应材质、网格、贴图、音频或场景的预览卡片信息
        /// </summary>
        public static EPData[] GetInspectorPropertiesWithPreview(Resource r)
        {
            if (r == null) return Array.Empty<EPData>();

            using var eps = CEM.GetEPS(r);

            // 注入各类专属预览元数据
            if (r is Material mat)
            {
                if (mat.IsShaderKind(ShaderScriptKind.RenderShader))
                {
                    eps.Insert(0, new MatEPData { name = "Mat" }.SetValue(new PreviewDto
                    {
                        mode = 3,
                        mat = mat.ResID
                    }));
                }
            }
            else if (r is Mesh mesh)
            {
                eps.Insert(0, new MeshEPData { name = "Mesh" }.SetValue(new PreviewDto
                {
                    mode = 4,
                    mesh = mesh.ResID
                }));
            }
            else if (r is Texture2D t2d)
            {
                eps.Insert(0, new MatEPData { name = "Texture" }.SetValue(new PreviewDto { mode = 0, tex = t2d.ResID }));
            }
            else if (r is RenderTexture rt)
            {
                eps.Insert(0, new MatEPData { name = "Texture" }.SetValue(new PreviewDto { mode = 0, tex = rt.ResID }));
            }
            else if (r is Image2D i2d)
            {
                eps.Insert(0, new MatEPData { name = "Texture" }.SetValue(new PreviewDto { mode = 0, tex = i2d.ResID }));
            }
            else if (r is Texture2DArray t2da)
            {
                eps.Insert(0, new MatEPData { name = "Texture" }.SetValue(new PreviewDto { mode = 1, tex = t2da.ResID }));
            }
            else if (r is TextureCubeMap tcm)
            {
                eps.Insert(0, new MatEPData { name = "Texture" }.SetValue(new PreviewDto { mode = 2, tex = tcm.ResID }));
            }
            else if (r is AudioData)
            {
                if (MDB.Instance.Resource.Query(r.ResID, out var record) && !string.IsNullOrEmpty(record.src_path))
                {
                    var fi = new FileInfo(CEM.ToFilePath(record.src_path));
                    if (fi.Exists)
                    {
                        eps.Add(new AudioEPData { name = "Audio" }.SetValue(fi.FullName,TypeMapper.@string));
                    }
                }
            }
            else if (r is SceneBase scene)
            {
                eps.Insert(0, new ImageEPData { name = "Preview" }.SetValue(scene.ResID));
            }

            return eps.ToArray();
        }

        #endregion

        #region 3. 属性读写与持久化 (Read & Update)

        /// <summary>
        /// 读取资源单个属性
        /// </summary>
        public static object ReadPropertyValue(Resource r, string containerName, string propName)
        {
            if (r == null || string.IsNullOrEmpty(propName)) return null;

            if (!string.IsNullOrEmpty(containerName))
            {
                return CEM.GetValue(r, containerName, propName);
            }

            return CEM.GetValue(r, propName);
        }

        /// <summary>
        /// 更新资源属性并可选择异步刷盘
        /// </summary>
        public static bool UpdatePropertyValue(LCID resId, string containerName, EPData para, bool save = true)
        {
            var r = LoadResource(resId);
            if (r == null) return false;

            if (!string.IsNullOrEmpty(containerName))
            {
                CEM.SetValue(r, containerName, para);
            }
            else
            {
                CEM.SetValue(r, para);
            }

            if (save && EngineShared.RunningMode == RunningMode.Editor)
            {
                IAssetManager.Instance.UpdateResAsync(r);
            }

            return true;
        }

        #endregion

        #region 4. 标签与分组维护 (Tag & Group)

        /// <summary>
        /// 维护资源 Tag 与分组（0 添加，1 删除标签，2 删除分组）
        /// </summary>
        public static void UpdateResourceTag(LCID resId, byte mode, string tag, string group)
        {
            var res = LoadResource(resId, required: true);

            if (mode == 0)
            {
                res.SetTag(tag, group);
            }
            else if (mode == 1)
            {
                res.RemoveTag(tag, group);
            }
            else if (mode == 2)
            {
                res.RemoveGroup(group);
            }
            else
            {
                throw new ArgumentException($"Invalid tag operation mode: {mode}");
            }

            IAssetManager.Instance.UpdateResAsync(res);

            if (MDB.Instance.Resource.Query(res.ResID, out var r))
            {
                CmdCenter.Instance.Add(new TagUpdatedNote { rid = res.ResID, record = r });
            }
        }

        #endregion
    }
}
