using LazyCat.Core;
using LazyCat.Net;

namespace LazyCat.Services.Reqs
{

    internal class HRemoveComponentReq : BaseReqHandler<RemoveComponentReq>
    {
        protected override BaseRes OnHandle(RemoveComponentReq req)
        {
            NodeService.RemoveComponent(req.scene_id, req.node_id, req.component_id);
            return Success();
        }
    }
}
