using LazyCat.Core.GlobalSystem;

namespace LazyCat.Services
{
    abstract internal class ForwardReqHandler<T, TE> : BaseReqHandler<T> where T : BaseReq where TE : Note, new()
    {
        protected override BaseRes OnHandle(T req)
        {
            CmdCenter.Instance.Add(new TE { });

            return Success();
        }
    }
}
