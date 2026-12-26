using LazyCat.Core;
using LazyCat.Net;

namespace LazyCat.Services.Reqs
{


    internal class HCopyNodeReq : BaseReqHandler<CopyNodeReq>
    {
        protected override BaseRes OnHandle(CopyNodeReq req)
        {
            HierarchyService.CopyNode(req.sou_scene_id, req.sou_node_id, req.to_scene_id, req.to_parent_id);
            return Success();
        }
    }
}
