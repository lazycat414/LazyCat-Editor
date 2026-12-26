using LazyCat.Core;
using LazyCat.Core.GlobalSystem;

namespace LazyCat.Services
{
    internal static class REM
    {

        public static string SceneNotExist(this LCID id)
        {
            return $"scene {id} not exist";
        }

        public static string NodeNotExist(this LCID id)
        {
            return $"node {id} not exist";
        }

        public static string ComponentNotExist(this LCID id)
        {
            return $"component {id} not exist";
        }

        public static string ResoucreNotExist(this LCID id)
        {
            return $"resource {id} not exist";
        }

        public static string TypeNotExist(this string type)
        {
            return $"type {type} not exist";
        }

        public static string UnsupportedMode(object mode)
        {
            return $"Unsupported mode: {mode}";
        }


        /// <summary>
        /// 展平提取资源的属性结构（展开 DictEPData 与 GroupEPData）
        /// </summary>
        /// <param name="r"></param>
        /// <param name="mode">0 all ,1 no fun ,2 fun only</param>
        /// <returns></returns>
        public static ProData[] ExtractFlattenedProps(object r,byte mode=0)
        {
            if (r == null) return Array.Empty<ProData>();

            using var eps = CEM.GetEPS(r);
            if (eps == null || eps.Count == 0) return Array.Empty<ProData>();

            var ps = new List<ProData>();

            foreach (var ep in eps)
            {
                if (mode == 1)
                {
                    if (ep is FunCellEPData) continue;
                }
                else if (mode == 2)
                {
                    if (ep is not FunCellEPData) continue;
                }

                if (ep is DictEPData d)
                {
                    foreach (var kv in d.kvs)
                    {
                        ps.Add(new ProData
                        {
                            path = $"{d.name}[{kv.name}]",
                            type = kv.to.Type,
                            value = kv.GetValue()
                        });
                    }
                }
                else if (ep is GroupEPData g)
                {
                    foreach (var kv in g.kvs)
                    {
                        ps.Add(new ProData
                        {
                            path = kv.name,
                            type = kv.to.Type,
                            value = kv.GetValue()
                        });
                    }
                }
                else
                {
                    ps.Add(new ProData
                    {
                        path = ep.name,
                        type = ep.to.Type,
                        value = ep.GetValue()
                    });
                }
            }

            return ps.ToArray();
        }


        public static bool TryGetUserResPath(string input, string resRootFp, out ResPath rp, out string error)
        {
            rp = ResPath.Null;

            if (string.IsNullOrWhiteSpace(input))
            {
                error = "path cannot be empty";
                return false;
            }

            // 防止 "res:///..." 导致 Path.Combine 丢掉 work_dir
            if (input.StartsWith("res://", StringComparison.Ordinal))
            {
                if (input.Length <= 6 || input[6] == '/' || input[6] == '\\')
                {
                    error = $"Invalid res path: {input}";
                    return false;
                }
            }
            else if (!Path.IsPathFullyQualified(input))
            {
                error = $"Path must start with '{CONS.ResDir}/': {input}";
                return false;
            }

            rp = new ResPath(input);
            if (string.IsNullOrWhiteSpace(rp.fp) || !IsStrictSubPathOf(rp.fp, resRootFp))
            {
                error = $"Forbidden path (must be a subfolder inside {CONS.ResDir}): {input}";
                return false;
            }

            error = null;
            return true;
        }

        public static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;


        public static bool IsStrictSubPathOf(string targetFullPath, string rootFullPath)
        {
            string target = NormalizePath(targetFullPath);
            string root = NormalizePath(rootFullPath);
            return target.StartsWith(root + Path.DirectorySeparatorChar, PathComparison);
        }

        public static string NormalizePath(string path)
        {
            return Path.GetFullPath(path)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        public static T Clone<T>(this T req) where T : BaseReq
        {
            return CEM.DeSerialize<T>(CEM.Serialize(req));
        }

        /// <summary>
        /// 根据节点实例初始化层级 DTO
        /// </summary>
        /// <param name="node">源节点对象</param>
        public static HierarchyNodeDto GetHierarchyNodeDto(this Node node)
        {
            var dto = new HierarchyNodeDto
            {
                node_id = node.ObjectID,
                name = node.Name,
                is_ui_node = node.IsUINode? true:null,
                prefab_rid = node.prefab_info.root_id == node.ObjectID ? node.prefab_info.prefab_res_id : null
            };

            return dto;
        }

        public static void SetPrefabData(Node node, IComponent com, string container_name, EPData data)
        {
            if (node.prefab_info.type != 1) return;

            Node root = node.Scene.GetNode(node.prefab_info.root_id);
            if (root == null) return;

            var path = CEM.GetPath(root, node, com, container_name, data, false);
            if (path == null) return;

            root.prefab_instance_datas ??= new();

            string rootName = CONS.PREFAB_ROOTNODE_NAME;

            if (path.StartsWith(rootName, StringComparison.Ordinal))
            {
                // 提取根节点名之后的相对路径，例如 "<Node>Name"、".Name"、"/Image<UIImage>Image"
                string relativePath = path.Substring(rootName.Length);

                if (relativePath.Length > 0 && (relativePath[0] == '.' || relativePath[0] == '/' || relativePath[0] == '<'))
                {
                    // 兼容新旧 Node 路径格式：<Node>Prop <-> .Prop
                    string altRelativePath = GetLegacyOrNewNodePath(relativePath);

                    using var need_remove = CEM.TempList<string>();

                    foreach (var i in root.prefab_instance_datas)
                    {
                        var key = i.Key;
                        if (key == path) continue;

                        if (IsSameRelativePath(key, relativePath) || IsSameRelativePath(key, altRelativePath))
                        {
                            need_remove.Add(key);
                        }
                    }

                    foreach (var key in need_remove)
                    {
                        root.prefab_instance_datas.Remove(key);
                    }
                }
            }

            root.prefab_instance_datas[path] = data.to.Clone();
        }

        private static string GetLegacyOrNewNodePath(string relativePath)
        {
            // 新格式 "...<Node>Prop" -> 兼容老格式 "....Prop"
            int nodeTagIdx = relativePath.LastIndexOf("<Node>", StringComparison.Ordinal);
            if (nodeTagIdx >= 0)
            {
                return relativePath.Substring(0, nodeTagIdx) + "." + relativePath.Substring(nodeTagIdx + "<Node>".Length);
            }

            // 如果还有地方会生成老格式 ".Prop" 或 "/Child.Prop" -> 兼容新格式 "<Node>Prop"
            if (relativePath.IndexOf('<') < 0)
            {
                int lastDot = relativePath.LastIndexOf('.');
                int lastSlash = relativePath.LastIndexOf('/');
                if (lastDot > lastSlash)
                {
                    return relativePath.Substring(0, lastDot) + "<Node>" + relativePath.Substring(lastDot + 1);
                }
            }

            return null;
        }

        private static bool IsSameRelativePath(string existingKey, string relativePath)
        {
            if (relativePath == null || !existingKey.EndsWith(relativePath, StringComparison.Ordinal))
                return false;

            // 前缀是旧根节点名，不能包含 '/'、'<'、'>'，防止误删子节点或更深层节点的同名属性
            int prefixLen = existingKey.Length - relativePath.Length;
            for (int i = 0; i < prefixLen; i++)
            {
                char c = existingKey[i];
                if (c == '/' || c == '<' || c == '>') return false;
            }
            return true;
        }


        static bool IsChildOf(Node c, LCID p)
        {
            Node curr = c.Parent;

            while (curr != null)
            {
                if (curr.ObjectID == p) return true;
                curr = curr.Parent;
            }

            return false;
        }

        public static void Reocrd(Node node, IComponent com, string con_name, EPData data, object old_value)
        {
            if (!AnimationRecordSystem.Instance.RD.recording) return;

            if (!(node.ObjectID == AnimationRecordSystem.Instance.RD.node_id || IsChildOf(node, AnimationRecordSystem.Instance.RD.node_id))) return;

            var anima_root = REM.GetNode(node.SceneID, AnimationRecordSystem.Instance.RD.node_id);

            if (anima_root == null) return;

            var path = CEM.GetPath(anima_root, node, com, con_name, data);

            AnimationRecordSystem.Instance.Record(path, data.GetValue(), old_value);
        }

        public static SceneBase GetScene(LCID scene_id)
        {
            var scene = SceneManager.Instance.Opened.FirstOrDefault(t => t.SceneID == scene_id);

            if (scene == null) return null;

            return scene;
        }

        public static IEnumerable<Node> GetNodes(LCID scene_id, IEnumerable<LCID> node_ids)
        {
            var scene = SceneManager.Instance.Opened.FirstOrDefault(t => t.SceneID == scene_id);

            if (scene == null) yield break;

            foreach (var node_id in node_ids)
            {
                var node = scene.GetNode(node_id);

                if (node != null) yield return node;
            }
        }

        public static Node GetNode(LCID scene_id, LCID node_id)
        {
            var scene = SceneManager.Instance.Opened.FirstOrDefault(t => t.SceneID == scene_id);

            if (scene == null) return null;

            var node = scene.GetNode(node_id);

            if (node == null) return null;

            return node;
        }

        public static Component GetComponent(LCID scene_id, LCID node_id, LCID component_id)
        {
            var scene = SceneManager.Instance.Opened.FirstOrDefault(t => t.SceneID == scene_id);

            if (scene == null) return null;

            var node = scene.GetNode(node_id);

            if (node == null) return null;

            var compent = node.GetComponents().FirstOrDefault(t => t.ObjectID == component_id);

            return compent;
        }
    }
}
