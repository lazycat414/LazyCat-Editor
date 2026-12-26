using LazyCat.Core;

namespace LazyCat.Services.Reqs
{


    internal class HGetResourceDetailReq : BaseReqHandler<GetResourceDetailReq, GetResourceDetailRes>
    {
        protected override GetResourceDetailRes OnHandle(GetResourceDetailReq cmd)
        {
            var detailDto = ResourceService.GetResourceDetail(cmd.res_id);

            return new GetResourceDetailRes
            {
                detail = detailDto
            };
        }
    }
}
