using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.Tool;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public class ToolReq : BaseReq
    {

        /// <summary>
        /// 0 set value 1 close
        /// </summary>
        public byte mode;

        public OpenToolNote note;

        public EPData changed_item;

        public Guid tool_id;

        public override bool WorkonPlayMode => false;
    }

    internal class HTool : BaseReqHandler<ToolReq>
    {
        protected override BaseRes OnHandle(ToolReq req)
        {
            if (req.mode == 0)
            {
                var type = TypeMapper.Map(req.note.model_type);

                if (type == null) return Fail("type not found");

                var model = Activator.CreateInstance(type) as ToolModel;

                model.ToolID = req.tool_id;
                model.OnDeSerialize(req.note.Properties);

                model.GetScene = REM.GetScene;
                model.ActiveScene = SceneManager.Instance.ActiveScene;

                CEM.SetValue(model, req.changed_item);

                return Success();
            }
            else if (req.mode == 1)
            {
                var type = TypeMapper.Map(req.note.model_type);

                if (type == null) return Fail("type not found");

                var model = Activator.CreateInstance(type) as ToolModel;

                model.ToolID = req.tool_id;
                model.OnDeSerialize(req.note.Properties);

                model.GetScene = REM.GetScene;
                model.ActiveScene = SceneManager.Instance.ActiveScene;

                model.OnToolClose();

                return Success();
            }

            return Fail(REM.UnsupportedMode(req.mode));
        }
    }
}
