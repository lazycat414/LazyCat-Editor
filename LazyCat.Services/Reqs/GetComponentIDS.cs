using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Net;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public partial class GetComponentDataReq : BaseReq
    {
        public LCID scene_id;

        public LCID node_id;

        public LCID component_id;
    }

    [HideInEditor]
    public partial class GetComponentDataRes : BaseRes, IEvent
    {
        public LCID node_id;

        public ComponentDataDto dto;
    }

    [HideInEditor]
    public partial class GetComponentIDSReq : BaseReq
    {
        public LCID scene_id;

        public LCID node_id;

        public LCID[] ids;
    }

    [HideInEditor]
    public partial class GetComponentIDSRes : BaseRes, IEvent
    {
        public LCID scene_id;

        public LCID node_id;

        public ComponentDataDto[] miss;

        public LCID[] excessive;
    }



    internal class HGetComponentIDSReq : BaseReqHandler<GetComponentIDSReq, GetComponentIDSRes>
    {
        readonly HashSet<LCID> hs = new();

        readonly List<ComponentDataDto> miss = new();

        readonly List<LCID> excessive = new();

        protected override GetComponentIDSRes OnHandle(GetComponentIDSReq req)
        {
            var node = REM.GetNode(req.scene_id, req.node_id);

            if (node == null) return Fail(req.node_id.NodeNotExist());

            miss.Clear();
            hs.Clear();
            excessive.Clear();

            foreach (var kv in node.Components)
            {
                var com = kv.Value.Component;

                if (com == null) continue;

                hs.Add(com.ObjectID);

                if (req.ids.Contains(com.ObjectID)) continue;

                var dto = new ComponentDataDto()
                {
                    Name = com.GetType().Name,
                    component_id = com.ObjectID,
                    node_id = req.node_id,
                    scene_id = req.scene_id,
                    removeable = true
                };

                dto.Properties = CEM.GetEPS(com).ToArray();

                miss.Add(dto);
            }

            foreach (var id in req.ids)
            {

                if (hs.Contains(id)) continue;

                excessive.Add(id);
            }

            var res = new GetComponentIDSRes();

            if (excessive.Count > 0)
            {
                res.excessive = excessive.ToArray();
            }

            if (miss.Count > 0)
            {
                res.miss = miss.ToArray();
            }

            miss.Clear();

            return res;
        }
    }

    internal class HGetComponentDataReq : BaseReqHandler<GetComponentDataReq, GetComponentDataRes>
    {
        protected override GetComponentDataRes OnHandle(GetComponentDataReq req)
        {
            GetComponentDataRes res = new()
            {
                node_id = req.node_id,
                success=false
            };   

            try
            {
                var scene = SceneService.GetScene(req.scene_id, fallbackToActive: true);
                if (scene == null)
                {
                    res.error = req.scene_id.SceneNotExist();
                    return res;
                }

                var node = NodeService.FindNode(scene, req.node_id);
                if (node == null)
                {
                    res.error = req.node_id.NodeNotExist();
                    return res;
                }

                var dto = NodePropertyService.GetComponentDto(node, req.component_id);
                if (dto == null)
                {
                    res.error = req.component_id.ComponentNotExist();
                    return res;
                }

                res.dto = dto;
                res.success = true;

                return res;
            }
            catch (Exception ex)
            {
                res.error = ex.Message;
                return res;
            }
        }
    }
}
