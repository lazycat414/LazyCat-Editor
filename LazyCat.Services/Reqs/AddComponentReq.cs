using LazyCat.Core;
using LazyCat.Net;
using LazyCat.Reqs;

namespace LazyCat.Services.Reqs
{

    internal class HCreateComponentReq : BaseReqHandler<AddComponentReq>
    {
        protected override BaseRes OnHandle(AddComponentReq req)
        {
            NodeService.AddComponent(req.scene_id, req.component_type, new CopyComInfo(), req.node_id);
            return Success();
        }
    }

    internal class HCopyComponentReq : BaseReqHandler<CopyComponentReq>
    {
        protected override BaseRes OnHandle(CopyComponentReq req)
        {
            NodeService.AddComponent(req.scene_id, null, req.copy_source, req.node_id);
            return Success();
        }
    }
}
