using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Net;

namespace LazyCat.Services.Reqs
{
 

    internal class HPlayeAnimationFrame : BaseReqHandler<PlayAnimationFrameReq, PlayAnimationFrameRes>
    {
        protected override PlayAnimationFrameRes OnHandle(PlayAnimationFrameReq req)
        {
            AnimationRecordService.PlayAnimationFrame(req.scene_id, req.node_id, req.anime, req.frame, out var activeTracks);

            return new PlayAnimationFrameRes
            {
                work_tarcks = activeTracks
            };
        }
    }
}
