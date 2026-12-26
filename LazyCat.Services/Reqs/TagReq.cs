using LazyCat.Core;

namespace LazyCat.Services.Reqs
{


    internal class HTagReq : BaseReqHandler<TagReq>
    {
        protected override BaseRes OnHandle(TagReq req)
        {
            ResourceService.UpdateResourceTag(req.rid, req.mode, req.tag, req.group);

            return Success();
        }
    }
}
