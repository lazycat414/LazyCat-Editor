using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Dto;
using LazyCat.Core.EPDS;
using LazyCat.Graphic;
using LazyCat.Reqs;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace LazyCat.Services
{
    internal static class GlobalShaderParameterService
    {
        #region 1. 查询参数

        /// <summary>
        /// 获取所有可见的全局 Shader 参数列表（包含大对象尺寸防御截断与 TypelessObject 克隆保护）
        /// </summary>
        public static EPData[] GetAllVisibleParameters()
        {
            var list = new List<EPData>();

            foreach (var kv in GlobalParaManager.Intance.paras)
            {
                if (kv.Value.hide) continue;

                var name = kv.Key;
                var para = kv.Value;

                bool tooBig = para.to.IsTooBig();
                WeaktypeObject to = tooBig ? para.to.Clone().Clear() : para.to.Clone();

                EPData ep;

                if (CEM.IsSampler(para.spi.type))
                {
                    var repd = new ResEPData(EPDS_MaterialParas.GetRT(para.spi.type))
                    {
                        name = name,
                        type = para.spi.type,
                        too_big = tooBig,
                        to = to,
                        decimal_places = (short)(ushort)para.spi.buffer_type,
                    };

                    var value = para.GetValue();

                    if (value is LCID rid)
                    {
                        if (MDB.Instance.Resource.Query(rid, out var r))
                        {
                            repd.thum = CEM.ToFilePath(r.thum);
                            repd.res_name = r.name;
                        }
                    }

                    ep = repd;
                }
                else
                {
                    ep = new EPData
                    {
                        name = name,
                        type = para.spi.type,
                        too_big = tooBig,
                        to = to,
                        decimal_places = (short)(ushort)para.spi.buffer_type
                    };
                }

                list.Add(ep);
            }

            return list.ToArray();
        }

        public static GlobalShaderParaDto[] GetAllVisibleParameters2()
        {
            var list = new List<GlobalShaderParaDto>();

            foreach (var kv in GlobalParaManager.Intance.paras)
            {
                if (kv.Value.hide) continue;

                list.Add(new GlobalShaderParaDto
                {
                    name = kv.Key,
                    buffer_type = (ushort)kv.Value.spi.buffer_type,
                    glsl_type = kv.Value.spi.type,
                    value = kv.Value.GetValue(),
                    value_type = kv.Value.to.Type
                });
            }

            return list.ToArray();
        }

        #endregion

        #region 2. 参数增删改 (CURD)

        /// <summary>
        /// 更新已存在的全局参数（同步 MDB 数据库记录与运行时显存）
        /// </summary>
        public static void UpdateParameter(EPData para)
        {
            if (para == null || string.IsNullOrEmpty(para.name))
            {
                throw new ArgumentException("Parameter data or name cannot be empty.");
            }

            var paraType = TypeMapper.Map(para.type);
            if (paraType == null)
            {
                throw new InvalidOperationException($"Type '{para.type}' not found in TypeMaper.");
            }

            // 1. 查询数据库记录
            if (!MDB.Instance.GlobalShaderPara.Query(t => t.name == para.name, out var record))
            {
                throw new InvalidOperationException($"Global shader parameter '{para.name}' does not exist.");
            }

            // 2. 解析值并兜底默认值
            object value = ResolveValueOrDefault(para, paraType);

            // 3. 更新数据库记录
            record.value_json = CEM.Serialize(value);
            MDB.Instance.GlobalShaderPara.Update(record);


            if (CEM.IsSampler(paraType))
            {
                var tex = ResolveTexture(value);
                GlobalParaManager.Intance.SetPara(para.name, tex);
            }
            else
            {
                GlobalParaManager.Intance._SetPara(para.name, value, true);
            }
        }

        /// <summary>
        /// 新建全局参数（持久化至 MDB 并注册到运行时管理器）
        /// </summary>
        public static void CreateParameter(EPData para, BufferType bufferType)
        {
            if (EngineShared.RunningMode != RunningMode.Editor) return;

            if (para == null || string.IsNullOrEmpty(para.name))
            {
                throw new ArgumentException("Parameter data or name cannot be empty.");
            }

            var paraType = TypeMapper.Map(para.type);
            if (paraType == null)
            {
                throw new InvalidOperationException($"Type '{para.type}' not found in TypeMaper.");
            }

            // 1. 查重拦截
            if (MDB.Instance.GlobalShaderPara.Exist(t => t.name == para.name))
            {
                throw new InvalidOperationException($"Global shader parameter '{para.name}' already exists.");
            }

            // 2. 解析值并兜底默认值
            object value = ResolveValueOrDefault(para, paraType);

            // 3. 写入数据库
            var newRecord = new GlobalShaderPara
            {
                name = para.name,
                buffer_type = bufferType,
                para_type_name = para.type,
                value_json = CEM.Serialize(value)
            };
            MDB.Instance.GlobalShaderPara.Insert(newRecord);

            // 4. 注册并同步运行时显存
            if (CEM.IsSampler(paraType))
            {
                var tex = ResolveTexture(value);
                GlobalParaManager.Intance.NewPara(para.name, bufferType, tex, false);
            }
            else
            {
                GlobalParaManager.Intance.NewPara(para.name, bufferType, value, false);
            }
        }

        /// <summary>
        /// 删除指定的全局参数（同步移除数据库记录与运行时参数池）
        /// </summary>
        public static void RemoveParameter(string name)
        {
            if (EngineShared.RunningMode != RunningMode.Editor) return;

            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("Parameter name cannot be empty.");
            }

            if (!MDB.Instance.GlobalShaderPara.Query(t => t.name == name, out var record))
            {
                throw new InvalidOperationException($"Global shader parameter '{name}' not found to remove.");
            }

            // 原 MDB 提供的删除接口为 Delect
            MDB.Instance.GlobalShaderPara.Delete(record);
            GlobalParaManager.Intance.RemovePara(name);
        }

        /// <summary>
        /// 更新已存在的全局参数（开放接口入参版本）
        /// </summary>
        public static void UpdateParameter2(UpdateGlobalShaderParaReq req)
        {
            if (req == null || string.IsNullOrEmpty(req.name))
            {
                throw new ArgumentException("Parameter data or name cannot be empty.");
            }

            // 1. 查询数据库记录（参数类型严格以现存记录为准）
            if (!MDB.Instance.GlobalShaderPara.Query(t => t.name == req.name, out var record))
            {
                throw new InvalidOperationException($"Global shader parameter '{req.name}' does not exist.");
            }

            if (!string.IsNullOrEmpty(req.glsl_type) && req.glsl_type != record.para_type_name)
            {
                throw new InvalidOperationException($"Cannot change parameter '{req.name}' type from '{record.para_type_name}' to '{req.glsl_type}'.");
            }

            var paraType = TypeMapper.Map(record.para_type_name);
            if (paraType == null)
            {
                throw new InvalidOperationException($"Type '{record.para_type_name}' not found in TypeMaper.");
            }

            // 2. 按现存类型解析值并兜底默认值
            object value = ResolveValueOrDefault(req.value, paraType);

            // 3. 更新数据库记录
            record.value_json = CEM.Serialize(value);
            MDB.Instance.GlobalShaderPara.Update(record);

            // 4. 同步运行时显存
            if (CEM.IsSampler(paraType))
            {
                var tex = ResolveTexture(value);
                GlobalParaManager.Intance.SetPara(req.name, tex);
            }
            else
            {
                GlobalParaManager.Intance._SetPara(req.name, value, true);
            }
        }

        /// <summary>
        /// 新建全局参数（开放接口入参版本）
        /// </summary>
        public static void CreateParameter2(UpdateGlobalShaderParaReq req)
        {
            if (EngineShared.RunningMode != RunningMode.Editor) return;

            if (req == null || string.IsNullOrEmpty(req.name))
            {
                throw new ArgumentException("Parameter data or name cannot be empty.");
            }

            var paraType = TypeMapper.Map(req.glsl_type);
            if (paraType == null)
            {
                throw new InvalidOperationException($"Type '{req.glsl_type}' not found in TypeMaper.");
            }

            // 1. 查重拦截
            if (MDB.Instance.GlobalShaderPara.Exist(t => t.name == req.name))
            {
                throw new InvalidOperationException($"Global shader parameter '{req.name}' already exists.");
            }

            // 2. 解析值并兜底默认值
            var bufferType = (BufferType)req.buffer_type;
            object value = ResolveValueOrDefault(req.value, paraType);

            // 3. 写入数据库
            var newRecord = new GlobalShaderPara
            {
                name = req.name,
                buffer_type = bufferType,
                para_type_name = req.glsl_type,
                value_json = CEM.Serialize(value)
            };
            MDB.Instance.GlobalShaderPara.Insert(newRecord);

            // 4. 注册并同步运行时显存
            if (CEM.IsSampler(paraType))
            {
                var tex = ResolveTexture(value);
                GlobalParaManager.Intance.NewPara(req.name, bufferType, tex, false);
            }
            else
            {
                GlobalParaManager.Intance.NewPara(req.name, bufferType, value, false);
            }
        }
        #endregion

        #region 3. 内部辅助解析

        private static object ResolveValueOrDefault(string valueJson, Type targetType)
        {
            if (string.IsNullOrWhiteSpace(valueJson))
            {
                return CEM.CreateShaderParaDefaultValue(targetType);
            }

            if (CEM.IsSampler(targetType))
            {
                var trimmed = valueJson.Trim().Trim('"');
                if (ulong.TryParse(trimmed, out ulong rid))
                {
                    return new LCID(rid);
                }
                return JsonSerializer.Deserialize<LCID>(valueJson);
            }

            return CEM.DeSerialize(valueJson, targetType) ?? CEM.CreateShaderParaDefaultValue(targetType);
        }

        private static object ResolveValueOrDefault(EPData para, Type targetType)
        {
            var value = para.GetValue();
            if (value == null)
            {
                value = CEM.CreateShaderParaDefaultValue(targetType);
            }
            return value;
        }

        private static Texture ResolveTexture(object value)
        {
            Texture tex = null;

            if (value is LCID rid && rid.IsValid)
            {
                tex = ResourceManager.Instance.Load(rid) as Texture;
            }
            else if (value is ulong ul && ul != 0)
            {
                tex = ResourceManager.Instance.Load(new LCID(ul)) as Texture;
            }

            if (tex == null)
            {
                throw new InvalidOperationException($"Failed to load texture sampler resource with RID: '{value}'.");
            }

            return tex;
        }

        #endregion
    }
}
