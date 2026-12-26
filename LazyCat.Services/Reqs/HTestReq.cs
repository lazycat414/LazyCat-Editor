using LazyCat.Core;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace LazyCat.Services.Reqs
{
#if DEBUG
    internal class HTestReq : BaseReqHandler<TestReq>
    {
        protected override BaseRes OnHandle(TestReq req)
        {
            //var node = NodeService.FindNode(SceneManager.Instance.ActiveScene, req.id);

            //node.Rotate(Vector3.UnitY, 5, false);

            return Success();
        }
    }
#endif
}
