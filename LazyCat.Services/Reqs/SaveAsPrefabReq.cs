using LazyCat.Core;

namespace LazyCat.Services.Reqs
{
 
    internal class HSaveAsPrefabReq : BaseReqHandler<SaveAsPrefabReq>
    {
        protected override BaseRes OnHandle(SaveAsPrefabReq cmd)
        {
            var prefab = PrefabService.SaveAsPrefab(cmd.scene_id, cmd.save_path, cmd.node_id, cmd.node_path);

            prefab.Dispose();

            return Success();
        }
    }


    internal class HInstancePrefabReq : BaseReqHandler<InstancePrefabReq>
    {
        protected override BaseRes OnHandle(InstancePrefabReq req)
        {
            PrefabService.UnpackPrefabInstance(req.scene_id, req.node_id);
            return Success();
        }
    }



    internal class HRevertPrefabInstanceReq : BaseReqHandler<RevertPrefabInstanceReq>
    {
        protected override BaseRes OnHandle(RevertPrefabInstanceReq req)
        {
            PrefabService.RevertPrefabInstance(req.scene_id, req.node_id);
            return Success();
        }
    }

    internal class HOpenpRrefabReq : BaseReqHandler<OpenPrefabReq>
    {
        protected override BaseRes OnHandle(OpenPrefabReq cmd)
        {
            var loadedScene = SceneService.LoadAndOpenScene(cmd.prefab_rid, true);

            return Success();
        }
    }
}
