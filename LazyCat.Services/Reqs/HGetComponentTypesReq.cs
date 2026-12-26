using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Graphic;

namespace LazyCat.Services.Reqs
{
    internal class HGetResourceTypesReq : BaseReqHandler<GetResourceTypesReq, GetResourceTypesRes>
    {
        protected override GetResourceTypesRes OnHandle(GetResourceTypesReq req)
        {
            var list = new List<string>();

            foreach (Type type in TypeMapper.GetResourceTypes())
            {
                if (type.IsAbstract) continue;

                if (type.HaveAttribute<HideInEditorAttribute>()) continue;

                list.Add(TypeMapper.Map(type));
            }

            return new GetResourceTypesRes
            {
                types = list.ToArray()
            };
        }
    }

    internal class HGetComponentTypesReq : BaseReqHandler<GetComponentTypesReq, GetComponentTypesRes>
    {
        static readonly Type[] Kinds = [typeof(Script)];

        protected override GetComponentTypesRes OnHandle(GetComponentTypesReq req)
        {
            // 分 2 种：0 脚本(Script)、1 其他；-1 全部
            if (req.kind < -1 || req.kind > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(req.kind), $"Invalid component kind: {req.kind}");
            }

            Type scriptType = Kinds[0];
            var list = new List<TypeItemDto>();

            foreach (Type type in TypeMapper.GetComponentTypes().Select(t => t.type))
            {
                if (type.IsAbstract) continue;

                if (type.HaveAttribute<HideInEditorAttribute>()) continue;

                bool isScript = type.IsAssignableTo(scriptType);
                int itemKind = isScript ? 0 : 1;

                if (req.kind != -1 && itemKind != req.kind) continue;

                list.Add(new TypeItemDto
                {
                    name = TypeMapper.Map(type),
                    kind = itemKind
                });
            }

            return new GetComponentTypesRes
            {
                types = list.ToArray()
            };
        }
    }

    internal class HGetShaderTypesReq : BaseReqHandler<GetShaderTypesReq, GetShaderTypesRes>
    {
        static readonly Type[] Kinds =
        [
            typeof(RenderShaderScript),
            typeof(UIShaderScript),
            typeof(FullScreenShaderScript),
            typeof(ComputeShaderScript)
        ];

        protected override GetShaderTypesRes OnHandle(GetShaderTypesReq req)
        {
            if (req.kind < -1 || req.kind >= Kinds.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(req.kind), $"Invalid shader kind: {req.kind}");
            }

            Type filterKind = req.kind >= 0 ? Kinds[req.kind] : null;
            var list = new List<TypeItemDto>();

            foreach (Type type in TypeMapper.GetShaderTypes().Select(t => t.type))
            {
                if (type.IsAbstract) continue;

                if (type.HaveAttribute<HideInEditorAttribute>()) continue;

                if (filterKind != null && type.IsAssignableTo(filterKind) == false) continue;

                int itemKind = -1;
                for (int i = 0; i < Kinds.Length; i++)
                {
                    if (type.IsAssignableTo(Kinds[i]))
                    {
                        itemKind = i;
                        break;
                    }
                }

                list.Add(new TypeItemDto
                {
                    name = TypeMapper.Map(type),
                    kind = itemKind
                });
            }

            return new GetShaderTypesRes
            {
                types = list.ToArray()
            };
        }
    }
}