using LazyCat.Core;
using LazyCat.Core.UI;
using System;
using System.Collections.Generic;
using System.Text;

namespace LazyCat.Services
{
    #region UI 控件枚举

    /// <summary>
    /// 支持创建的标准 UI 控件类型
    /// </summary>
    public enum UIWidgetType
    {
        Image = 0,
        Checkbox = 1,
        Slider = 2,
        TextBox = 3,
        ScrollView = 4,
        Dropdown = 5,
        Label = 6,
        Panel = 7,
        VerticalScrollBar = 8,
        HorizontalScrollBar = 9,
        Button = 11
    }

    #endregion

    /// <summary>
    /// UI 控件创建与组装业务服务
    /// 统一管理 UI 控件的工厂生成、UI 父级/Root 自动寻址、脏标记维护
    /// </summary>
    public static class UICreationService
    {
        #region 1. 统一创建接口

        /// <summary>
        /// 创建 UI 控件（支持强类型枚举、自动挂载 UI Root、重命名与脏标记维护）
        /// </summary>
        public static Node CreateWidget(
            LCID sceneId,
            UIWidgetType widgetType,
            LCID? parentNodeId = null,
            string parentPath = null,
            string widgetName = null)
        {
            // 1. 定位目标场景
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);

            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found: {sceneId}");
            }

            // 2. 寻址父节点（支持 ID、Path，以及未指定时自动回退挂载至场景 UI Root）
            var parentNode = ResolveUIParentNode(scene, parentNodeId, parentPath);

            // 3. 工厂实例化对应控件
            Node createdNode = InstantiateWidget(widgetType, parentNode);
            if (createdNode == null)
            {
                throw new InvalidOperationException($"Failed to instantiate UI widget of type '{widgetType}'.");
            }

            // 4. 自定义命名
            if (!string.IsNullOrEmpty(widgetName))
            {
                createdNode.Name = widgetName;
            }

            // 5. 修复原代码遗漏：必须标记场景脏
            scene.AnyChanged = true;

            return createdNode;
        }

        /// <summary>
        /// 重载：通过字符串名称创建控件（供控制台 / AI 驱动）
        /// 例如 "Button", "UIImage", "Label", "ScrollView"
        /// </summary>
        public static Node CreateWidget(
            LCID sceneId,
            string widgetTypeName,
            LCID? parentNodeId = null,
            string parentPath = null,
            string widgetName = null)
        {
            if (!TryParseWidgetType(widgetTypeName, out var widgetType))
            {
                throw new ArgumentException($"Unknown UI widget type string: '{widgetTypeName}'");
            }

            return CreateWidget(sceneId, widgetType, parentNodeId, parentPath, widgetName);
        }

        /// <summary>
        /// 重载：兼容旧协议的整数魔数类型
        /// </summary>
        public static Node CreateWidget(
            LCID sceneId,
            int rawType,
            LCID? parentNodeId = null,
            string parentPath = null,
            string widgetName = null)
        {
            var widgetType = ParseRawType(rawType);
            return CreateWidget(sceneId, widgetType, parentNodeId, parentPath, widgetName);
        }

        #endregion

        #region 2. 内部工厂分发

        private static Node InstantiateWidget(UIWidgetType type, Node parent)
        {
            return type switch
            {
                UIWidgetType.Image => UIMethods.NewUIImage(parent).node,
                UIWidgetType.Checkbox => UIMethods.NewUICheckbox(parent).node,
                UIWidgetType.Slider => UIMethods.NewUISlider(parent).node,
                UIWidgetType.TextBox => UIMethods.NewUITextBox(parent).node,
                UIWidgetType.ScrollView => UIMethods.NewUIScrollView(parent).node,
                UIWidgetType.Dropdown => UIMethods.NewUIDropdown(parent).node,
                UIWidgetType.Label => UIMethods.NewUILabel(parent).node,
                UIWidgetType.Panel => UIMethods.NewUIPanel(parent).node,
                UIWidgetType.VerticalScrollBar => UIMethods.NewUIScrollBar(parent, ScrollBarOrientation.Vertical).node,
                UIWidgetType.HorizontalScrollBar => UIMethods.NewUIScrollBar(parent, ScrollBarOrientation.Horizontal).node,
                UIWidgetType.Button => UIMethods.NewUIButton(parent).node,
                _ => throw new NotSupportedException($"Widget type '{type}' is not supported.")
            };
        }

        #endregion

        #region 3. 辅助解析与父节点自动寻找

        /// <summary>
        /// 解析 UI 父节点（支持显式指定，以及自动寻找场景内 UI 根节点）
        /// </summary>
        private static Node ResolveUIParentNode(SceneBase scene, LCID? parentNodeId, string parentPath)
        {
            Node parentNode = null;

            if (parentNodeId.IsValid() || !string.IsNullOrEmpty(parentPath))
            {
                parentNode = NodeService.FindNode(scene, parentNodeId, parentPath, required: true);
            }
            else
            {
                // 容错：如果未传 parent，自动寻找场景内已存在的 UI 根节点 (is_uiroot)
                parentNode = scene.Nodes.FirstOrDefault(n => n.IsUINode && n.uie != null && n.uie.is_uiroot);

                if (parentNode == null)
                {
                    throw new InvalidOperationException("Parent node was not specified and no UI Root found in scene. Please create a UI Root first.");
                }
            }

            // 校验父节点是否合法承载 UI
            if (!parentNode.IsUINode)
            {
                throw new InvalidOperationException($"Node '{parentNode.Name}' is not a UI node. UI elements must be parented under UI nodes.");
            }

            return parentNode;
        }

        private static UIWidgetType ParseRawType(int rawType)
        {
            // 兼容原 switch 里 2 和 10 都是 Slider 的特殊情况
            if (rawType == 10) return UIWidgetType.Slider;

            if (Enum.IsDefined(typeof(UIWidgetType), rawType))
            {
                return (UIWidgetType)rawType;
            }

            throw new ArgumentOutOfRangeException(nameof(rawType), $"Invalid UI raw type index: {rawType}");
        }

        private static bool TryParseWidgetType(string name, out UIWidgetType widgetType)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                widgetType = default;
                return false;
            }

            // 去除常见的 UI 前缀（如 "UIButton" -> "Button", "UILabel" -> "Label"）
            string cleanName = name.Trim();
            if (cleanName.StartsWith("UI", StringComparison.OrdinalIgnoreCase) && cleanName.Length > 2)
            {
                cleanName = cleanName.Substring(2);
            }

            return Enum.TryParse(cleanName, ignoreCase: true, out widgetType);
        }

        #endregion
    }
}
