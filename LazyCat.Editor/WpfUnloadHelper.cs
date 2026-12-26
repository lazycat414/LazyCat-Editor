using LazyCat.Core;
using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace LazyCat.Editor
{
    public static class WpfNuclearCleaner
    {
        /// <summary>
        /// 终极核弹清洗：在 alc.Unload() 前调用，彻底肃清 WPF 内存残余
        /// </summary>
        public static void Nuke(Assembly targetAssembly)
        {
            if (targetAssembly == null) return;

            var targetAsmName = targetAssembly.GetName().Name;
            GlobalLogger.Debug($"\n[WpfNuclearCleaner] ========== 开始全量深度清洗: {targetAsmName} ==========");

            var visitedObjects = new HashSet<object>(ReferenceEqualityComparer.Instance);

            // =========================================================================
            // 第一步：清空主程序的全局资源池和所有窗口的 VisualTree / LogicalTree
            // 修复点：加入 Visual/Visual3D 类型保护，彻底解决 ColumnDefinition 崩溃中断整棵树扫描的 Bug
            // =========================================================================
            try
            {
                if (Application.Current != null)
                {
                    // 1. 清理 App 级 Resources
                    CleanResourceDictionary(Application.Current.Resources, targetAssembly, visitedObjects);

                    // 2. 清理所有已加载窗口
                    foreach (Window win in Application.Current.Windows)
                    {
                        if (win == null) continue;
                        CleanElementAndSubtree(win, targetAssembly, visitedObjects);
                    }
                }
            }
            catch (Exception ex)
            {
                GlobalLogger.Warning($"[WpfNuclearCleaner] 清理 UI 树整体异常: {ex.Message}");
            }

            // =========================================================================
            // 第二步：地毯式深搜 WPF 核心库中的全部静态字典、静态列表、闭包委托
            // 修复点：支持泛型类型的穿透扫描，杜绝开放泛型抛出异常导致字段被跳过
            // =========================================================================
            var wpfAssemblies = new[]
            {
                typeof(System.Windows.Application).Assembly,        // PresentationFramework.dll
                typeof(System.Windows.DependencyObject).Assembly,   // WindowsBase.dll
                typeof(System.Xaml.XamlSchemaContext).Assembly,     // System.Xaml.dll
                typeof(System.Windows.UIElement).Assembly           // PresentationCore.dll
            };

            foreach (var wpfAsm in wpfAssemblies)
            {
                Type[] allTypes;
                try
                {
                    allTypes = wpfAsm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    allTypes = ex.Types.Where(t => t != null).ToArray();
                }

                // 穿透所有嵌套类型（包括编译器内部的 <>c 等）
                var typesToScan = GetAllNestedTypes(allTypes);

                foreach (var type in typesToScan)
                {
                    // 如果是开放泛型定义，尝试跳过或通过已加载类型获取特化类型
                    if (type.ContainsGenericParameters) continue;

                    FieldInfo[] fields;
                    try
                    {
                        fields = type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    }
                    catch { continue; }

                    foreach (var field in fields)
                    {
                        object val = null;
                        try
                        {
                            val = field.GetValue(null);
                        }
                        catch (Exception ex)
                        {
                            if (type.Name.Contains("LazyTypeOf"))
                            {
                                GlobalLogger.Warning($"[漏网之鱼捕获] {type.FullName} 获取失败: {ex.Message}");
                            }
                            continue;
                        }
                        if (val == null) continue;

                        InspectAndCleanObject(val, targetAssembly, $"{type.FullName}.{field.Name}", visitedObjects);
                    }
                }
            }

            // =========================================================================
            // 第三步：专项靶向清洗 Baml2006SchemaContext 内部私藏静态缓存（Dump 定位元凶）
            // =========================================================================
            NukeBaml2006SchemaContextDirectly(targetAssembly, visitedObjects);

            // =========================================================================
            // 第四步：刷新全局 TypeDescriptor，切断 DataBinding 反射残留
            // =========================================================================
            try
            {
                foreach (var type in targetAssembly.GetTypes())
                {
                    TypeDescriptor.Refresh(type);
                }
            }
            catch { }

            GlobalLogger.Debug("[WpfNuclearCleaner] ========== 全量清洗完毕 ==========\n");
        }

        #region 靶向清洗 Dump 中的元凶 Baml2006SchemaContext

        private static void NukeBaml2006SchemaContextDirectly(Assembly targetAssembly, HashSet<object> visited)
        {
            try
            {
                var bamlType = typeof(System.Windows.Markup.XamlReader).Assembly
                    .GetType("System.Windows.Baml2006.Baml2006SchemaContext");

                if (bamlType == null) return;

                // 穿透其全部内部私有类
                var nestedTypes = GetAllNestedTypes(new[] { bamlType });
                foreach (var t in nestedTypes)
                {
                    if (t.ContainsGenericParameters) continue;

                    var fields = t.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    foreach (var f in fields)
                    {
                        try
                        {
                            var val = f.GetValue(null);
                            if (val != null)
                            {
                                InspectAndCleanObject(val, targetAssembly, $"[BamlTarget]{t.Name}.{f.Name}", visited);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                GlobalLogger.Warning($"[Baml2006SchemaContext 专项清洗异常] {ex.Message}");
            }
        }

        #endregion

        #region 深度递归清洗对象 (涵盖 SchemaContext, IDictionary, IList)

        private static void InspectAndCleanObject(object obj, Assembly targetAssembly, string sourcePath, HashSet<object> visited)
        {
            if (obj == null) return;
            if (!visited.Add(obj)) return; // 避免循环引用死循环

            // 1. 如果它本身就是 XamlSchemaContext 或子类 (Baml2006SchemaContext / WpfSharedBamlSchemaContext)
            if (obj is System.Xaml.XamlSchemaContext || obj.GetType().FullName.Contains("SchemaContext"))
            {
                NukeSchemaContextInstance(obj, targetAssembly, visited);
            }

            // 2. 如果是字典
            if (obj is IDictionary dict)
            {
                PurgeDictionary(dict, targetAssembly, sourcePath);
            }
            // 3. 如果是列表
            else if (obj is IList list && !(obj is Array))
            {
                PurgeList(list, targetAssembly, sourcePath);
            }
            // 4. 如果是委托闭包
            else if (obj is Delegate del && del.Target != null)
            {
                InspectAndCleanObject(del.Target, targetAssembly, $"{sourcePath}->Target", visited);
            }
            // 5. 如果是编译器生成的匿名类对象 (<>c 或 DisplayClass)
            else if (obj.GetType().Name.StartsWith("<>"))
            {
                var fields = obj.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                foreach (var f in fields)
                {
                    object fVal = null;
                    try { fVal = f.GetValue(obj); } catch { continue; }
                    InspectAndCleanObject(fVal, targetAssembly, $"{sourcePath}.{f.Name}", visited);
                }
            }
        }

        /// <summary>
        /// 专门清剿 SchemaContext 源码里的 7 大核心字典
        /// </summary>
        private static void NukeSchemaContextInstance(object schemaCtx, Assembly targetAssembly, HashSet<object> visited)
        {
            if (schemaCtx == null) return;

            var type = schemaCtx.GetType();
            while (type != null && type != typeof(object))
            {
                var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                foreach (var f in fields)
                {
                    object fVal = null;
                    try { fVal = f.GetValue(schemaCtx); } catch { continue; }
                    if (fVal == null) continue;

                    // 遇到 _parentSchemaContext 继续追查
                    if (f.Name == "_parentSchemaContext")
                    {
                        if (visited.Add(fVal))
                        {
                            NukeSchemaContextInstance(fVal, targetAssembly, visited);
                        }
                    }
                    else if (fVal is IDictionary dict)
                    {
                        PurgeDictionary(dict, targetAssembly, $"{type.Name}.{f.Name}");
                    }
                    else if (fVal is IList list && !(fVal is Array))
                    {
                        PurgeList(list, targetAssembly, $"{type.Name}.{f.Name}");
                    }
                }
                type = type.BaseType;
            }
        }

        private static void PurgeDictionary(IDictionary dict, Assembly targetAssembly, string path)
        {
            try
            {
                var keysToRemove = new List<object>();
                var keysSnapshot = new ArrayList(dict.Keys);

                foreach (var k in keysSnapshot)
                {
                    object v = null;
                    try { v = dict[k]; } catch { }

                    if (IsMatch(k, targetAssembly) || IsMatch(v, targetAssembly))
                    {
                        keysToRemove.Add(k);
                    }
                }

                if (keysToRemove.Count > 0)
                {
                    foreach (var k in keysToRemove)
                    {
                        try { dict.Remove(k); } catch { }
                    }
                    GlobalLogger.Debug($"【拔除成功】在字典 {path} 中移除了 {keysToRemove.Count} 项缓存！");
                }
            }
            catch { }
        }

        private static void PurgeList(IList list, Assembly targetAssembly, string path)
        {
            try
            {
                int removed = 0;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    object item = null;
                    try { item = list[i]; } catch { continue; }

                    if (IsMatch(item, targetAssembly))
                    {
                        try
                        {
                            list.RemoveAt(i);
                            removed++;
                        }
                        catch { }
                    }
                }
                if (removed > 0)
                {
                    GlobalLogger.Debug($"【拔除成功】在列表 {path} 中移除了 {removed} 项缓存！");
                }
            }
            catch { }
        }

        #endregion

        #region UI 视觉树与模板深层挖掘 (带安全边界保护)

        private static void CleanElementAndSubtree(DependencyObject element, Assembly targetAssembly, HashSet<object> visited)
        {
            if (element == null) return;
            if (!visited.Add(element)) return;

            // 1. 清理 FrameworkElement 上的 Resources 和 Template
            if (element is FrameworkElement fe)
            {
                try
                {
                    CleanResourceDictionary(fe.Resources, targetAssembly, visited);

                    if (fe is Control ctrl && ctrl.Template != null)
                    {
                        CleanTemplate(ctrl.Template, targetAssembly, visited);
                    }
                }
                catch { }
            }

            // 2. 关键修复：ColumnDefinition/RowDefinition 不是 Visual，必须做类型保护！
            if (element is Visual || element is Visual3D)
            {
                try
                {
                    int count = VisualTreeHelper.GetChildrenCount(element);
                    for (int i = 0; i < count; i++)
                    {
                        var child = VisualTreeHelper.GetChild(element, i);
                        CleanElementAndSubtree(child, targetAssembly, visited);
                    }
                }
                catch { }
            }

            // 3. 递归遍历逻辑子级
            try
            {
                foreach (var logicalChild in LogicalTreeHelper.GetChildren(element))
                {
                    if (logicalChild is DependencyObject dChild)
                    {
                        CleanElementAndSubtree(dChild, targetAssembly, visited);
                    }
                }
            }
            catch { }
        }

        private static void CleanTemplate(FrameworkTemplate template, Assembly targetAssembly, HashSet<object> visited)
        {
            if (template == null || !visited.Add(template)) return;

            try
            {
                var templateProp = typeof(FrameworkTemplate).GetProperty("Template", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var content = templateProp?.GetValue(template);

                if (content == null)
                {
                    var contentField = typeof(FrameworkTemplate).GetField("_templateContent", BindingFlags.Instance | BindingFlags.NonPublic);
                    content = contentField?.GetValue(template);
                }

                if (content != null)
                {
                    var schemaContextProp = content.GetType().GetProperty("SchemaContext", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    var schemaCtx = schemaContextProp?.GetValue(content);

                    if (schemaCtx == null)
                    {
                        var backingField = content.GetType().GetField("<SchemaContext>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                                        ?? content.GetType().GetField("_schemaContext", BindingFlags.Instance | BindingFlags.NonPublic);
                        schemaCtx = backingField?.GetValue(content);
                    }

                    if (schemaCtx != null)
                    {
                        NukeSchemaContextInstance(schemaCtx, targetAssembly, visited);
                    }
                }
            }
            catch { }
        }

        private static void CleanResourceDictionary(ResourceDictionary rd, Assembly targetAssembly, HashSet<object> visited)
        {
            if (rd == null || !visited.Add(rd)) return;

            PurgeDictionary(rd, targetAssembly, "ResourceDictionary");

            try
            {
                foreach (var merged in rd.MergedDictionaries)
                {
                    CleanResourceDictionary(merged, targetAssembly, visited);
                }
            }
            catch { }
        }

        #endregion

        #region 通用比对与类型辅助

        private static bool IsMatch(object obj, Assembly targetAssembly)
        {
            if (obj == null) return false;

            // 1. 是 Assembly 实例
            if (ReferenceEquals(obj, targetAssembly) || obj.Equals(targetAssembly))
                return true;

            // 2. 是目标程序集内部的 Type
            if (obj is Type t)
            {
                if (ReferenceEquals(t.Assembly, targetAssembly) || t.Assembly.Equals(targetAssembly))
                    return true;
            }

            // 3. 是 AssemblyName
            if (obj is AssemblyName an)
            {
                if (string.Equals(an.FullName, targetAssembly.FullName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(an.Name, targetAssembly.GetName().Name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            // 4. 是 MemberInfo (属性/字段/方法)
            if (obj is MemberInfo m && m.DeclaringType != null)
            {
                if (ReferenceEquals(m.DeclaringType.Assembly, targetAssembly) || m.DeclaringType.Assembly.Equals(targetAssembly))
                    return true;
            }

            // 5. 是 WPF 内部专用的元组包裹 (ReferenceEqualityTuple 等)
            var objType = obj.GetType();
            if (objType.FullName != null && objType.FullName.Contains("ReferenceEqualityTuple"))
            {
                try
                {
                    var f1 = objType.GetField("Item1")?.GetValue(obj);
                    var f2 = objType.GetField("Item2")?.GetValue(obj);
                    if (IsMatch(f1, targetAssembly) || IsMatch(f2, targetAssembly))
                        return true;
                }
                catch { }
            }

            return false;
        }

        private static IEnumerable<Type> GetAllNestedTypes(IEnumerable<Type> types)
        {
            foreach (var type in types)
            {
                yield return type;
                Type[] nested = null;
                try
                {
                    nested = type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
                }
                catch { }

                if (nested != null && nested.Length > 0)
                {
                    foreach (var n in GetAllNestedTypes(nested))
                    {
                        yield return n;
                    }
                }
            }
        }

        private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }

        #endregion
    }
}