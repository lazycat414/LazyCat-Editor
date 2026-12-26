using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.Animations;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;

namespace LazyCat.Services.Reqs
{

    internal class HRecordReq : BaseReqHandler<AnimaRecordReq, AnimaRecordRes>
    {
        protected override AnimaRecordRes OnHandle(AnimaRecordReq req)
        {
            switch (req.mode)
            {
                case 0:
                    AnimationRecordService.Open(req.anima_rid);
                    break;

                case 1:
                    AnimationRecordService.BeginRecord(req.scene_id, req.node_id);
                    break;

                case 2:
                    AnimationRecordService.StopRecord();
                    break;

                case 3:
                    AnimationRecordService.SetFrame(req.frame);
                    break;

                case 4:
                    var (data, isRecording) = AnimationRecordService.GetRecordingViewData(req.version);
                    return new AnimaRecordRes
                    {
                        data = data,
                        mode = req.mode,
                        recording = isRecording
                    };
                case 5:
                    AnimationRecordService.DeleteTrack(req.path);
                    break;

                case 6:
                    AnimationRecordService.DeleteKeyFrames(req.kfs);
                    break;

                case 7:
                    AnimationRecordService.MoveKeyFrames(req.kfs, req.delta);
                    break;

                case 8:
                    AnimationRecordService.CopyKeyFrames(req.kfs);
                    break;

                case 9:
                    AnimationRecordService.SetInterpolation(req.path, req.inter);
                    break;

                case 10:
                    AnimationRecordService.NewKeyFrames(req.kfs);
                    break;

                case 11:
                    AnimationRecordService.UpdateMeta(req.fps, req.dur);
                    break;
                case 12:
                    AnimationRollbackSystem.Instance.enable = true;
                    break;
                case 13:
                    AnimationRecordService.RollBack();
                    break;
                default:
                    return Fail($"Unsupported mode: {req.mode}");
            }

            return new AnimaRecordRes { mode = req.mode };
        }
    }

    [HideInEditor]
    public partial class GetRecordableNodesReq : BaseReq
    {
        /// <summary>
        /// 场景 ID（0 自动回退为当前激活场景）
        /// </summary>
        public LCID scene_id;

        /// <summary>
        /// 当前选中的参考节点 ID（用于推导归属的最佳录制根节点）
        /// </summary>
        public LCID selected_node;
    }

    [HideInEditor]
    public partial class GetRecordableNodesRes : BaseRes
    {
        public LCID scene_id;
        public LCID best_node;

        public HierarchyTreeItem[] nodes;
    }


    internal class HGetRecordableNodesReq : BaseReqHandler<GetRecordableNodesReq, GetRecordableNodesRes>
    {
        protected override GetRecordableNodesRes OnHandle(GetRecordableNodesReq cmd)
        {
            var scene = SceneService.GetScene(cmd.scene_id);

            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found: {cmd.scene_id}");
            }

            var (nodes, bestNodeId) = AnimationRecordService.GetRecordableNodes(scene.SceneID, cmd.selected_node);

            return new GetRecordableNodesRes
            {
                scene_id = scene.SceneID,
                best_node = bestNodeId,
                nodes = nodes
            };
        }
    }
}
