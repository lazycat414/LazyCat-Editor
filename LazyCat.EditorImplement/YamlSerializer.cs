using LazyCat.Base;
using LazyCat.Core;
using System.Globalization;
using System.Reflection;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.TypeInspectors;

namespace LazyCat.EditorImplement
{

    public interface IYamlSerializer
    {
        object DeSerialize(string str, Type type);

        string Serialize(object obj);

        public static readonly IYamlSerializer Instance = DI.Resolve<IYamlSerializer>();
    }

    internal class YamlSerializer : IYamlSerializer
    {
        readonly YamlDotNet.Serialization.ISerializer s;

        readonly YamlDotNet.Serialization.IDeserializer d;

        public static readonly YamlSerializer Instance = new();

        public YamlSerializer()
        {
            s = new SerializerBuilder()
                .DisableAliases()
                .WithTypeConverter(new Mat4Converter())
                .WithTypeInspector(inner => new OnlyFieldsTypeInspector())
                .Build();

            d = new DeserializerBuilder()
               .WithTypeConverter(new Mat4Converter()) // 注入自定义转换器
               .WithTypeInspector(inner => new OnlyFieldsTypeInspector())
               .Build();
        }

        public object DeSerialize(string str, Type type)
        {
            return d.Deserialize(str, type);
        }

        public T DeSerialize<T>(string str)
        {
            return d.Deserialize<T>(str);
        }

        public string Serialize(object obj)
        {
            return s.Serialize(obj);
        }
    }



    internal class Mat4Converter : IYamlTypeConverter
    {
        // 告诉 YamlDotNet 这个转换器负责处理 mat4 类型
        public bool Accepts(Type type) => type == typeof(mat4);

        public object? ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
        {
            parser.Consume<SequenceStart>();

            // 使用 stackalloc 优化，避免堆分配（与你的 JSON 参考一致）
            Span<float> v = stackalloc float[16];
            int i = 0;

            // 循环读取直到数组结束 ] 或满 16 个
            while (!parser.Accept<SequenceEnd>() && i < 16)
            {
                var scalar = parser.Consume<Scalar>();
                if (float.TryParse(scalar.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
                {
                    v[i++] = val;
                }
            }

            // 确保消耗掉结束符 ]
            parser.Consume<SequenceEnd>();

            // 按照你的构造逻辑还原 mat4 (列主序)
            return new mat4(
                new vec4(v[0], v[1], v[2], v[3]),    // col0
                new vec4(v[4], v[5], v[6], v[7]),    // col1
                new vec4(v[8], v[9], v[10], v[11]),  // col2
                new vec4(v[12], v[13], v[14], v[15]) // col3
            );
        }

        public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer)
        {
            var mat = (mat4)value;

            // 开启流式序列模式 [x, y, z...]
            emitter.Emit(new SequenceStart(null, null, false, SequenceStyle.Flow));

            // 严格按照列主序：c 是列索引 (0-3)
            for (int c = 0; c < 4; c++)
            {
                // 获取当前列向量 (假设你的 mat4[int] 返回 vec4)
                var col = mat[c];

                // 依次写入该列的 x, y, z, w
                emitter.Emit(new Scalar(col.x.ToString("G9", CultureInfo.InvariantCulture)));
                emitter.Emit(new Scalar(col.y.ToString("G9", CultureInfo.InvariantCulture)));
                emitter.Emit(new Scalar(col.z.ToString("G9", CultureInfo.InvariantCulture)));
                emitter.Emit(new Scalar(col.w.ToString("G9", CultureInfo.InvariantCulture)));
            }

            emitter.Emit(new SequenceEnd());
        }
    }

    internal class OnlyFieldsTypeInspector : TypeInspectorSkeleton
    {
        public override string GetEnumName(Type enumType, string name) => name;
        public override string GetEnumValue(object enumValue) => enumValue.ToString() ?? "";

        public override IEnumerable<IPropertyDescriptor> GetProperties(Type type, object container)
        {
            // 只获取公开的实例字段
            return type.GetFields(BindingFlags.Public | BindingFlags.Instance)
                       .Select(f => new FieldPropertyDescriptor(f));
        }

        public override bool HasParseMethod(Type type) => false;

        public override object? Parse(string value, Type expectedType) => null;
    }

    // 2. 字段描述符：实现最新的 IPropertyDescriptor 接口
    internal class FieldPropertyDescriptor : IPropertyDescriptor
    {
        private readonly FieldInfo _fieldInfo;

        public FieldPropertyDescriptor(FieldInfo fieldInfo)
        {
            _fieldInfo = fieldInfo;
            ScalarStyle = ScalarStyle.Any;
        }

        public string Name => _fieldInfo.Name;
        public Type Type => _fieldInfo.FieldType;
        public Type TypeOverride { get; set; }
        public int Order { get; set; }
        public ScalarStyle ScalarStyle { get; set; }
        public bool CanWrite => true;

        // --- 以下是新版本 YamlDotNet 必须实现的接口成员 ---
        public bool Required => false;
        public bool AllowEmpty => true;

        public bool AllowNulls => !Type.IsValueType || Nullable.GetUnderlyingType(Type) != null;

        // 【修复点】获取字段上可能存在的转换器特性，如果没有就返回 null
        public Type? ConverterType => _fieldInfo.GetCustomAttribute<YamlConverterAttribute>()?.ConverterType;

        public T GetCustomAttribute<T>() where T : Attribute => _fieldInfo.GetCustomAttribute<T>();

        public IObjectDescriptor Read(object target)
        {
            var value = _fieldInfo.GetValue(target);
            return new ObjectDescriptor(value, value?.GetType() ?? Type, Type);
        }

        public void Write(object target, object value)
        {
            _fieldInfo.SetValue(target, value);
        }
    }
}
