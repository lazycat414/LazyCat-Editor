using LazyCat.Core;

namespace LazyCat.Services.Reqs
{  


    internal class HGetOpenedSceneReq : BaseReqHandler<GetOpenedSceneReq, GetOpenedSceneRes>
    {
        protected override GetOpenedSceneRes OnHandle(GetOpenedSceneReq req)
        {
            var scenes = SceneManager.Instance.Opened.Select(t => new SceneBasicInfo { AnyChanged = t.AnyChanged, name = t.Name, scene_id = t.SceneID });

            return new GetOpenedSceneRes
            {
               active_scene_id = SceneService.GetActiveScene()?.SceneID ?? LCID.Zero,
               scenes = scenes.ToArray()
            };
        }
    }
}
