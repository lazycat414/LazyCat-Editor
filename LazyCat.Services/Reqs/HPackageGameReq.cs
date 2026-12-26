using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;

namespace LazyCat.Services.Reqs
{
    internal class PackageGameNote : Note, IEvent
    {
        public string folder;
    }

    internal class HPackageGameReq : BaseReqHandler<PackageGameReq>
    {

        protected override BaseRes OnHandle(PackageGameReq req)
        {
            CmdCenter.Instance.Add(new PackageGameNote { folder= req.folder });

            return Success();
        }
    }
}
