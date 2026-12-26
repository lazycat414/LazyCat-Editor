using LazyCat.Core;

namespace LazyCat.Services.Reqs
{

    internal class HGetNodeDetailReq : BaseReqHandler<GetNodeDetailReq, GetNodeDetailRes>
    {
        protected override GetNodeDetailRes OnHandle(GetNodeDetailReq cmd)
        {
            var node = NodePropertyService.GetNodeDetail(cmd.scene_id, cmd.node_path,cmd.node_id);

            return new GetNodeDetailRes
            {
                detail = node
            };
        }
    }

}
