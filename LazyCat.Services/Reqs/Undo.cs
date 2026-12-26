using LazyCat.Net;

namespace LazyCat.Services.Reqs
{


    internal class HUndoReq : BaseReqHandler<UndoReq>
    {
        protected override BaseRes OnHandle(UndoReq req)
        {
            UndoRedoService.Undo();
            return Success();
        }
    }

    internal class HURedoReq : BaseReqHandler<RedoReq>
    {
        protected override BaseRes OnHandle(RedoReq req)
        {
            UndoRedoService.Redo();
            return Success();
        }
    }
}
