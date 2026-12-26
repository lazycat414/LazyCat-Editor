using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using LazyCat.Core.Settings;
using LazyCat.Graphic;

namespace LazyCat.Services
{
    internal static class ResourceCreationService
    {
        /// <summary>
        /// 创建资源（自动根据类型分流为 场景 / 脚本 / Shader / 基础资产）
        /// </summary>
        /// <param name="typeName">类型名称（通过 TypeMaper 映射）</param>
        /// <param name="path">目标资源相对路径</param>
        /// <returns>资产资源 RID（代码类文件无资产 RID，返回 0）</returns>
        public static LCID CreateResource(string typeName, ResPath path)
        {
            if (EngineShared.RunningMode != RunningMode.Editor)
            {
                throw new InvalidOperationException("Resource creation only works in RunningMode.Edit");
            }

            var type = TypeMapper.Map(typeName);
            if (type == null)
            {
                throw new InvalidOperationException($"Type '{typeName}' not found in TypeMaper.");
            }

            // 1. 创建场景资源 (Scene)
            if (typeName == TypeMapper.Map<Scene>())
            {
                return CreateDefaultScene(path);
            }

            // 2. 创建普通脚本代码 (Script)
            if (typeName == TypeMapper.Map<Script>())
            {
                CreateScriptFile(path);
                return LCID.Zero;
            }

            // 3. 创建各类着色器代码 (ShaderScript)
            if (typeof(ShaderScript).IsAssignableFrom(type))
            {
                CreateShaderScriptFile(typeName, path);
                return LCID.Zero;
            }

            // 4. 创建通用资产资源 (Resource 继承类)
            if (typeof(Resource).IsAssignableFrom(type))
            {
                return CreateGenericAsset(type, path);
            }

            throw new InvalidOperationException($"Unsupported resource creation type: {typeName}");
        }

        #region 私有内部创建逻辑

        private static LCID CreateDefaultScene(ResPath path)
        {
            var sceneName = path.GetNameWithoutExtension();
            var scene = CEM.CreateDefaultScene(sceneName);

            // 读取默认重力配置
            scene.Gravity = MDB.Instance.Settings.Get<SceneSetting>().DefaultGravity;

            IAssetManager.Instance.SaveRes(scene, path);
            CmdCenter.Instance.Add(new NewResNote { rid = scene.ResID });

            return scene.ResID;
        }

        private static void CreateScriptFile(ResPath path)
        {
            var name = path.GetNameWithoutExtension();
            var code = GenerateScriptTemplate(name);
            EnsureDirectory(path.fp);
            File.WriteAllText(path.fp, code);
        }

        private static void CreateShaderScriptFile(string typeName, ResPath path)
        {
            var name = path.GetNameWithoutExtension();
            string code;

            if (typeName == TypeMapper.Map<UIShaderScript>())
            {
                code = GenerateUIShaderTemplate(name);
            }
            else if (typeName == TypeMapper.Map<RenderShaderScript>())
            {
                code = GenerateRenderShaderTemplate(name);
            }
            else if (typeName == TypeMapper.Map<ComputeShaderScript>())
            {
                code = GenerateComputeShaderTemplate(name);
            }
            else
            {
                code = GenerateFullScreenShaderTemplate(name);
            }

            EnsureDirectory(path.fp);
            File.WriteAllText(path.fp, code);
        }

        private static LCID CreateGenericAsset(Type type, ResPath path)
        {
            var resource = CEM.CreateResource(type);
            IAssetManager.Instance.SaveRes(resource, path);
            CmdCenter.Instance.Add(new NewResNote { rid = resource.ResID });

            return resource.ResID;
        }

        private static void EnsureDirectory(string filePath)
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        #endregion

        #region 模板代码生成器 (Templates)

        public static string GenerateScriptTemplate(string name) =>
$@"using LazyCat.Base;
using LazyCat.Core;

namespace {EngineShared.Project.name};

[AutoSerialize]
public partial class {name} : Script
{{
    public {name}()
    {{

    }}  
     
    public override void OnRender()
    {{
            
    }}

    public override void OnUpdate()
    {{
            
    }}
}}";

        public static string GenerateUIShaderTemplate(string name) =>
$@"using LazyCat.Base;
using LazyCat.Core.Graphic.Shader;
using LazyCat.Graphic;

namespace {EngineShared.Project.name};

[GLSLGen]
public partial class {name} : UIShaderScript
{{
    // example 
    [uniform] public vec4 COLOR;

    protected override void frag_main(out vec4 FRAG_COLOR)
    {{
        FRAG_COLOR = COLOR;
    }}
}}";

        public static string GenerateRenderShaderTemplate(string name) =>
$@"using LazyCat.Base;
using LazyCat.Core.Graphic.Shader;
using LazyCat.Graphic;

namespace {EngineShared.Project.name};

[GLSLGen]
public partial class {name} : DefaultShader
{{
    // example  
    [ColorEP][uniform] public vec4 COLOR = vec4(1);

    [shaderfunction]
    protected override vec4 FragColor(FragData fragData)
    {{
        return COLOR;
    }}
}}";

        public static string GenerateComputeShaderTemplate(string name) =>
$@"using LazyCat.Base;
using LazyCat.Core.Graphic.Shader;
using LazyCat.Graphic;

namespace {EngineShared.Project.name};

[GLSLGen]
public partial class {name} : ComputeShaderScript
{{ 
    // example 
    [ssbo] public float[] DATA;

    [localsize(256, 1, 1)]
    protected override void comp_main()
    {{
        uint i = gl_GlobalInvocationID.x;
        int len = DATA.length();

        if (i < len)
        {{
            DATA[i] = DATA[i] + 1f;
        }}
    }}
}}";

        public static string GenerateFullScreenShaderTemplate(string name) =>
$@"using LazyCat.Base;
using LazyCat.Core.Graphic.Shader;
using LazyCat.Graphic;

namespace {EngineShared.Project.name};

[GLSLGen]
public partial class {name} : FullScreenShaderScript
{{
    // example 
    protected override void frag_main(out vec4 FRAG_COLOR)
    {{
        float d = GetLinearDepth01(UV);
        FRAG_COLOR = vec4(vec3(d), 1);
    }}
}}";

        #endregion
    }

}
