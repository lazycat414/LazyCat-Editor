using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Net;
using System;
using System.Collections.Generic;
using System.Text;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public partial class GetNodeReq : BaseReq
    {
        public LCID scene_id;
        public LCID node_id;
    }

    [HideInEditor]
    public partial class GetNodeRes : BaseRes, IEvent
    {
        public LCID scene_id;
        public LCID node_id;
        public bool is_uinode;
        public ComponentDataDto[] components;
    }

    internal class HGetNodeReq : BaseReqHandler<GetNodeReq, GetNodeRes>
    {
        protected override GetNodeRes OnHandle(GetNodeReq req)
        {
            var scene = SceneService.GetScene(req.scene_id, fallbackToActive: true);

            if (scene == null) return Fail(req.scene_id.SceneNotExist());

            var node = NodeService.FindNode(scene, req.node_id);
            if (node == null) return Fail(req.node_id.NodeNotExist());

            return new GetNodeRes
            {
                scene_id = scene.SceneID,
                node_id = node.ObjectID,
                is_uinode = node.IsUINode,
                components = NodePropertyService.GetNodeComponentDtos(node)
            };
        }
    }
}
