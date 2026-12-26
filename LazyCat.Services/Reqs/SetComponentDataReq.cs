using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.UI;
using System.Numerics;
using System.Text.Json.Serialization;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public partial class SetComponentDataReq : BaseReq, IUndoType
    {
        public LCID scene_id;

        public LCID[] node_ids;


        public string component_type;

        public string container_name;

        public bool snap;

        public EPData data;


        [JsonIgnore]
        // snap 时记录的初始旧值，供 Undo 还原使用
        internal Dictionary<LCID, object> undo_values;

        // Undo 写入前现场抓取的当前值，供 Redo 使用

        [JsonIgnore]
        internal Dictionary<LCID, object> redo_values;

        string IUndoType.Info => $"SetComponentData {data?.name}";
    }

    internal class HSetComponentDataReq : BaseReqHandler<SetComponentDataReq>
        , IUndoHandler<SetComponentDataReq>
        , IEventHandler<SetTranEvent>
        , IEventHandler<SetUIPosEvent>
    {
        public void Handle(SetTranEvent e)
        {
       
            var node = REM.GetNode(e.scene_id, e.node_id);
            if (node == null) return;

            var data = new EPData();

            if (e.type == 0)
            {
                Vector3 lp = node.Parent == null ? e.p : node.Parent.WorldPosToLocal(e.p);
                data.name = nameof(Node.LocalPosition);
                data.SetValue(lp, TypeMapper.Map(lp));
            }
            else if (e.type == 1)
            {
                Quaternion lq = node.Parent == null ? e.q : node.Parent.WorldRoatToLocal(e.q);
                data.name = nameof(Node.LocalRotation);
                data.SetValue(lq, TypeMapper.Map(lq));
            }
            else if (e.type == 2)
            {
                Vector3 lq = e.s;
                data.name = nameof(Node.LocalScale);
                data.SetValue(lq, TypeMapper.Map(lq));
            }
            else
            {
                return;
            }

            OnHandle(new SetComponentDataReq { scene_id = e.scene_id, component_type = TypeMapper.Node, node_ids = [e.node_id], data = data, snap = e.snap });
        }

        public void Handle(SetUIPosEvent e)
        {
            var node = REM.GetNode(e.scene_id, e.node_id);
            if (node == null) return;

            var data = new EPData();

            if (e.type == 0)
            {
                data.name = nameof(UIElement.PositionType);
                data.SetValue(e.pt, TypeMapper.Map(e.pt));
            }
            else if (e.type == 1)
            {
                data.name = nameof(UIElement.Poistion);
                data.SetValue(e.p, TypeMapper.Map(e.p));
            }
            else
            {
                return;
            }

            OnHandle(new SetComponentDataReq { scene_id = e.scene_id, component_type = TypeMapper.UIElement, node_ids = [e.node_id], data = data, snap = e.snap });
        }

        public void Undo(SetComponentDataReq record)
        {
            if (record.undo_values == null || record.undo_values.Count == 0) return;

            var nodes = REM.GetNodes(record.scene_id, record.node_ids);
            if (nodes.Any() == false) return;

            record.redo_values = new();

            // 1. 抓取当前值作为 Redo 依据
            foreach (var node in nodes)
            {
                var tar = NodePropertyService.ResolveTarget(node, record.component_type);
                if (tar == null) continue;

                object curVal = NodePropertyService.ReadPropertyValue(tar, record.container_name, record.data.name);
                if (curVal != null) record.redo_values[node.ObjectID] = curVal;
            }

            // 2. 还原旧值
            foreach (var node in nodes)
            {
                if (record.undo_values.TryGetValue(node.ObjectID, out var oldVal))
                {
                    var applyData = record.data.AsValueCarrier();
                    applyData.SetValue(oldVal, record.data.to.Type);
                    NodePropertyService.SetPropertyValue(node, record.component_type, record.container_name, applyData, recordUndo: false);
                }
            }
        }

        public void Redo(SetComponentDataReq record)
        {
            if (record.redo_values == null || record.redo_values.Count == 0) return;

            var nodes = REM.GetNodes(record.scene_id, record.node_ids);
            if (nodes.Any() == false) return;

            foreach (var node in nodes)
            {
                if (record.redo_values.TryGetValue(node.ObjectID, out var newVal))
                {
                    var applyData = record.data.AsValueCarrier();
                    applyData.SetValue(newVal, record.data.to.Type);
                    NodePropertyService.SetPropertyValue(node, record.component_type, record.container_name, applyData, recordUndo: false);
                }
            }
        }

        protected override BaseRes OnHandle(SetComponentDataReq req)
        {
            var nodes = REM.GetNodes(req.scene_id, req.node_ids);
            if (nodes.Any() == false) return Fail($"node_ids are all invalid");

            // 1. snap 录制 Undo 历史快照
            if (req.snap)
            {
                var snapOldValues = new Dictionary<LCID, object>();
                foreach (var node in nodes)
                {
                    var tar = NodePropertyService.ResolveTarget(node, req.component_type);
                    if (tar == null) continue;

                    object curVal = NodePropertyService.ReadPropertyValue(tar, req.container_name, req.data.name);
                    if (curVal != null) snapOldValues[node.ObjectID] = curVal;
                }

                if (snapOldValues.Count > 0)
                {
                    var record = new SetComponentDataReq
                    {
                        scene_id = req.scene_id,
                        node_ids = req.node_ids,
                        component_type=req.component_type,
                        container_name = req.container_name,
                        data = req.data.AsValueCarrier(),
                        undo_values = snapOldValues,
                        snap = false
                    };
                    Publish(new NewUndoTypeActionEvent { t = record });
                }
            }

            // 2. 调用统一服务层设值
            foreach (var node in nodes)
            {
                NodePropertyService.SetPropertyValue(node, req.component_type, req.container_name, req.data);
            }

            return Success();
        }
    }

}
