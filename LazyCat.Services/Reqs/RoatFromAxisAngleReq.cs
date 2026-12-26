using LazyCat.Core;

namespace LazyCat.Services.Reqs
{
    internal class HRoatFromAxisAngleReq : BaseReqHandler<RoatFromAxisAngleReq>
    {
        protected override BaseRes OnHandle(RoatFromAxisAngleReq req)
        {
            var scene = SceneService.GetScene(req.scene_id);

            if (scene == null)
                return Fail($"scene not found: {req.scene_id}");

            var node = scene.GetNode(req.node_id);

            if (node == null)
                return Fail($"node not found: {req.node_id}");

            node.Rotate(req.axis, req.angle, true);

            return Success();
        }
    }
}
