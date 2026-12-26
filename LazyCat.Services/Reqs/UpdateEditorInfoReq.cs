using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using System.Xml.Linq;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public partial class UpdateEditorInfoReq : BaseReq
    {
        public EditorMoveData mouseData;
        public LCID scene_id;
    }



    internal class HUpdateTransformReq : BaseReqHandler<UpdateEditorInfoReq>
    {
        protected override BaseRes OnHandle(UpdateEditorInfoReq req)
        {
            EditorViewportService.UpdateInputState(req.scene_id, req.mouseData);
            return Success();
        }
    }

    internal class HSetEditorCameraReq : BaseReqHandler<SetEditorCameraReq>
    {
        protected override BaseRes OnHandle(SetEditorCameraReq req)
        {
            if (req.scene_id == LCID.Zero)
            {
                req.scene_id = Scene.ActiveScene?.SceneID ?? LCID.Zero;
            }

            var ed = new EditorMoveData
            {
                mode = req.mode,
                roat = req.rot,
                //必须, 自己看逻辑, 是内部约定
                modifier = LModifierKeys.Control,
                move = req.pos
            };

            EngineShared.EventBus.Publish(new EditorDataEvent
            {
                move_data = ed,
                scene_id = req.scene_id
            });

            return Success();
        }
    }
}
