using LazyCat.Core;

namespace LazyCat.Services.Reqs
{
 
    internal class HStopGameInstanceReq : BaseReqHandler<StopGameInstanceReq>
    {
        protected override BaseRes OnHandle(StopGameInstanceReq req)
        {
            if(EngineShared.RunningMode!=RunningMode.DevPlay)
            {
                return Fail("game not runing in dev play mode");
            }

            CEM.Exit();
            return Success();
        }
    }
}
