using LazyCat.Core;
using LazyCat.Core.Animations;
using LazyCat.Core.Dto;
using LazyCat.Core.GlobalSystem;
using System;
using System.Collections.Generic;
using System.Text;

namespace LazyCat.Services
{
    /// <summary>
    /// 动画编辑录制与帧播放核心服务
    /// 统一管理关键帧录制生命周期、帧状态操作、轨道属性变更以及动画预览回滚
    /// </summary>
    public static class AnimationRecordService
    {
        #region 1. 录制会话生命周期管理 (Session Lifecycle)

        public static bool IsRecording => AnimationRecordSystem.Instance.RD.recording;
        public static bool IsEditing => AnimationRecordSystem.Instance.Editing;

        /// <summary>
        /// 打开动画资产准备编辑 (Mode 0)
        /// </summary>
        public static void Open(LCID animaRid)
        {
            AnimationRecordSystem.Instance.Open(animaRid);
        }

        public static void RollBack()
        {
            var rs = AnimationRollbackSystem.Instance.rollbacks.ToArray();

            AnimationRollbackSystem.Instance.enable = false;
            AnimationRollbackSystem.Instance.rollbacks.Clear();

            using var sc = StackContext.New(false);

            foreach (var t in rs)
            {
                var k=t.Key;

                var s = SceneService.LoadAndOpenScene(k.scene_id);

                if(s == null) 
                {
                    continue;
                }

                var n = s.GetNode(k.node_id);

                if(n == null)
                {
                    continue;
                }

                n._SetObjectData(t.Value);

                s.AnyChanged = true;
            }
        }

        /// <summary>
        /// 开始录制指定节点的动画 (Mode 1)
        /// </summary>
        public static void BeginRecord(LCID sceneId, LCID nodeId)
        {
            if (IsRecording)
            {
                throw new InvalidOperationException("Animation recording is already in progress.");
            }

            var node = NodeService.FindNode(SceneService.GetScene(sceneId), nodeId, required: true);
            var ap = node.GetComponent<AnimationPlayer>();
            if (ap == null)
            {
                throw new InvalidOperationException($"AnimationPlayer component not found on node '{node.Name}'.");
            }


            AnimationRecordSystem.Instance.BeginRecord(sceneId, nodeId);
        }

        /// <summary>
        /// 停止录制并恢复初始帧状态 (Mode 2)
        /// </summary>
        public static void StopRecord()
        {
            if (!IsRecording) return;

            AnimationRecordSystem.Instance.StopRecording();

            //// 停止后重置现场受控节点状态
            //var rd = AnimationRecordSystem.Instance.RD;
            //var scene = SceneService.GetScene(rd.scene_id, fallbackToActive: false);
            //if (scene != null)
            //{
            //    var node = scene.GetNode(rd.node_id);
            //    var ap = node?.GetComponent<AnimationPlayer>();
            //}
        }

        /// <summary>
        /// 设置当前时间轴指针帧 (Mode 3)
        /// </summary>
        public static void SetFrame(int frame)
        {
            AnimationRecordSystem.Instance.SetFrame(frame);
        }

        /// <summary>
        /// 获取当前录制视图数据（支持客户端版本号比对增量拉取）(Mode 4)
        /// </summary>
        public static (RecordingViewData data, bool isRecording) GetRecordingViewData(long clientVersion)
        {
            long currentVersion = AnimationRecordSystem.Instance.ED.version;
            RecordingViewData data = (clientVersion != currentVersion)
                ? AnimationRecordSystem.Instance.GetViewData()
                : new RecordingViewData { version = -1 };

            return (data, IsRecording);
        }

        #endregion

        #region 2. 轨道与关键帧操作 (Tracks & KeyFrames)

        public static void DeleteTrack(string path)
        {
            AnimationRecordSystem.Instance.DelTrack(path);
        }

        public static void DeleteKeyFrames(KeyFrameToken[] kfs)
        {
            AnimationRecordSystem.Instance.DelKF(kfs);
        }

        public static void MoveKeyFrames(KeyFrameToken[] kfs, int delta)
        {
            AnimationRecordSystem.Instance.Move(kfs, delta);
        }

        public static void CopyKeyFrames(KeyFrameToken[] kfs)
        {
            AnimationRecordSystem.Instance.Copy(kfs);
        }

        public static void SetInterpolation(string path, AnimInterpolation inter)
        {
            AnimationRecordSystem.Instance.Interpolation(path, inter);
        }

        public static void NewKeyFrames(KeyFrameToken[] kfs)
        {
            AnimationRecordSystem.Instance.NewKeyFrame(kfs);
        }

        public static void UpdateMeta(int fps,int dur)
        {
            AnimationRecordSystem.Instance.UpdateMeta(fps, dur);
        }

        #endregion

        #region 3. 可录制节点匹配检索 (Recordable Nodes)

        /// <summary>
        /// 获取场景内可录制的骨骼/动画根节点，并自动推导当前选中节点所属的最佳 Player
        /// </summary>
        public static (HierarchyTreeItem[] nodes, LCID bestNodeId) GetRecordableNodes(LCID sceneId, LCID selectedNodeId)
        {
            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);

            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found: {sceneId}");
            }

            var players = scene.Context.AnimationSystem.Players;
            var nodes = players.Select(t => new HierarchyTreeItem(t.Node)).ToArray();

            var bestNodeId = LCID.Zero;
            var selectedNode = selectedNodeId.IsValid ? scene.GetNode(selectedNodeId) : null;

            if (selectedNode != null)
            {
                foreach (var ni in nodes)
                {
                    var n = scene.GetNode(ni.id);
                    if (n != null && (n == selectedNode || selectedNode.IsChildOf(n)))
                    {
                        bestNodeId = n.ObjectID;
                        break;
                    }
                }
            }

            return (nodes, bestNodeId);
        }

        #endregion

        #region 4. 动画帧播放与预览 (Playback & Preview)

        /// <summary>
        /// 在编辑器中预览播放指定动画的特定帧，并返回当前生效的有效轨道列表
        /// </summary>
        public static void PlayAnimationFrame(LCID sceneId, LCID nodeId, LCID animeRid, int frame, out string[] tracks)
        {
            tracks = [];

            if (IsEditing)
            {
                throw new GradedException($"Animation is Editing", -1);
            }

            var scene = SceneService.GetScene(sceneId, fallbackToActive: true);
            if (scene == null) throw new InvalidOperationException($"Scene not found: {sceneId}");

            var startNode = scene.GetNode(nodeId);
            if (startNode == null) throw new InvalidOperationException($"Node not found by id: {nodeId}");

            // 1. 沿层级树向上寻址最近的 AnimationPlayer
            var ap = FindAnimationPlayerUpward(startNode);
            if (ap == null)
            {
                scene.Context.AnimationSystem.CancelPreview();
                throw new GradedException("No available AnimationPlayer found", -1);
            }

            // 2. 加载动画资源
            var anime = ResourceManager.Instance.Load(animeRid) as Animation;
            if (anime == null)
            {
                throw new InvalidOperationException($"Animation asset not found by rid: {animeRid}");
            }

            // 3. 驱动播放该帧
            ap.PlayFrame(anime, frame);

            // 4. 收集所有路径依然合法的有效生效轨道
            tracks = GetValidWorkingTracks(ap.Node, anime);
        }

        /// <summary>
        /// 沿着父级链自底向上寻找带有 AnimationPlayer 组件的节点
        /// </summary>
        public static AnimationPlayer FindAnimationPlayerUpward(Node startNode)
        {
            var cur = startNode;
            while (cur != null)
            {
                var ap = cur.GetComponent<AnimationPlayer>();
                if (ap != null) return ap;
                cur = cur.Parent;
            }
            return null;
        }

        /// <summary>
        /// 提取当前动画中所有在当前骨骼层级中仍然有效存在的轨道路径
        /// </summary>
        public static string[] GetValidWorkingTracks(Node root, Animation anime)
        {
            if (root == null || anime == null) return Array.Empty<string>();

            var validTracks = new List<string>();

            void CheckTracks<T>(IEnumerable<T> tracks, Func<T, string> pathSelector)
            {
                if (tracks == null) return;
                foreach (var track in tracks)
                {
                    string path = pathSelector(track);
                    if (CEM.IsPathValid(root, path))
                    {
                        validTracks.Add(path);
                    }
                }
            }

            CheckTracks(anime.V2Tracks, t => t.Path);
            CheckTracks(anime.V3Tracks, t => t.Path);
            CheckTracks(anime.V4Tracks, t => t.Path);
            CheckTracks(anime.FloatTracks, t => t.Path);
            CheckTracks(anime.DiscreteTracks, t => t.Path);
            CheckTracks(anime.RotationTracks, t => t.Path);
            CheckTracks(anime.IDTracks, t => t.Path);
            CheckTracks(anime.StringTracks, t => t.Path);


            return validTracks.ToArray();
        }

        #endregion
    }
}
