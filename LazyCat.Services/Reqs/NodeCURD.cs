using LazyCat.Core;
using LazyCat.Net;

namespace LazyCat.Services.Reqs
{



    internal class HNodeCURD : BaseReqHandler<NodeCURD>
    {
        protected override BaseRes OnHandle(NodeCURD req)
        {
            if (req.mode == 0) // Create
            {
                NodeService.CreateNode(req.scene_id, null, req.parent_node_id, null, req.is_ui_node);
                return Success();
            }
            else if (req.mode == 2) // Remove
            {
                NodeService.DeleteNode(req.scene_id, req.node_id);
                return Success();
            }

            return Fail("Unsupported mode");
        }
    }
}
