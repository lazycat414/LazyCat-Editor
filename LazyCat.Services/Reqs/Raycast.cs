using LazyCat.Core;
using LazyCat.Core.Event;
using System.Numerics;

namespace LazyCat.Services.Reqs
{

    internal class HRaycastReq : BaseReqHandler<RaycastReq, RaycastRes>
    {
        protected override RaycastRes OnHandle(RaycastReq req)
        {
            var hitNodes = EditorViewportService.Raycast(req.scene_id, req.uv);

            if (hitNodes == null || hitNodes.Length == 0)
            {
                ILogger.GlobalLogger.Debug("No target hit at the given UV coordinate.");
            }

            return new RaycastRes
            {
                node_ids = hitNodes ?? [],
            };
        }
    }
}
