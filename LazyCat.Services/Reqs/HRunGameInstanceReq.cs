using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using System;
using System.Collections.Generic;
using System.Text;

namespace LazyCat.Services.Reqs
{

    internal class RunGameInstanceNote : Note, IEvent
    {

    }

    internal class HRunGameInstanceReq : ForwardReqHandler<RunGameInstanceReq, RunGameInstanceNote>
    {
  
    }


}
