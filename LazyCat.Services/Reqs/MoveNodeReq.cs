using LazyCat.Core;
using LazyCat.Net;
using System.Text.Json.Serialization;

namespace LazyCat.Services.Reqs
{


    internal class HMoveNodeReq : BaseReqHandler<MoveNodeReq>, IUndoHandler<MoveNodeReq>
    {
        public void Undo(MoveNodeReq record)
        {
            HierarchyService.UndoMove(record.snapshot);
        }

        public void Redo(MoveNodeReq record)
        {
            HierarchyService.RedoMove(record.snapshot);
        }

        protected override BaseRes OnHandle(MoveNodeReq req)
        {
            req.snapshot = HierarchyService.MoveNodes(
                req.scene_id,
                req.node_ids,
                req.tar_node_id,
                (HierarchyMoveType)req.type);

            // 发布 Undo 事务
            Publish(new NewUndoTypeActionEvent { t = req });

            return Success();
        }
    }
}
