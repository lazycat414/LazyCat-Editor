using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Net;
using System.Numerics;
using System.Text;

namespace LazyCat.Services.Reqs
{


    internal class HLoadPrefab2SecneReq : BaseReqHandler<SpawnAssetReq>
    {

        protected override BaseRes OnHandle(SpawnAssetReq cmd)
        {
            SpawnAssetRes res = new SpawnAssetRes
            {
                scene_id = cmd.scene_id
            };

            StringBuilder sb = new();

            foreach (var p in cmd.asset_path)
            {
                try
                {
                    var node = ScenePlacementService.SpawnAsset(
                        sceneId: cmd.scene_id,
                        assetPath: p,
                        parentNodeId: cmd.parent_id,
                        useMousePos: cmd.use_mouse_pos,
                        pos: cmd.pos,
                        roat: cmd.roat,
                        scale: cmd.scale);

                    res.new_res_node_id = node.ObjectID;

                    if (cmd.move_to.IsValid)
                    {
                        HierarchyService.MoveNodes(cmd.scene_id, [node.ObjectID], cmd.move_to, (HierarchyMoveType)cmd.move_type);
                    }
                }
                catch (Exception e)
                {
                    ILogger.GlobalLogger.Warning(e.Message);

                    sb.AppendLine(e.Message);
                }
            }

            //仅返回最后一个用来选中
            return res.new_res_node_id.IsValid ? res : Fail(sb.ToString());
        }
    }
}
