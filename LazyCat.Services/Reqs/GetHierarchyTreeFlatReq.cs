using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public partial class GetHierarchyTreeFlatReq : BaseReq
    {
        /// <summary>
        /// 场景id
        /// </summary>
        public LCID scene_id;
    }

    [HideInEditor]
    public partial class GetHierarchyTreeFlatRes : BaseRes, IEvent
    {
        public LCID scene_id;
        public bool is_prefab;
        public HierarchyTreeItem[] items;
    }


    internal class HGetHierarchyTreeReq : BaseReqHandler<GetHierarchyTreeFlatReq, GetHierarchyTreeFlatRes>
    {
        protected override GetHierarchyTreeFlatRes OnHandle(GetHierarchyTreeFlatReq req)
        {
            //if (EngineShared.RunningMode == RunningMode.DevPlay)
            //    Debugger.Launch();

            var scene = SceneService.GetScene(req.scene_id, fallbackToActive: false);

            if (scene == null)
            {
                return Fail("Scene not found.");
            }

            var items = HierarchyService.GetFlatHierarchy(scene);

            return new GetHierarchyTreeFlatRes
            {
                scene_id = scene.SceneID,
                is_prefab = scene is Prefab,
                items = items
            };
        }
    }

    internal class HGetSubTreeReq : BaseReqHandler<GetSubTreeReq, GetSubTreeRes>
    {
        protected override GetSubTreeRes OnHandle(GetSubTreeReq cmd)
        {
            var (dto, scene_id) = HierarchyService.GetHierarchyTree(
                cmd.scene_id,
                rootNodeId: cmd.root_node,
                maxDepth: cmd.max_depth , 
                editor_node: cmd.get_editor_node);

            return new GetSubTreeRes
            {
                scene_id =  scene_id,
                node = dto
            };
        }
    }

}
