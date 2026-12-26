using LazyCat.Core;

namespace LazyCat.Services.Reqs
{

    internal class HSetNodePropertyReq : BaseReqHandler<SetNodePropertyReq>
    {
        protected override BaseRes OnHandle(SetNodePropertyReq cmd)
        {
            NodePropertyService.SetPropertyByPath(
               cmd.scene_id,
               cmd.node_id,
               cmd.prop_path,
               cmd.val_type,
               cmd.val,
               autoLoadScene: true);

            return Success();
        }
    }

    internal class HGetNodePropertyReq : BaseReqHandler<GetNodePropertyReq, GetNodePropertyRes>
    {
        protected override GetNodePropertyRes OnHandle(GetNodePropertyReq req)
        {
            var value= NodePropertyService.GetNodeProperty(req.scene_id,req.node_id,req.prop_path);

            return new GetNodePropertyRes
            {
                type = TypeMapper.Map(value),
                value = value,
            };
        }
    }
}
