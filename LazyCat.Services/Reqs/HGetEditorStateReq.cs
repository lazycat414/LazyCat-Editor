using LazyCat.Core;
using LazyCat.Core.Net;

namespace LazyCat.Services.Reqs
{
    internal class HGetEditorStateReq : BaseReqHandler<GetEditorStateReq, GetEditorStateRes>
    {
        protected override GetEditorStateRes OnHandle(GetEditorStateReq req)
        {
            return new GetEditorStateRes
            {
                is_playing = EngineShared.RunningMode == RunningMode.DevPlay,
                active_scene_id = SceneManager.Instance.ActiveScene?.SceneID ?? LCID.Zero,
                selected_node_ids = EngineShared.editor_state.selected_node_ids?.ToArray() ?? []
            };
        }
    }
}
