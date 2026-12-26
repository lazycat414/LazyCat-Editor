using LazyCat.Core.Event;

namespace LazyCat.Services.Reqs
{
    internal class BuildProjectNote : Note, IEvent
    {

    }

    internal class HBuildProjectReq : ForwardReqHandler<BuildProjectReq, BuildProjectNote>
    {
  
    }
}
