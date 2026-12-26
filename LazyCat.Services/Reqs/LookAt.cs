namespace LazyCat.Services.Reqs
{

    internal class HLookAtReq : BaseReqHandler<LookAtReq, LookAtRes>
    {
        protected override LookAtRes OnHandle(LookAtReq req)
        {
            var cameraPos = EditorViewportService.FocusOnNode(req.scene_id, req.node_id, dis: req.dis, view: req.view);

            EditorViewportService.SelectNode(req.scene_id, req.node_id, null);

            return new LookAtRes
            {
                pos = cameraPos,
                scene_id = req.scene_id
            };
        }
    }
}
