using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;

namespace LazyCat.Services
{

 
    internal class NodePropertyService
    {

        #region 1. 寻址与目标定位

        /// <summary>
        /// 获取节点上的设值/读值目标（支持 Node、UIElement、普通 Component）
        /// </summary>
        public static object ResolveTarget(Node node, LCID componentId)
        {
            if (node == null) return null;

            // 0 表示 Node 本身
            if (componentId.IsZero)
            {
                return node;
            }

            // 如果是 UI 节点，且匹配内部 UIElement
            if (node.IsUINode && node.uie != null && componentId == node.uie.ObjectID)
            {
                return node.uie;
            }

            // 普通组件
            return node.GetComponent(componentId);
        }


        public static object ResolveTarget(Node node, string component_type)
        {
            if (node == null) return null;

            // 0 表示 Node 本身
            if (string.IsNullOrEmpty(component_type))
            {
                return null;
            }

            if (component_type == TypeMapper.Node)
            {
                return node;
            }
            else if (component_type == TypeMapper.UIElement)
            {
                return node.uie;
            }

            var t = TypeMapper.Map(component_type);

            if (t == null) return null;

            return node.GetComponent(t);
        }


        #endregion

        #region 2. 属性值读取 (Read)

        /// <summary>
        /// 读取单个属性值（支持容器内部属性或普通属性）
        /// </summary>
        public static object ReadPropertyValue(object target, string containerName, string propName)
        {
            if (target == null || string.IsNullOrEmpty(propName)) return null;

            if (!string.IsNullOrEmpty(containerName))
            {
                return CEM.GetValue(target, containerName, propName);
            }

            return CEM.GetValue(target, propName);
        }

        /// <summary>
        /// 提取节点完整详情（包含 Node、UIElement 及全部组件的展平属性）
        /// 供 GetNodeDetailCMD 及前端属性面板共用
        /// </summary>
        public static NodeDetailDto GetNodeDetail(LCID sceneId, string nodePath = null, LCID? nodeId = null)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: false);

            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found: {sceneId}");
            }

            var node = NodeService.FindNode(scene, nodeId, nodePath, required: true);
            string actualPath = string.IsNullOrEmpty(nodePath) ? CEM.GetPath(node) : nodePath;

            var dto = new NodeDetailDto(node, actualPath);

            // 收集当前节点上的所有承载对象（Node + UIElement + Components）
            var targets = new List<IComponent> { node };
            if (node.IsUINode && node.uie != null)
            {
                targets.Add(node.uie);
            }
            targets.AddRange(node.GetComponents());

            var comDataList = new List<ComData>(targets.Count);

            foreach (var target in targets)
            {
                comDataList.Add(new ComData
                {
                    com_name = TypeMapper.Map(target.GetType()),
                    com_id = target.ObjectID,
                    pros = ExtractFlattenedProperties(node, target)
                });
            }

            dto.components = comDataList.ToArray();
            return dto;
        }

        public static object GetNodeProperty(
         LCID sceneId,
         LCID node_id,
         string propPath)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: false);

            if (scene == null && !sceneId.IsZero)
            {
                scene = SceneService.LoadAndOpenScene(sceneId);
            }

            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found. scene_id: {sceneId}");
            }

            Node targetNode = null;

            PropertyPathHandler.ParsePath(propPath, out var nodePath, out var typeName, out var containerName, out var propName);

            if (node_id.IsValid)
            {
                targetNode = scene.GetNode(node_id);

                if (targetNode == null)
                {
                    throw new InvalidOperationException($"Node not found by LCID:{node_id}");
                }
            }
            else
            {
                targetNode = scene.GetNodeByPath(nodePath);

                if (targetNode == null)
                {
                    throw new InvalidOperationException($"Node not found by path: '{nodePath}' in scene {scene.SceneID}");
                }
            }

            var p= PropertyPathHandler.GetValueByPath(targetNode,typeName, containerName, propName);


            return p;
        }

        /// <summary>
        /// 反射提取指定组件属性并统一展平（展开 GroupEPData 和 DictEPData）
        /// </summary>
        public static ProData[] ExtractFlattenedProperties(Node node, IComponent com)
        {
            if (com == null) return Array.Empty<ProData>();

            using var eps = CEM.GetEPS(com);
            if (eps == null || eps.Count == 0) return Array.Empty<ProData>();

            var list = new List<ProData>();

            foreach (var ep in eps)
            {
                if (ep is DictEPData d)
                {
                    foreach (var kv in d.kvs)
                    {
                        list.Add(new ProData
                        {
                            path = CEM.GetPath(node, com, d.name, kv),
                            type = kv.type,
                            value = kv.GetValue()
                        });
                    }
                }
                else if (ep is GroupEPData g)
                {
                    foreach (var kv in g.kvs)
                    {
                        list.Add(new ProData
                        {
                            path = CEM.GetPath(node, com, string.Empty, kv),
                            type = kv.type,
                            value = kv.GetValue()
                        });
                    }
                }
                else
                {
                    list.Add(new ProData
                    {
                        path = CEM.GetPath(node, com, string.Empty, ep),
                        type = ep.type,
                        value = ep.GetValue()
                    });
                }
            }

            return list.ToArray();
        }

        #endregion

        #region 3. 属性写入与同步 (Write & Prefab Sync)

        /// <summary>
        /// 方式 A：通过 EPData 结构化写入属性（网络协议、Undo/Redo 使用）
        /// </summary>
        public static void SetPropertyValue(
            Node node,
            string component_type,
            string containerName,
            EPData data,
            bool recordUndo = true)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (data == null) throw new ArgumentNullException(nameof(data));

            var target = ResolveTarget(node, component_type);
            if (target == null)
            {
                throw new InvalidOperationException($"Target not found on node '{node.Name}', component_type: {component_type}");
            }

            AnimationRollbackSystem.Instance.BeforeChange(node, 1);

            object oldValue = null;

            // 1. 设值并抓取旧值
            if (!string.IsNullOrEmpty(containerName))
            {
                oldValue = CEM.GetValue(target, containerName, data.name);
                CEM.SetValue(target, containerName, data);
            }
            else
            {
                oldValue = CEM.GetValue(target, data.name);
                CEM.SetValue(target, data);
            }

            // 2. 运行时记录与 Prefab 数据覆写同步
            if (recordUndo)
            {
                REM.Reocrd(node, target as IComponent, containerName, data, oldValue);
            }

            REM.SetPrefabData(node, target as IComponent, containerName, data);

            // 3. 关键属性变更系统通知
            NotifyNodeKeyPropertyChanged(node, target, data.name);

            // 4. 脏标记
            node.Scene.AnyChanged = true;
        }

        /// <summary>
        /// 方式 B：通过完整属性路径与字符串写入（控制台命令、AI 使用）
        /// 示例 propPath: "UI/MainMenu/属性装备卡/Weapon&lt;UIText>Text"
        /// </summary>
        public static void SetPropertyByPath(
            LCID sceneId,
            LCID node_id,
            string propPath,
            string valType,
            string valStr,
            bool autoLoadScene = true)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null && autoLoadScene && !sceneId.IsZero)
            {
                scene = SceneService.LoadAndOpenScene(sceneId);
            }

            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found. scene_id: {sceneId}");
            }

            Node targetNode = null;

            PropertyPathHandler.ParsePath(propPath, out var nodePath, out var typeName, out var containerName, out var propName);

            if (node_id.IsValid)
            {
                targetNode = scene.GetNode(node_id);

                if (targetNode == null)
                {
                    throw new InvalidOperationException($"Node not found by LCID:{node_id}");
                }   
            }
            else
            {
                targetNode = scene.GetNodeByPath(nodePath);

                if (targetNode == null)
                {
                    throw new InvalidOperationException($"Node not found by path: '{nodePath}' in scene {scene.SceneID}");
                }
            }

            if (!PropertyPathHandler.IsPathValid(targetNode, typeName, containerName, propName,out var msg))
            {
                throw new InvalidOperationException(msg);
            }

            AnimationRollbackSystem.Instance.BeforeChange(targetNode, 1);

            // 3. 将输入字符串值转换为无类型中间件对象 (TypelessObject)
            var to = ConvertToTypelessObject(valType, valStr);

            // 4. 灌入 Prefab 数据与运行时对象
            PropertyPathHandler.FillData(targetNode, typeName, containerName, propName, to);

            // 5. 关键属性触发刷新事件
            NotifyNodeKeyPropertyChanged(targetNode, targetNode, propName.ToString());

            // 6. 标记场景脏
            scene.AnyChanged = true;
        }

        #endregion

        #region 4. 辅助函数

        /// <summary>
        /// 将字符串/JSON 转换为引擎底层的 TypelessObject
        /// </summary>
        public static WeaktypeObject ConvertToTypelessObject(string valType, string valStr)
        {
            var targetType = TypeMapper.Map(valType);
            if (targetType == null)
            {
                throw new InvalidOperationException($"Type '{valType}' not found in TypeMaper.");
            }

            var to = new WeaktypeObject();

            if (targetType == typeof(string))
            {
                // string 类型允许直接赋值裸字符串
                to.SetValue(valStr, valType);
            }
            else if (typeof(Resource).IsAssignableFrom(targetType))
            {
                if (!LCID.TryParse(valStr, out var rid))
                {
                    throw new FormatException($"{valStr} not a lcid");
                }

                to.SetValue(rid);
            }
            else if (targetType.IsEnum)
            {
                to.SetValue(Enum.Parse(targetType,valStr), valType);
            }
            else
            {
                // 复合类型（Vector3、Color、struct 等）走 JSON 反序列化
                to.SetJson(valStr, valType);
            }

            return to;
        }

        /// <summary>
        /// 针对 Node 核心内置属性触发事件广播
        /// </summary>
        private static void NotifyNodeKeyPropertyChanged(Node node, object target, string propName)
        {
            if (target is not Node) return;

            if (propName == nameof(Node.Name))
            {
                CmdCenter.Instance.Add(new NodeUpdatedNote
                {
                    data = new HierarchyTreeItem(node),
                    scene_id = node.Scene.SceneID
                });
            }
            //else if (propName == nameof(Node.ActiveSelf))
            //{
            //    EngineShared.EventBus.Publish(new NodeActiveChangedNote
            //    {
            //        node_id = node.ObjectID,
            //        scene_id = node.Scene.SceneID,
            //        active_self = node.ActiveSelf,
            //        active = node.Active
            //    });
            //}
        }

        #endregion

        #region 5. 前端面板 ComponentDataDto 工厂 (Inspector DTOs)

        /// <summary>
        /// 获取节点上挂载的全部组件 DTO 列表（包含 Node(type=2)、UI(type=1) 与普通组件(type=0)）
        /// 专供前端 Inspector 检查器面板渲染使用
        /// </summary>
        public static ComponentDataDto[] GetNodeComponentDtos(Node node)
        {
            if (node == null) return Array.Empty<ComponentDataDto>();

            var list = new List<ComponentDataDto>();
            LCID sceneId = node.Scene.SceneID;
            LCID nodeId = node.ObjectID;

            // 1. Node 基础属性 (type = 2, 不可移除)
            list.Add(new ComponentDataDto
            {
                Name = "Node",
                scene_id = sceneId,
                node_id = nodeId,
                component_id = LCID.Zero,
                component_type=TypeMapper.Node,
                Properties = CEM.GetEPS(node).ToArray(),
                type = 2,
                removeable = false
            });

            // 2. UIElement 属性（如果是 UI 节点，type = 1, 不可移除）
            if (node.IsUINode && node.uie != null)
            {
                list.Add(new ComponentDataDto
                {
                    Name = "UI",
                    scene_id = sceneId,
                    node_id = nodeId,
                    component_id = node.uie.ObjectID,
                    component_type = TypeMapper.UIElement,
                    Properties = CEM.GetEPS(node.uie).ToArray(),
                    type = 1,
                    removeable = false
                });
            }

            // 3. 普通挂载组件列表 (type = 0, 可移除)
            foreach (var com in node.GetComponents())
            {
                list.Add(new ComponentDataDto
                {
                    Name = com.GetType().Name,
                    scene_id = sceneId,
                    node_id = nodeId,
                    component_id = com.ObjectID,
                    component_type = TypeMapper.Map(com),
                    Properties = CEM.GetEPS(com).ToArray(),
                    type = 0,
                    removeable = true
                });
            }

            return list.ToArray();
        }

        /// <summary>
        /// 获取节点上单个指定组件（或 Node / UIElement）的 ComponentDataDto
        /// </summary>
        public static ComponentDataDto GetComponentDto(Node node, LCID componentId)
        {
            if (node == null) return null;

            LCID sceneId = node.Scene.SceneID;
            LCID nodeId = node.ObjectID;

            // 1. Node
            if (componentId.IsZero)
            {
                using var eps = CEM.GetEPS(node);

                return new ComponentDataDto
                {
                    Name = "Node",
                    scene_id = sceneId,
                    node_id = nodeId,
                    component_id = LCID.Zero,
                    component_type = TypeMapper.Node,
                    Properties = eps.ToArray(),
                    type = 2,
                    removeable = false
                };
            }

            // 2. UI
            if (node.IsUINode && node.uie != null && componentId == node.uie.ObjectID)
            {
                using var eps = CEM.GetEPS(node.uie);

                return new ComponentDataDto
                {
                    Name = "UI",
                    scene_id = sceneId,
                    node_id = nodeId,
                    component_id = componentId,
                    component_type = TypeMapper.UIElement,
                    Properties = eps.ToArray(),
                    type = 1,
                    removeable = false
                };
            }

            // 3. 普通组件
            var com = node.GetComponent(componentId);
            if (com == null) return null;

            {
                using var eps = CEM.GetEPS(com);

                return new ComponentDataDto
                {
                    Name = com.GetType().Name,
                    scene_id = sceneId,
                    node_id = nodeId,
                    component_id = componentId,
                    component_type = TypeMapper.Map(com),
                    Properties = eps.ToArray(),
                    type = 0,
                    removeable = true
                };
            }


        }

        #endregion
    }

}
