using LazyCat.Core;

namespace LazyCat.Services.Reqs
{

    internal class HCreateUIReq : BaseReqHandler<CreateUIReq, CreateUIRes>
    {
        protected override CreateUIRes OnHandle(CreateUIReq req)
        {
            var node = UICreationService.CreateWidget(
                sceneId: req.scene_id,
                rawType: req.type,
                parentNodeId: req.parent_node_id);

            return new CreateUIRes
            {
                new_node_id = node.ObjectID
            };
        }
    }
}
