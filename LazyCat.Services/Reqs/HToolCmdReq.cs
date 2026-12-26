using LazyCat.Core;
using LazyCat.Core.Tool;

namespace LazyCat.Services.Reqs
{

    internal class HToolCmdReq : BaseReqHandler<ToolCmdReq, ToolCmdRes>
    {
        protected override ToolCmdRes OnHandle(ToolCmdReq req)
        {
            if (req.mode == 0)
            {
                return new ToolCmdRes
                {
                    types = TypeMapper.GetToolTypes().Select(TypeMapper.Map).ToArray()
                };
            }
            else if (req.mode == 1)
            {
                var type = TypeMapper.Map(req.type);

                if (type == null) return Fail("type not found");

                if (!type.IsAssignableTo(typeof(ToolModel)))
                {
                    return Fail("not toolmodel type");
                }

                var model = Activator.CreateInstance(type);

                return new ToolCmdRes
                {
                    model = model,
                    actions = REM.ExtractFlattenedProps(model, 2).Select(t => t.path).ToArray()
                };
            }
            else if (req.mode == 2)
            {
                var type = TypeMapper.Map(req.type);

                if (type == null) return Fail("type not found");

                if (!type.IsAssignableTo(typeof(ToolModel)))
                {
                    return Fail("not toolmodel type");
                }


                var model = CEM.DeSerialize(req.model_json, type) as ToolModel;

                model.GetScene = REM.GetScene;
                model.ActiveScene = req.scene_id == LCID.Zero ? SceneManager.Instance.ActiveScene : SceneService.GetScene(req.scene_id, true);

                if (!string.IsNullOrEmpty(req.action))
                {
                    CEM.SetValue(model, req.action, new WeaktypeObject().SetValue("", TypeMapper.@string));
                }

                return Success();
            }

            return Fail(REM.UnsupportedMode(req.mode));
        }
    }
}
