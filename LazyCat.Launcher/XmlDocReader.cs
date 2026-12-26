using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace LazyCat.Launcher
{

    public sealed class XmlMemberDoc
    {
        public string MemberId { get; init; } = "";
        public string Name { get; init; } = "";
        public string Summary { get; init; } = "";
        public string Remarks { get; init; } = "";
        public string Returns { get; init; } = "";
        public string? InheritDocCref { get; init; }
        public bool HasInheritDoc { get; init; }
        public IReadOnlyList<(string Name, string Desc)> Params { get; init; } = [];
    }

    internal static class XmlDocReader
    {
        private static readonly Regex GenericParamRegex = new(@"(?<![`\w])`(\d+)", RegexOptions.Compiled);
        private static readonly Regex MethodArityRegex = new(@"(?<=\w)``(\d+)", RegexOptions.Compiled);
        private static readonly Regex MethodGenericParamRefRegex = new(@"(?<![`\w])``(\d+)\b", RegexOptions.Compiled);

        private static readonly object InitLock = new();
        private static volatile bool _isInitialized;

        private static List<XmlMemberDoc> _members = [];
        private static FrozenDictionary<string, XmlMemberDoc> _memberMap;
        private static FrozenDictionary<string, List<XmlMemberDoc>> _typeMembers;

        // 仅缓存成功反查到的 Type，避免后续动态加载程序集后命中负缓存
        private static readonly ConcurrentDictionary<string, Type> ResolvedTypeCache = new(StringComparer.Ordinal);

        public static bool IsInitialized => _isInitialized;

        static public void Clear()
        {
            ResolvedTypeCache.Clear();
        }

        private static string? ResolveLocalizedXmlPath(string xmlPath, CultureInfo? uiCulture = null)
        {
            var fullInputPath = Path.GetFullPath(
                Path.IsPathRooted(xmlPath)
                    ? xmlPath
                    : Path.Combine(AppContext.BaseDirectory, xmlPath));

            var baseDir = Path.GetDirectoryName(fullInputPath)!;
            var fileName = Path.GetFileName(fullInputPath);

            // 1. 按 CultureInfo.Parent 逐级回退（如 zh-TW -> zh-Hant -> zh）
            var current = uiCulture ?? CultureInfo.CurrentUICulture;
            while (!string.IsNullOrEmpty(current.Name) && !Equals(current, CultureInfo.InvariantCulture))
            {
                var candidate = Path.Combine(baseDir, current.Name, fileName);
                if (File.Exists(candidate))
                    return candidate;

                if (Equals(current.Parent, current)) break;
                current = current.Parent;
            }

            // 2. 回退到基准目录本身（无语言子文件夹的情况）
            if (File.Exists(fullInputPath))
                return fullInputPath;

            // 3. 最终兜底到默认语言目录（如 "en"）
            var fallbackEn = Path.Combine(baseDir, "en", fileName);
            if (File.Exists(fallbackEn))
                return fallbackEn;

            return null;
        }

        /// <summary>
        /// 首次初始化加载指定的 XML 文档列表，并缓存 summary 与 name 等信息
        /// </summary>
        public static void Init(IEnumerable<string> xmlPaths)
        {
            if (xmlPaths == null || _isInitialized) return;

            lock (InitLock)
            {
                if (_isInitialized) return;

                var members = new List<XmlMemberDoc>();
                var memberMap = new Dictionary<string, XmlMemberDoc>(StringComparer.Ordinal);
                var typeMembers = new Dictionary<string, List<XmlMemberDoc>>(StringComparer.Ordinal);
                var loadedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var xmlPath in xmlPaths)
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(xmlPath)) continue;

                        var fullPath = ResolveLocalizedXmlPath(xmlPath);
                        if (fullPath is null || !loadedFiles.Add(fullPath)) continue;

                        var doc = XDocument.Load(fullPath);
                        var elements = doc.Root?.Element("members")?.Elements("member");
                        if (elements == null) continue;

                        foreach (var node in elements)
                        {
                            var memberId = node.Attribute("name")?.Value;
                            if (string.IsNullOrWhiteSpace(memberId) || memberMap.ContainsKey(memberId))
                                continue;

                            var inheritNode = node.Element("inheritdoc");
                            var entry = new XmlMemberDoc
                            {
                                MemberId = memberId,
                                Name = ExtractElementText(node.Element("name")),
                                Summary = ExtractElementText(node.Element("summary")),
                                Remarks = ExtractElementText(node.Element("remarks")),
                                Returns = ExtractElementText(node.Element("returns")),
                                HasInheritDoc = inheritNode != null,
                                InheritDocCref = inheritNode?.Attribute("cref")?.Value,
                                Params = node.Elements("param")
                                    .Select(p => (
                                        Name: p.Attribute("name")?.Value ?? "arg",
                                        Desc: ExtractElementText(p)))
                                    .ToList()
                            };

                            memberMap.Add(memberId, entry);
                            members.Add(entry);

                            var typeId = ExtractDeclaringTypeId(memberId);
                            if (typeId != null)
                            {
                                if (!typeMembers.TryGetValue(typeId, out var list))
                                {
                                    list = [];
                                    typeMembers[typeId] = list;
                                }
                                list.Add(entry);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(ex.Message);
                    }
                }

                _members = members;
                _memberMap = memberMap.ToFrozenDictionary();
                _typeMembers = typeMembers.ToFrozenDictionary();
                _isInitialized = true;
            }
        }

        static readonly string FIX = $"F:{typeof(LangKey).FullName}";

        public static string T(LangKey key)
        {
            var re = GetName($"{FIX}.{key}");

            if (string.IsNullOrEmpty(re))
            {
                return key.ToString();
            }

            return re;
        }


        #region 缓存查询接口 (Name / Summary)

        public static XmlMemberDoc? GetMemberDoc(string memberId)
        {
            if (!_isInitialized || string.IsNullOrWhiteSpace(memberId)) return null;
            return _memberMap.GetValueOrDefault(memberId);
        }

        public static XmlMemberDoc? GetTypeDoc(Type type)
        {
            if (!_isInitialized || type == null || type.IsGenericParameter) return null;
            return _memberMap.GetValueOrDefault("T:" + GetXmlTypeId(type));
        }

        public static XmlMemberDoc? GetMemberDoc(MemberInfo member)
        {
            if (!_isInitialized) return null;
            var id = GetXmlMemberId(member);
            return id != null ? _memberMap.GetValueOrDefault(id) : null;
        }

        public static string? GetName(string memberId)
        {
            var doc = ResolveMemberDoc(memberId);
            return string.IsNullOrEmpty(doc?.Name) ? null : doc.Name;
        }

        public static string? GetName(Type type)
        {
            var doc = ResolveTypeDoc(type);
            return string.IsNullOrEmpty(doc?.Name) ? null : doc.Name;
        }

        public static string? GetName(MemberInfo member)
        {
            if (member is Type type) return GetName(type);
            var id = GetXmlMemberId(member);
            return id != null ? GetName(id) : null;
        }

        public static string? GetSummary(string memberId)
        {
            var doc = ResolveMemberDoc(memberId);
            return string.IsNullOrEmpty(doc?.Summary) ? null : doc.Summary;
        }

        public static string? GetSummary(Type type)
        {
            var doc = ResolveTypeDoc(type);
            return string.IsNullOrEmpty(doc?.Summary) ? null : doc.Summary;
        }

        public static string? GetSummary(MemberInfo member)
        {
            if (member is Type type) return GetSummary(type);
            var id = GetXmlMemberId(member);
            return id != null ? GetSummary(id) : null;
        }

        public static (string Name, string Summary)? GetNameAndSummary(string memberId)
        {
            var doc = ResolveMemberDoc(memberId);
            return doc != null ? (doc.Name, doc.Summary) : null;
        }

        public static (string Name, string Summary)? GetNameAndSummary(Type type)
        {
            var doc = ResolveTypeDoc(type);
            return doc != null ? (doc.Name, doc.Summary) : null;
        }

        public static (string Name, string Summary)? GetNameAndSummary(MemberInfo member)
        {
            if (member is Type type) return GetNameAndSummary(type);
            var id = GetXmlMemberId(member);
            return id != null ? GetNameAndSummary(id) : null;
        }

        private static XmlMemberDoc? ResolveMemberDoc(string memberId)
        {
            var doc = GetMemberDoc(memberId);
            return doc != null ? ResolveInheritCref(doc) : null;
        }

        private static XmlMemberDoc? ResolveTypeDoc(Type type)
        {
            var doc = GetTypeDoc(type);
            if (doc == null) return null;

            doc = ResolveInheritCref(doc);
            if (!doc.HasInheritDoc || (!string.IsNullOrEmpty(doc.Name) && !string.IsNullOrEmpty(doc.Summary)))
            {
                return doc;
            }

            // 若无显式 cref，沿基类补充缺失的 Name / Summary
            var name = doc.Name;
            var summary = doc.Summary;
            var remarks = doc.Remarks;

            for (var baseType = type.BaseType; baseType != null && baseType != typeof(object); baseType = baseType.BaseType)
            {
                var baseDoc = GetTypeDoc(baseType);
                if (baseDoc == null) continue;
                baseDoc = ResolveInheritCref(baseDoc);

                if (string.IsNullOrEmpty(name)) name = baseDoc.Name;
                if (string.IsNullOrEmpty(summary)) summary = baseDoc.Summary;
                if (string.IsNullOrEmpty(remarks)) remarks = baseDoc.Remarks;

                if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(summary)) break;
            }

            return new XmlMemberDoc
            {
                MemberId = doc.MemberId,
                Name = name,
                Summary = summary,
                Remarks = remarks,
                Returns = doc.Returns,
                Params = doc.Params,
                HasInheritDoc = doc.HasInheritDoc,
                InheritDocCref = doc.InheritDocCref
            };
        }

        private static XmlMemberDoc ResolveInheritCref(XmlMemberDoc doc)
        {
            var cur = doc;
            var name = doc.Name;
            var summary = doc.Summary;
            var remarks = doc.Remarks;
            var returns = doc.Returns;
            var @params = doc.Params;

            for (int hop = 0; hop < 5 && !string.IsNullOrWhiteSpace(cur.InheritDocCref); hop++)
            {
                if (!_memberMap.TryGetValue(cur.InheritDocCref, out var target) || ReferenceEquals(target, cur))
                    break;

                if (string.IsNullOrEmpty(name)) name = target.Name;
                if (string.IsNullOrEmpty(summary)) summary = target.Summary;
                if (string.IsNullOrEmpty(remarks)) remarks = target.Remarks;
                if (string.IsNullOrEmpty(returns)) returns = target.Returns;
                if (@params.Count == 0 && target.Params.Count > 0) @params = target.Params;

                cur = target;
            }

            return ReferenceEquals(cur, doc)
                ? doc
                : new XmlMemberDoc
                {
                    MemberId = doc.MemberId,
                    Name = name,
                    Summary = summary,
                    Remarks = remarks,
                    Returns = returns,
                    Params = @params,
                    HasInheritDoc = doc.HasInheritDoc,
                    InheritDocCref = doc.InheritDocCref
                };
        }

        #endregion

        /// <summary>
        /// 根据关键字在已加载的 XML 缓存中搜索，提取类说明、名称、属性、字段、方法（含参数和返回值），并尝试通过反射补充数据类型
        /// </summary>
        public static string? SearchDoc(string keyword)
        {
            if (!_isInitialized || string.IsNullOrWhiteSpace(keyword) || _members.Count == 0)
                return null;

            XmlMemberDoc? typeMember = null;
            XmlMemberDoc? partialTypeMember = null;

            foreach (var m in _members)
            {
                if (!m.MemberId.StartsWith("T:", StringComparison.Ordinal)) continue;
                var typeName = m.MemberId[2..];

                if (typeName.EndsWith($".{keyword}", StringComparison.OrdinalIgnoreCase)
                    || typeName.Equals(keyword, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(m.Name) && m.Name.Equals(keyword, StringComparison.OrdinalIgnoreCase)))
                {
                    typeMember = m;
                    break;
                }

                if (partialTypeMember == null &&
                    (typeName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                     || (!string.IsNullOrEmpty(m.Name) && m.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase))))
                {
                    partialTypeMember = m;
                }
            }

            typeMember ??= partialTypeMember;
            if (typeMember != null)
            {
                return FormatTypeAndMembers(typeMember);
            }

            var matchedMembers = _members.Where(m =>
                m.MemberId.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(m.Name) && m.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            ).ToList();

            if (matchedMembers.Count > 0)
            {
                var sb = new StringBuilder();
                var nullabilityCtx = new NullabilityInfoContext();
                var reflectionCache = new Dictionary<string, ReflectionTypeInfo?>(StringComparer.Ordinal);

                sb.AppendLine(string.Format(T(LangKey.XmlDoc_SearchResultHeader), keyword));
                foreach (var m in matchedMembers)
                {
                    FormatSingleMember(sb, ResolveInheritCref(m), reflectionCache, nullabilityCtx);
                }
                return sb.ToString().TrimEnd();
            }

            return null;
        }

        /// <summary>
        /// 根据 Type 提取当前类及基类（副本）的 XML 文档，自动处理 override 去重、inheritdoc 继承与反射数据类型补充
        /// </summary>
        public static string? SearchDocWithBase(Type type)
        {
            if (!_isInitialized || type == null || _members.Count == 0)
                return null;

            // 1. 构建继承链（不包含 object）
            var chain = new List<Type>();
            for (var cur = type; cur != null && cur != typeof(object); cur = cur.BaseType)
            {
                chain.Add(cur);
            }
            if (chain.Count == 0) return null;

            var nullabilityCtx = new NullabilityInfoContext();

            var fields = new List<MemberDocEntry>();
            var props = new List<MemberDocEntry>();
            var methods = new List<MemberDocEntry>();

            var fieldMap = new Dictionary<string, MemberDocEntry>(StringComparer.Ordinal);
            var propMap = new Dictionary<string, MemberDocEntry>(StringComparer.Ordinal);
            var methodMap = new Dictionary<string, MemberDocEntry>(StringComparer.Ordinal);

            // 记录当前类自身声明的 override 成员签名，方便基类回退时标记 [重写]
            var derivedOverrideProps = new HashSet<string>(StringComparer.Ordinal);
            var derivedOverrideMethods = new HashSet<string>(StringComparer.Ordinal);

            string? typeName = null;
            string? typeSummary = null;
            string? typeRemarks = null;
            bool typeNeedsInheritDoc = false;
            bool hasAnyDoc = false;

            for (int level = 0; level < chain.Count; level++)
            {
                var curType = chain[level];
                var isDerived = level == 0;
                var xmlTypeId = GetXmlTypeId(curType);
                var prefixLen = xmlTypeId.Length + 3; // "{tag}:{xmlTypeId}."
                var friendlyBaseName = FormatFriendlyTypeName(curType);

                // 通过反射收集当前层的 override、private 信息以及 MemberInfo 映射
                var reflectionInfo = CollectReflectionInfo(curType);

                if (isDerived)
                {
                    derivedOverrideProps = reflectionInfo.OverrideProps;
                    derivedOverrideMethods = reflectionInfo.OverrideMethods;
                }

                // 类注释 (T:)
                if (_memberMap.TryGetValue("T:" + xmlTypeId, out var rawTypeNode))
                {
                    hasAnyDoc = true;
                    var typeNode = ResolveInheritCref(rawTypeNode);
                    if (isDerived)
                    {
                        typeName = typeNode.Name;
                        typeSummary = typeNode.Summary;
                        typeRemarks = typeNode.Remarks;
                        typeNeedsInheritDoc = typeNode.HasInheritDoc || string.IsNullOrEmpty(typeSummary);
                    }
                    else if (typeNeedsInheritDoc)
                    {
                        if (string.IsNullOrEmpty(typeName) && !string.IsNullOrEmpty(typeNode.Name))
                            typeName = typeNode.Name;
                        if (string.IsNullOrEmpty(typeSummary) && !string.IsNullOrEmpty(typeNode.Summary))
                            typeSummary = typeNode.Summary;
                        if (string.IsNullOrEmpty(typeRemarks) && !string.IsNullOrEmpty(typeNode.Remarks))
                            typeRemarks = typeNode.Remarks;

                        typeNeedsInheritDoc = string.IsNullOrEmpty(typeSummary);
                    }
                }
                else if (isDerived)
                {
                    typeNeedsInheritDoc = true;
                }

                // 查找该类型下的所有成员
                if (!_typeMembers.TryGetValue(xmlTypeId, out var childMembers))
                    continue;

                foreach (var node in childMembers)
                {
                    hasAnyDoc = true;
                    var rawName = node.MemberId;
                    var tag = rawName[0];
                    if (tag is not ('F' or 'P' or 'M')) continue;

                    var rawMemberSig = rawName[prefixLen..];

                    // 基类的构造函数不继承
                    if (!isDerived && tag == 'M' &&
                        (rawMemberSig.StartsWith("#ctor", StringComparison.Ordinal) ||
                         rawMemberSig.StartsWith("#cctor", StringComparison.Ordinal)))
                    {
                        continue;
                    }

                    // 将基类的泛型占位符 `0, `1 替换为当前继承链实例化后的真实类型名
                    var normalizedSig = ResolveGenericParameters(rawMemberSig, curType);

                    // 基类的 private 成员不复制到子类文档中
                    if (!isDerived)
                    {
                        if (tag == 'F' && reflectionInfo.PrivateFields.Contains(normalizedSig)) continue;
                        if (tag == 'P' && reflectionInfo.PrivateProps.Contains(normalizedSig)) continue;
                        if (tag == 'M' && reflectionInfo.PrivateMethods.Contains(normalizedSig)) continue;
                    }

                    // 解析可能存在的 <inheritdoc cref="..."/>
                    var effectiveNode = ResolveInheritCref(node);

                    switch (tag)
                    {
                        case 'F':
                            reflectionInfo.Fields.TryGetValue(normalizedSig, out var fieldInfo);
                            var fieldDisplay = fieldInfo != null
                                ? FormatFieldDisplay(fieldInfo, nullabilityCtx)
                                : normalizedSig;
                            MergeFieldOrProp(fields, fieldMap, normalizedSig, fieldDisplay, effectiveNode,
                                isDerived ? null : friendlyBaseName, isOverride: false);
                            break;

                        case 'P':
                            reflectionInfo.Properties.TryGetValue(normalizedSig, out var propInfo);
                            var propDisplay = propInfo != null
                                ? FormatPropertyDisplay(propInfo, nullabilityCtx)
                                : normalizedSig;
                            var isPropOverride = isDerived
                                ? reflectionInfo.OverrideProps.Contains(normalizedSig)
                                : derivedOverrideProps.Contains(normalizedSig);
                            MergeFieldOrProp(props, propMap, normalizedSig, propDisplay, effectiveNode,
                                isDerived ? null : friendlyBaseName, isPropOverride);
                            break;

                        case 'M':
                            reflectionInfo.Methods.TryGetValue(normalizedSig, out var methodBase);
                            var methodDisplay = methodBase != null
                                ? FormatMethodDisplay(methodBase, nullabilityCtx)
                                : FormatMethodDisplayName(normalizedSig);
                            var isMethodOverride = isDerived
                                ? reflectionInfo.OverrideMethods.Contains(normalizedSig)
                                : derivedOverrideMethods.Contains(normalizedSig);
                            MergeMethod(methods, methodMap, normalizedSig, methodDisplay, effectiveNode,
                                isDerived ? null : friendlyBaseName, isMethodOverride);
                            break;
                    }
                }
            }

            if (!hasAnyDoc) return null;

            // 2. 格式化输出
            var sb = new StringBuilder();
            var rootXmlId = GetXmlTypeId(type);
            sb.AppendLine($"========== [{T(LangKey.XmlDoc_Class)}] {FormatFriendlyTypeName(type)} ({rootXmlId}) ==========");

            if (!string.IsNullOrEmpty(typeName))
            {
                sb.AppendLine($"{T(LangKey.XmlDoc_Name)}: {typeName}");
            }

            if (chain.Count > 1)
            {
                sb.AppendLine($"{T(LangKey.XmlDoc_Inherit)}: {string.Join(" -> ", chain.Select(t => FormatFriendlyTypeName(t)))}");
            }

            sb.AppendLine($"{T(LangKey.XmlDoc_Summary)}: {(string.IsNullOrEmpty(typeSummary) ? T(LangKey.XmlDoc_NoSummary) : typeSummary)}");

            if (!string.IsNullOrEmpty(typeRemarks))
            {
                sb.AppendLine($"{T(LangKey.XmlDoc_Remarks)}: {typeRemarks}");
            }

            if (fields.Count > 0)
            {
                sb.AppendLine($"\n[{T(LangKey.XmlDoc_Field)}]:");
                foreach (var f in fields)
                {
                    var tags = BuildMemberTags(f);
                    var nameTag = !string.IsNullOrEmpty(f.Name) ? $" ({f.Name})" : "";
                    sb.AppendLine($"  • {f.DisplayName}{nameTag}{tags}: {(string.IsNullOrEmpty(f.Summary) ? T(LangKey.XmlDoc_None) : f.Summary)}");
                }
            }

            if (props.Count > 0)
            {
                sb.AppendLine($"\n[{T(LangKey.XmlDoc_Property)}]:");
                foreach (var p in props)
                {
                    var tags = BuildMemberTags(p);
                    var nameTag = !string.IsNullOrEmpty(p.Name) ? $" ({p.Name})" : "";
                    sb.AppendLine($"  • {p.DisplayName}{nameTag}{tags}: {(string.IsNullOrEmpty(p.Summary) ? T(LangKey.XmlDoc_None) : p.Summary)}");
                }
            }

            if (methods.Count > 0)
            {
                sb.AppendLine($"\n[{T(LangKey.XmlDoc_Method)}]:");
                foreach (var m in methods)
                {
                    var tags = BuildMemberTags(m);
                    var nameTag = !string.IsNullOrEmpty(m.Name) ? $" ({m.Name})" : "";
                    sb.AppendLine($"  ▶ {m.DisplayName}{nameTag}{tags}");
                    if (!string.IsNullOrEmpty(m.Summary))
                    {
                        sb.AppendLine($"     {T(LangKey.XmlDoc_Summary)}: {m.Summary}");
                    }
                    foreach (var (paramName, paramDesc) in m.Params)
                    {
                        sb.AppendLine($"     - {T(LangKey.XmlDoc_Param)} {paramName}: {(string.IsNullOrEmpty(paramDesc) ? T(LangKey.XmlDoc_NoDesc) : paramDesc)}");
                    }
                    if (!string.IsNullOrEmpty(m.Returns))
                    {
                        sb.AppendLine($"     - {T(LangKey.XmlDoc_Returns)}: {m.Returns}");
                    }
                }
            }

            return sb.ToString().TrimEnd();
        }

        private static string FormatMethodDisplayName(string signature)
        {
            var result = signature.Replace("#ctor", T(LangKey.XmlDoc_Constructor));

            var arityMatch = MethodArityRegex.Match(result);
            if (!arityMatch.Success || !int.TryParse(arityMatch.Groups[1].Value, out var arity) || arity <= 0)
            {
                return result;
            }

            var typeParams = arity == 1
                ? "<T>"
                : $"<{string.Join(", ", Enumerable.Range(1, arity).Select(i => $"T{i}"))}>";

            result = MethodArityRegex.Replace(result, typeParams, 1);

            result = MethodGenericParamRefRegex.Replace(result, m =>
            {
                if (int.TryParse(m.Groups[1].Value, out var idx))
                {
                    return arity == 1 && idx == 0 ? "T" : $"T{idx + 1}";
                }
                return m.Value;
            });

            return result;
        }

        #region 继承与反射辅助方法

        private sealed class ReflectionTypeInfo
        {
            public HashSet<string> OverrideProps { get; init; } = [];
            public HashSet<string> OverrideMethods { get; init; } = [];
            public HashSet<string> PrivateFields { get; init; } = [];
            public HashSet<string> PrivateProps { get; init; } = [];
            public HashSet<string> PrivateMethods { get; init; } = [];
            public Dictionary<string, FieldInfo> Fields { get; init; } = [];
            public Dictionary<string, PropertyInfo> Properties { get; init; } = [];
            public Dictionary<string, MethodBase> Methods { get; init; } = [];
        }

        private sealed class MemberDocEntry
        {
            public string Signature { get; init; } = "";
            public string DisplayName { get; init; } = "";
            public string Name { get; set; } = "";
            public string? SourceTypeName { get; set; }
            public bool IsOverride { get; set; }
            public bool NeedsInheritDoc { get; set; }
            public string Summary { get; set; } = "";
            public IReadOnlyList<(string Name, string Desc)> Params { get; set; } = [];
            public string Returns { get; set; } = "";
        }

        private static string BuildMemberTags(MemberDocEntry entry)
        {
            var list = new List<string>();
            if (entry.IsOverride) list.Add(T(LangKey.XmlDoc_Override));
            if (entry.SourceTypeName != null) list.Add($"{T(LangKey.XmlDoc_BaseClass)}: {entry.SourceTypeName}");
            return list.Count > 0 ? $" [{string.Join(", ", list)}]" : "";
        }

        private static void MergeFieldOrProp(
            List<MemberDocEntry> list,
            Dictionary<string, MemberDocEntry> map,
            string sig,
            string displayName,
            XmlMemberDoc node,
            string? sourceTypeName,
            bool isOverride)
        {
            if (map.TryGetValue(sig, out var existing))
            {
                if (existing.NeedsInheritDoc)
                {
                    if (string.IsNullOrEmpty(existing.Name) && !string.IsNullOrEmpty(node.Name))
                        existing.Name = node.Name;
                    if (!string.IsNullOrEmpty(node.Summary))
                    {
                        existing.Summary = node.Summary;
                        existing.NeedsInheritDoc = node.HasInheritDoc;
                    }
                }
                return;
            }

            var entry = new MemberDocEntry
            {
                Signature = sig,
                DisplayName = displayName,
                Name = node.Name,
                SourceTypeName = sourceTypeName,
                IsOverride = isOverride,
                Summary = node.Summary,
                NeedsInheritDoc = node.HasInheritDoc || (isOverride && string.IsNullOrEmpty(node.Summary))
            };

            list.Add(entry);
            map[sig] = entry;
        }

        private static void MergeMethod(
            List<MemberDocEntry> list,
            Dictionary<string, MemberDocEntry> map,
            string sig,
            string displayName,
            XmlMemberDoc node,
            string? sourceTypeName,
            bool isOverride)
        {
            if (map.TryGetValue(sig, out var existing))
            {
                if (existing.NeedsInheritDoc)
                {
                    if (string.IsNullOrEmpty(existing.Name) && !string.IsNullOrEmpty(node.Name))
                        existing.Name = node.Name;
                    if (string.IsNullOrEmpty(existing.Summary) && !string.IsNullOrEmpty(node.Summary))
                        existing.Summary = node.Summary;
                    if (existing.Params.Count == 0 && node.Params.Count > 0)
                        existing.Params = node.Params;
                    if (string.IsNullOrEmpty(existing.Returns) && !string.IsNullOrEmpty(node.Returns))
                        existing.Returns = node.Returns;

                    existing.NeedsInheritDoc = node.HasInheritDoc || string.IsNullOrEmpty(existing.Summary);
                }
                return;
            }

            var entry = new MemberDocEntry
            {
                Signature = sig,
                DisplayName = displayName,
                Name = node.Name,
                SourceTypeName = sourceTypeName,
                IsOverride = isOverride,
                Summary = node.Summary,
                Params = node.Params,
                Returns = node.Returns,
                NeedsInheritDoc = node.HasInheritDoc || (isOverride && string.IsNullOrEmpty(node.Summary))
            };

            list.Add(entry);
            map[sig] = entry;
        }

        private static string? ExtractDeclaringTypeId(string memberId)
        {
            if (memberId.Length < 3 || memberId[1] != ':') return null;
            if (memberId[0] is not ('F' or 'P' or 'M' or 'E')) return null;

            var parenIdx = memberId.IndexOf('(');
            var searchEnd = parenIdx >= 0 ? parenIdx - 1 : memberId.Length - 1;
            if (searchEnd < 2) return null;

            var dotIdx = memberId.LastIndexOf('.', searchEnd);
            return dotIdx > 2 ? memberId[2..dotIdx] : null;
        }

        private static ReflectionTypeInfo CollectReflectionInfo(Type type)
        {
            var overrideProps = new HashSet<string>(StringComparer.Ordinal);
            var overrideMethods = new HashSet<string>(StringComparer.Ordinal);
            var privateFields = new HashSet<string>(StringComparer.Ordinal);
            var privateProps = new HashSet<string>(StringComparer.Ordinal);
            var privateMethods = new HashSet<string>(StringComparer.Ordinal);
            var fields = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
            var properties = new Dictionary<string, PropertyInfo>(StringComparer.Ordinal);
            var methods = new Dictionary<string, MethodBase>(StringComparer.Ordinal);

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Instance | BindingFlags.Static |
                                       BindingFlags.DeclaredOnly;

            foreach (var f in type.GetFields(flags))
            {
                fields.TryAdd(f.Name, f);
                if (f.IsPrivate) privateFields.Add(f.Name);
            }

            foreach (var p in type.GetProperties(flags))
            {
                var sig = GetXmlPropertySignature(p);
                properties.TryAdd(sig, p);

                var gm = p.GetMethod;
                var sm = p.SetMethod;

                if ((gm is { IsVirtual: true } && (gm.Attributes & MethodAttributes.NewSlot) == 0) ||
                    (sm is { IsVirtual: true } && (sm.Attributes & MethodAttributes.NewSlot) == 0))
                {
                    overrideProps.Add(sig);
                }

                if ((gm?.IsPrivate ?? true) && (sm?.IsPrivate ?? true) && !p.Name.Contains('.'))
                {
                    privateProps.Add(sig);
                }
            }

            foreach (var c in type.GetConstructors(flags))
            {
                var sig = GetXmlMethodSignature(c);
                methods.TryAdd(sig, c);
                if (c.IsPrivate) privateMethods.Add(sig);
            }

            foreach (var m in type.GetMethods(flags))
            {
                var sig = GetXmlMethodSignature(m);
                methods.TryAdd(sig, m);

                if (m.IsVirtual && (m.Attributes & MethodAttributes.NewSlot) == 0)
                {
                    overrideMethods.Add(sig);
                }

                if (m.IsPrivate && !m.Name.Contains('.'))
                {
                    privateMethods.Add(sig);
                }
            }

            return new ReflectionTypeInfo
            {
                OverrideProps = overrideProps,
                OverrideMethods = overrideMethods,
                PrivateFields = privateFields,
                PrivateProps = privateProps,
                PrivateMethods = privateMethods,
                Fields = fields,
                Properties = properties,
                Methods = methods
            };
        }

        private static Type? ResolveTypeFromXmlId(string xmlTypeId)
        {
            if (string.IsNullOrWhiteSpace(xmlTypeId)) return null;

            if (ResolvedTypeCache.TryGetValue(xmlTypeId, out var cached))
                return cached;

            var resolved = Type.GetType(xmlTypeId);
            if (resolved == null)
            {
                var assemblies = AppDomain.CurrentDomain.GetAssemblies();
                foreach (var asm in assemblies)
                {
                    resolved = asm.GetType(xmlTypeId, throwOnError: false);
                    if (resolved != null) break;
                }

                // XML 嵌套类使用 '.' 分隔，CLR 使用 '+' 分隔；从右往左逐个将 '.' 替换为 '+' 尝试匹配
                if (resolved == null)
                {
                    var chars = xmlTypeId.ToCharArray();
                    for (int i = chars.Length - 1; i >= 0; i--)
                    {
                        if (chars[i] != '.') continue;
                        chars[i] = '+';
                        var candidate = new string(chars);
                        foreach (var asm in assemblies)
                        {
                            resolved = asm.GetType(candidate, throwOnError: false);
                            if (resolved != null) break;
                        }
                        if (resolved != null) break;
                    }
                }
            }

            if (resolved != null)
            {
                ResolvedTypeCache.TryAdd(xmlTypeId, resolved);
            }

            return resolved;
        }

        private static string? GetXmlMemberId(MemberInfo? member)
        {
            if (member == null) return null;

            if (member is Type t)
            {
                return t.IsGenericParameter ? null : "T:" + GetXmlTypeId(t);
            }

            var declaringType = member.DeclaringType;
            if (declaringType == null) return null;

            if (declaringType.IsGenericType && !declaringType.IsGenericTypeDefinition)
            {
                const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
                                           BindingFlags.Instance | BindingFlags.Static |
                                           BindingFlags.DeclaredOnly;
                var defType = declaringType.GetGenericTypeDefinition();
                var defMember = member is ConstructorInfo
                    ? defType.GetConstructors(flags).FirstOrDefault(c => c.MetadataToken == member.MetadataToken)
                    : defType.GetMember(member.Name, flags).FirstOrDefault(m => m.MetadataToken == member.MetadataToken);

                if (defMember != null)
                {
                    member = defMember;
                    declaringType = defType;
                }
            }

            var typeId = GetXmlTypeId(declaringType);

            return member switch
            {
                FieldInfo f => $"F:{typeId}.{f.Name}",
                EventInfo e => $"E:{typeId}.{e.Name.Replace('.', '#')}",
                PropertyInfo p => $"P:{typeId}.{GetXmlPropertySignature(p)}",
                ConstructorInfo c => $"M:{typeId}.{GetXmlMethodSignature(c)}",
                MethodInfo m => $"M:{typeId}.{GetXmlMethodSignature(m.IsGenericMethod && !m.IsGenericMethodDefinition ? m.GetGenericMethodDefinition() : m)}",
                _ => null
            };
        }

        private static string GetXmlTypeId(Type type)
        {
            var defType = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
            var fullName = defType.FullName ??
                           (string.IsNullOrEmpty(defType.Namespace) ? defType.Name : $"{defType.Namespace}.{defType.Name}");
            return fullName.Replace('+', '.');
        }

        private static string FormatFieldDisplay(FieldInfo field, NullabilityInfoContext nullabilityCtx)
        {
            var nullability = TryGetNullability(() => nullabilityCtx.Create(field));
            var typeName = FormatFriendlyTypeName(field.FieldType, nullability);
            return $"{typeName} {field.Name}";
        }

        private static string FormatPropertyDisplay(PropertyInfo prop, NullabilityInfoContext nullabilityCtx)
        {
            var nullability = TryGetNullability(() => nullabilityCtx.Create(prop));
            var typeName = FormatFriendlyTypeName(prop.PropertyType, nullability);
            var indexParams = prop.GetIndexParameters();
            if (indexParams.Length == 0)
            {
                return $"{typeName} {prop.Name}";
            }

            var args = string.Join(", ", indexParams.Select(p => FormatParameter(p, nullabilityCtx)));
            return $"{typeName} {prop.Name}[{args}]";
        }

        private static string FormatMethodDisplay(MethodBase method, NullabilityInfoContext nullabilityCtx)
        {
            var sb = new StringBuilder();

            if (method is MethodInfo mi)
            {
                if (mi.Name is not ("op_Implicit" or "op_Explicit"))
                {
                    var retNullability = TryGetNullability(() => nullabilityCtx.Create(mi.ReturnParameter));
                    sb.Append(FormatFriendlyTypeName(mi.ReturnType, retNullability)).Append(' ');
                }

                sb.Append(mi.Name);
                if (mi.IsGenericMethod)
                {
                    var genArgs = mi.GetGenericArguments().Select(a => FormatFriendlyTypeName(a));
                    sb.Append('<').Append(string.Join(", ", genArgs)).Append('>');
                }

                if (mi.Name is "op_Implicit" or "op_Explicit")
                {
                    var retNullability = TryGetNullability(() => nullabilityCtx.Create(mi.ReturnParameter));
                    sb.Append(" -> ").Append(FormatFriendlyTypeName(mi.ReturnType, retNullability));
                }
            }
            else if (method is ConstructorInfo ci)
            {
                sb.Append(ci.IsStatic ? $"static {T(LangKey.XmlDoc_Constructor)}" : T(LangKey.XmlDoc_Constructor));
            }
            else
            {
                sb.Append(method.Name);
            }

            var parameters = method.GetParameters();
            sb.Append('(');
            if (parameters.Length > 0)
            {
                sb.Append(string.Join(", ", parameters.Select(p => FormatParameter(p, nullabilityCtx))));
            }
            sb.Append(')');

            return sb.ToString();
        }

        private static string FormatParameter(ParameterInfo param, NullabilityInfoContext nullabilityCtx)
        {
            var modifier = param.IsOut ? "out "
                : param.IsIn ? "in "
                : param.ParameterType.IsByRef ? "ref "
                : param.IsDefined(typeof(ParamArrayAttribute), false) ? "params "
                : "";

            var nullability = TryGetNullability(() => nullabilityCtx.Create(param));
            var typeName = FormatFriendlyTypeName(param.ParameterType, nullability);
            return string.IsNullOrEmpty(param.Name)
                ? $"{modifier}{typeName}"
                : $"{modifier}{typeName} {param.Name}";
        }

        private static NullabilityInfo? TryGetNullability(Func<NullabilityInfo> factory)
        {
            try
            {
                return factory();
            }
            catch
            {
                return null;
            }
        }

        private static string FormatFriendlyTypeName(Type type, NullabilityInfo? nullability = null)
        {
            // ByRef 的 NullabilityInfoContext 已直接反映元素类型的可空性
            if (type.IsByRef)
                return FormatFriendlyTypeName(type.GetElementType()!, nullability);

            if (type.IsPointer)
                return FormatFriendlyTypeName(type.GetElementType()!) + "*";

            string baseResult;

            if (type.IsArray)
            {
                var rank = type.GetArrayRank();
                var elem = FormatFriendlyTypeName(type.GetElementType()!, nullability?.ElementType);
                baseResult = rank == 1 ? $"{elem}[]" : $"{elem}[{new string(',', rank - 1)}]";
            }
            else if (Nullable.GetUnderlyingType(type) is { } underlying)
            {
                var innerNullability = nullability?.GenericTypeArguments.Length > 0
                    ? nullability.GenericTypeArguments[0]
                    : null;
                return $"{FormatFriendlyTypeName(underlying, innerNullability)}?";
            }
            else if (TryGetBuiltInTypeAlias(type, out var alias))
            {
                baseResult = alias;
            }
            else if (!type.IsGenericType)
            {
                baseResult = type.Name;
            }
            else
            {
                var tickIdx = type.Name.IndexOf('`');
                if (tickIdx < 0 || !int.TryParse(type.Name[(tickIdx + 1)..], out var arity) || arity <= 0)
                {
                    baseResult = type.Name;
                }
                else
                {
                    var baseName = type.Name[..tickIdx];
                    var allArgs = type.GetGenericArguments();
                    var ownArgs = allArgs.Length >= arity ? allArgs[^arity..] : allArgs;

                    var nullArgs = nullability?.GenericTypeArguments;
                    var ownNullArgs = nullArgs != null && nullArgs.Length >= ownArgs.Length
                        ? nullArgs[^ownArgs.Length..]
                        : null;

                    var formattedArgs = new string[ownArgs.Length];
                    for (int i = 0; i < ownArgs.Length; i++)
                    {
                        formattedArgs[i] = FormatFriendlyTypeName(ownArgs[i], ownNullArgs?[i]);
                    }

                    baseResult = $"{baseName}<{string.Join(", ", formattedArgs)}>";
                }
            }

            if (!type.IsValueType && nullability?.ReadState == NullabilityState.Nullable)
            {
                return baseResult + "?";
            }

            return baseResult;
        }

        private static bool TryGetBuiltInTypeAlias(Type type, out string alias)
        {
            if (type == typeof(void)) { alias = "void"; return true; }
            if (type == typeof(bool)) { alias = "bool"; return true; }
            if (type == typeof(byte)) { alias = "byte"; return true; }
            if (type == typeof(sbyte)) { alias = "sbyte"; return true; }
            if (type == typeof(char)) { alias = "char"; return true; }
            if (type == typeof(decimal)) { alias = "decimal"; return true; }
            if (type == typeof(double)) { alias = "double"; return true; }
            if (type == typeof(float)) { alias = "float"; return true; }
            if (type == typeof(int)) { alias = "int"; return true; }
            if (type == typeof(uint)) { alias = "uint"; return true; }
            if (type == typeof(long)) { alias = "long"; return true; }
            if (type == typeof(ulong)) { alias = "ulong"; return true; }
            if (type == typeof(short)) { alias = "short"; return true; }
            if (type == typeof(ushort)) { alias = "ushort"; return true; }
            if (type == typeof(object)) { alias = "object"; return true; }
            if (type == typeof(string)) { alias = "string"; return true; }
            alias = "";
            return false;
        }

        private static string ResolveGenericParameters(string signature, Type type)
        {
            if (!type.IsGenericType) return signature;
            var genericArgs = type.GetGenericArguments();
            return GenericParamRegex.Replace(signature, m =>
            {
                if (int.TryParse(m.Groups[1].Value, out var idx) && idx >= 0 && idx < genericArgs.Length)
                {
                    return GetXmlParameterTypeName(genericArgs[idx]);
                }
                return m.Value;
            });
        }

        private static string GetXmlPropertySignature(PropertyInfo prop)
        {
            var propName = prop.Name.Replace('.', '#');
            var indexParams = prop.GetIndexParameters();
            return indexParams.Length == 0
                ? propName
                : $"{propName}({string.Join(",", indexParams.Select(p => GetXmlParameterTypeName(p.ParameterType)))})";
        }

        private static string GetXmlMethodSignature(MethodBase method)
        {
            var sb = new StringBuilder(method.Name.Replace('.', '#'));
            if (method.IsGenericMethodDefinition)
            {
                sb.Append("``").Append(method.GetGenericArguments().Length);
            }

            var parameters = method.GetParameters();
            if (parameters.Length > 0)
            {
                sb.Append('(');
                sb.Append(string.Join(",", parameters.Select(p => GetXmlParameterTypeName(p.ParameterType))));
                sb.Append(')');
            }

            if (method is MethodInfo mi && mi.Name is "op_Implicit" or "op_Explicit")
            {
                sb.Append('~').Append(GetXmlParameterTypeName(mi.ReturnType));
            }

            return sb.ToString();
        }

        private static string GetXmlParameterTypeName(Type type)
        {
            if (type.IsByRef) return GetXmlParameterTypeName(type.GetElementType()!) + "@";
            if (type.IsPointer) return GetXmlParameterTypeName(type.GetElementType()!) + "*";
            if (type.IsArray)
            {
                var rank = type.GetArrayRank();
                var elem = GetXmlParameterTypeName(type.GetElementType()!);
                return rank == 1 ? $"{elem}[]" : $"{elem}[{string.Join(",", Enumerable.Repeat("0:", rank))}]";
            }
            if (type.IsGenericParameter)
            {
                return type.DeclaringMethod != null
                    ? $"``{type.GenericParameterPosition}"
                    : $"`{type.GenericParameterPosition}";
            }

            var parts = new Stack<Type>();
            for (var t = type; t != null; t = t.DeclaringType)
            {
                parts.Push(t);
            }

            var allArgs = type.IsGenericType ? type.GetGenericArguments() : [];
            var argIdx = 0;
            var sb = new StringBuilder();
            var ns = parts.Peek().Namespace;
            if (!string.IsNullOrEmpty(ns))
            {
                sb.Append(ns).Append('.');
            }

            var first = true;
            while (parts.Count > 0)
            {
                if (!first) sb.Append('.');
                first = false;

                var part = parts.Pop();
                var name = part.Name;
                var tickIdx = name.IndexOf('`');
                if (tickIdx >= 0 && int.TryParse(name[(tickIdx + 1)..], out var arity))
                {
                    sb.Append(name, 0, tickIdx).Append('{');
                    for (int i = 0; i < arity; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append(argIdx < allArgs.Length ? GetXmlParameterTypeName(allArgs[argIdx++]) : "?");
                    }
                    sb.Append('}');
                }
                else
                {
                    sb.Append(name);
                }
            }

            return sb.ToString();
        }

        #endregion

        #region 格式化输出与文本提取

        private static string FormatTypeAndMembers(XmlMemberDoc typeMember)
        {
            typeMember = ResolveInheritCref(typeMember);
            var rawTypeName = typeMember.MemberId[2..];
            var resolvedType = ResolveTypeFromXmlId(rawTypeName);
            var reflectionInfo = resolvedType != null ? CollectReflectionInfo(resolvedType) : null;
            var nullabilityCtx = new NullabilityInfoContext();

            var displayClassName = resolvedType != null
                ? FormatFriendlyTypeName(resolvedType)
                : rawTypeName.Split('.').Last();
            var prefixLen = rawTypeName.Length + 3;

            var sb = new StringBuilder();
            sb.AppendLine($"========== [{T(LangKey.XmlDoc_Class)}] {displayClassName} ({rawTypeName}) ==========");

            if (!string.IsNullOrEmpty(typeMember.Name))
            {
                sb.AppendLine($"{T(LangKey.XmlDoc_Name)}: {typeMember.Name}");
            }

            sb.AppendLine($"{T(LangKey.XmlDoc_Summary)}: {(string.IsNullOrEmpty(typeMember.Summary) ? T(LangKey.XmlDoc_NoSummary) : typeMember.Summary)}");

            if (!string.IsNullOrEmpty(typeMember.Remarks))
            {
                sb.AppendLine($"{T(LangKey.XmlDoc_Remarks)}: {typeMember.Remarks}");
            }

            _typeMembers.TryGetValue(rawTypeName, out var childMembers);
            childMembers ??= [];

            var fields = childMembers.Where(m => m.MemberId.StartsWith("F:", StringComparison.Ordinal)).ToList();
            if (fields.Count > 0)
            {
                sb.AppendLine($"\n[{T(LangKey.XmlDoc_Field)}]:");
                foreach (var rawField in fields)
                {
                    var f = ResolveInheritCref(rawField);
                    var sig = f.MemberId[prefixLen..];
                    var display = reflectionInfo != null && reflectionInfo.Fields.TryGetValue(sig, out var fieldInfo)
                        ? FormatFieldDisplay(fieldInfo, nullabilityCtx)
                        : sig;
                    var nameTag = !string.IsNullOrEmpty(f.Name) ? $" ({f.Name})" : "";
                    sb.AppendLine($"  • {display}{nameTag}: {(string.IsNullOrEmpty(f.Summary) ? T(LangKey.XmlDoc_None) : f.Summary)}");
                }
            }

            var props = childMembers.Where(m => m.MemberId.StartsWith("P:", StringComparison.Ordinal)).ToList();
            if (props.Count > 0)
            {
                sb.AppendLine($"\n[{T(LangKey.XmlDoc_Property)}]:");
                foreach (var rawProp in props)
                {
                    var p = ResolveInheritCref(rawProp);
                    var sig = p.MemberId[prefixLen..];
                    var display = reflectionInfo != null && reflectionInfo.Properties.TryGetValue(sig, out var propInfo)
                        ? FormatPropertyDisplay(propInfo, nullabilityCtx)
                        : sig;
                    var nameTag = !string.IsNullOrEmpty(p.Name) ? $" ({p.Name})" : "";
                    sb.AppendLine($"  • {display}{nameTag}: {(string.IsNullOrEmpty(p.Summary) ? T(LangKey.XmlDoc_None) : p.Summary)}");
                }
            }

            var methods = childMembers.Where(m => m.MemberId.StartsWith("M:", StringComparison.Ordinal)).ToList();
            if (methods.Count > 0)
            {
                sb.AppendLine($"\n[{T(LangKey.XmlDoc_Method)}]:");
                foreach (var rawMethod in methods)
                {
                    var m = ResolveInheritCref(rawMethod);
                    var sig = m.MemberId[prefixLen..];
                    MethodBase? methodBase = null;
                    reflectionInfo?.Methods.TryGetValue(sig, out methodBase);
                    FormatMethod(sb, m, rawTypeName + ".", methodBase, nullabilityCtx);
                }
            }

            return sb.ToString().TrimEnd();
        }

        private static void FormatMethod(
            StringBuilder sb,
            XmlMemberDoc methodNode,
            string? classPrefix = null,
            MethodBase? methodBase = null,
            NullabilityInfoContext? nullabilityCtx = null)
        {
            string displayName;
            if (methodBase != null && nullabilityCtx != null)
            {
                var sigDisplay = FormatMethodDisplay(methodBase, nullabilityCtx);
                if (string.IsNullOrEmpty(classPrefix) && methodBase.DeclaringType != null)
                {
                    displayName = $"{FormatFriendlyTypeName(methodBase.DeclaringType)}.{sigDisplay}";
                }
                else
                {
                    displayName = sigDisplay;
                }
            }
            else
            {
                var fullName = methodNode.MemberId[2..];
                var rawDisplay = !string.IsNullOrEmpty(classPrefix) && fullName.StartsWith(classPrefix, StringComparison.Ordinal)
                    ? fullName[classPrefix.Length..]
                    : fullName;
                displayName = FormatMethodDisplayName(rawDisplay);
            }

            var nameTag = !string.IsNullOrEmpty(methodNode.Name) ? $" ({methodNode.Name})" : "";

            sb.AppendLine($"  ▶ {displayName}{nameTag}");
            if (!string.IsNullOrEmpty(methodNode.Summary))
            {
                sb.AppendLine($"     {T(LangKey.XmlDoc_Summary)}: {methodNode.Summary}");
            }

            foreach (var (paramName, paramDesc) in methodNode.Params)
            {
                sb.AppendLine($"     - {T(LangKey.XmlDoc_Param)} {paramName}: {(string.IsNullOrEmpty(paramDesc) ? T(LangKey.XmlDoc_NoDesc) : paramDesc)}");
            }

            if (!string.IsNullOrEmpty(methodNode.Returns))
            {
                sb.AppendLine($"     - {T(LangKey.XmlDoc_Returns)}: {methodNode.Returns}");
            }
        }

        private static void FormatSingleMember(
            StringBuilder sb,
            XmlMemberDoc member,
            Dictionary<string, ReflectionTypeInfo?> reflectionCache,
            NullabilityInfoContext nullabilityCtx)
        {
            var rawName = member.MemberId;
            if (rawName.Length < 2) return;

            var tag = rawName[0];
            var nameTag = !string.IsNullOrEmpty(member.Name) ? $" ({member.Name})" : "";

            ReflectionTypeInfo? reflectionInfo = null;
            string? sig = null;
            var declaringTypeId = ExtractDeclaringTypeId(rawName);
            if (declaringTypeId != null)
            {
                if (!reflectionCache.TryGetValue(declaringTypeId, out reflectionInfo))
                {
                    var resolvedType = ResolveTypeFromXmlId(declaringTypeId);
                    reflectionInfo = resolvedType != null ? CollectReflectionInfo(resolvedType) : null;
                    reflectionCache[declaringTypeId] = reflectionInfo;
                }

                var prefixLen = declaringTypeId.Length + 3;
                if (rawName.Length > prefixLen)
                {
                    sig = rawName[prefixLen..];
                }
            }

            switch (tag)
            {
                case 'M':
                    MethodBase? methodBase = null;
                    if (reflectionInfo != null && sig != null)
                    {
                        reflectionInfo.Methods.TryGetValue(sig, out methodBase);
                    }
                    FormatMethod(sb, member, null, methodBase, nullabilityCtx);
                    break;

                case 'P':
                    var propKind = T(LangKey.XmlDoc_Property);
                    var propName = rawName[2..];
                    if (reflectionInfo != null && sig != null && reflectionInfo.Properties.TryGetValue(sig, out var propInfo))
                    {
                        var owner = propInfo.DeclaringType != null ? $"{FormatFriendlyTypeName(propInfo.DeclaringType)}." : "";
                        var propDisplay = FormatPropertyDisplay(propInfo, nullabilityCtx);
                        var typeSepIdx = propDisplay.IndexOf(' ');
                        propName = typeSepIdx > 0
                            ? $"{propDisplay[..typeSepIdx]} {owner}{propDisplay[(typeSepIdx + 1)..]}"
                            : $"{owner}{propDisplay}";
                    }
                    sb.AppendLine($"  • [{propKind}] {propName}{nameTag}: {(string.IsNullOrEmpty(member.Summary) ? T(LangKey.XmlDoc_None) : member.Summary)}");
                    break;

                case 'F':
                    var fieldKind = T(LangKey.XmlDoc_Field);
                    var fieldName = rawName[2..];
                    if (reflectionInfo != null && sig != null && reflectionInfo.Fields.TryGetValue(sig, out var fieldInfo))
                    {
                        var owner = fieldInfo.DeclaringType != null ? $"{FormatFriendlyTypeName(fieldInfo.DeclaringType)}." : "";
                        var fieldDisplay = FormatFieldDisplay(fieldInfo, nullabilityCtx);
                        var typeSepIdx = fieldDisplay.IndexOf(' ');
                        fieldName = typeSepIdx > 0
                            ? $"{fieldDisplay[..typeSepIdx]} {owner}{fieldDisplay[(typeSepIdx + 1)..]}"
                            : $"{owner}{fieldDisplay}";
                    }
                    sb.AppendLine($"  • [{fieldKind}] {fieldName}{nameTag}: {(string.IsNullOrEmpty(member.Summary) ? T(LangKey.XmlDoc_None) : member.Summary)}");
                    break;

                default:
                    sb.AppendLine($"  • {rawName}{nameTag}: {member.Summary}");
                    break;
            }
        }

        private static string ExtractElementText(XElement? element)
        {
            if (element == null) return string.Empty;
            var sb = new StringBuilder();
            AppendNodeText(element, sb);
            return CleanText(sb.ToString());
        }

        private static void AppendNodeText(XElement element, StringBuilder sb)
        {
            foreach (var node in element.Nodes())
            {
                switch (node)
                {
                    case XText text:
                        sb.Append(text.Value);
                        break;
                    case XElement child:
                        if (child.Name.LocalName is "see" or "seealso")
                        {
                            if (!string.IsNullOrWhiteSpace(child.Value))
                            {
                                sb.Append(child.Value);
                            }
                            else
                            {
                                var cref = child.Attribute("cref")?.Value;
                                if (!string.IsNullOrEmpty(cref))
                                {
                                    sb.Append(FormatCrefShortName(cref));
                                }
                                else
                                {
                                    var langword = child.Attribute("langword")?.Value;
                                    if (!string.IsNullOrEmpty(langword))
                                        sb.Append(langword);
                                }
                            }
                        }
                        else if (child.Name.LocalName is "paramref" or "typeparamref")
                        {
                            var refName = child.Attribute("name")?.Value;
                            sb.Append(!string.IsNullOrEmpty(refName) ? refName : child.Value);
                        }
                        else
                        {
                            AppendNodeText(child, sb);
                        }
                        break;
                }
            }
        }

        private static string FormatCrefShortName(string cref)
        {
            var body = cref.Length > 2 && cref[1] == ':' ? cref[2..] : cref;
            var parenIdx = body.IndexOf('(');
            var namePart = parenIdx >= 0 ? body[..parenIdx] : body;
            var dotIdx = namePart.LastIndexOf('.');
            return dotIdx >= 0 ? namePart[(dotIdx + 1)..] : namePart;
        }

        private static string CleanText(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                            .Select(l => l.Trim())
                            .Where(l => !string.IsNullOrEmpty(l));
            return string.Join(" ", lines);
        }

        #endregion
    }
}
