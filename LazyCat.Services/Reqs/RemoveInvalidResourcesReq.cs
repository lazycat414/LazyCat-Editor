using LazyCat.Base;
using LazyCat.Core;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public class RemoveInvalidResourcesReq : BaseReq
    {

        public override bool WorkonPlayMode => false;

    }

    internal class HRemoveInvalidResourcesReq : BaseReqHandler<RemoveInvalidResourcesReq>
    {
        protected override BaseRes OnHandle(RemoveInvalidResourcesReq req)
        {
            IAssetManager.Instance.RemoveInvalidResources();

            return Success();
        }
    }
}
