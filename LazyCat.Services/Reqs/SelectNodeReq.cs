using LazyCat.Core;
using System.Numerics;

namespace LazyCat.Services.Reqs
{

    internal class HSelectNodeReq : BaseReqHandler<SelectNodeReq>
    {
        protected override BaseRes OnHandle(SelectNodeReq cmd)
        {
            if (cmd.nodes == null) cmd.nodes = [cmd.main];

            var selected = EditorViewportService.SelectNode(cmd.scene_id, cmd.main, nodes: cmd.nodes);

            if (cmd.main.IsValid && selected == null)
            {
                return Fail("Selection cleared or node not found.");
            }

            return Success();
        }
    }


    [Obsolete]
    public class SelectNodeAtSUVReq : BaseReq
    {
        /// <summary>
        /// normal UV [0..1]
        /// </summary>
        public Vector2 uv;

        public LCID scene_id;
    }


    [Obsolete]
    internal class HSelectNodeAtSUVReq : BaseReqHandler<SelectNodeAtSUVReq>
    {
        protected override BaseRes OnHandle(SelectNodeAtSUVReq req)
        {
            EditorViewportService.SelectNodeAtSUV(req.scene_id, req.uv);
            return Success();
        }
    }

}
