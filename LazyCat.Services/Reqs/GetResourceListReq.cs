namespace LazyCat.Services.Reqs
{
 


    internal class HGetResourceListReq : BaseReqHandler<GetResourceListReq, GetResourceListRes>
    {
        protected override GetResourceListRes OnHandle(GetResourceListReq cmd)
        {
            var list = ResourceService.QueryResources(cmd.res_type, cmd.search).ToArray();

            return new GetResourceListRes
            {
                list = list
            };
        }
    }
}
