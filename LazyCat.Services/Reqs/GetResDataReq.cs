using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.Event;
using System.Text.Json.Serialization;

namespace LazyCat.Services.Reqs
{

    [HideInEditor]
    public partial class GetResDataReq : BaseReq
    {
        required public LCID rid;

        /// <summary>
        /// 0 get full data 1 get update data
        /// </summary>
        required public byte mode;

        required public int slot;
    }

    [HideInEditor]
    public partial class GetResDataRes : BaseRes, IEvent
    {
        public LCID rid;

        public string name;

        public EPData[] Properties;

        /// <summary>
        /// 0 get full data 1 get update data
        /// </summary>
        public byte mode;

        public int slot;

        public ResourceType type;
    }

    [HideInEditor]
    public partial class SetResDataReq : BaseReq, IUndoType
    {
        public LCID rid;

        public string container_name;

        public bool snap;

        public bool save;

        public EPData para;

        // snap 时记录的初始旧值，供 Undo 还原使用
        [JsonIgnore]
        internal EPData old_para;

        // Undo 写入前现场抓取的当前值，供 Redo 恢复使用
        [JsonIgnore]
        internal EPData redo_para;

        string IUndoType.Info => $"SetResData {para?.name}";

    }

    [HideInEditor]
    internal class HGetResourceDataReq : BaseReqHandler<GetResDataReq, GetResDataRes>
    {
        protected override GetResDataRes OnHandle(GetResDataReq req)
        {
            var r = ResourceService.LoadResource(req.rid);

            if (r == null)
            {
                return new GetResDataRes { mode = req.mode, rid = req.rid, slot = req.slot, success = false };
            }

            var props = ResourceService.GetInspectorPropertiesWithPreview(r);

            return new GetResDataRes
            {
                mode = req.mode,
                rid = req.rid,
                Properties = props,
                name = r.Name,
                slot = req.slot,
                type = r.ResourceType
            };
        }
    }

    internal class HUpdateResParaReq : BaseReqHandler<SetResDataReq>, IUndoHandler<SetResDataReq>
    {
        public void Undo(SetResDataReq record)
        {
            if (record.old_para == null) return;
            var r = ResourceService.LoadResource(record.rid);
            if (r == null) return;

            object currentVal = ResourceService.ReadPropertyValue(r, record.container_name, record.old_para.name);
            if (currentVal != null)
            {
                record.redo_para = record.old_para.AsValueCarrier();
                record.redo_para.SetValue(currentVal, record.old_para.to.Type);
            }

            ResourceService.UpdatePropertyValue(record.rid, record.container_name, record.old_para, true);
        }

        public void Redo(SetResDataReq record)
        {
            if (record.redo_para == null) return;
            ResourceService.UpdatePropertyValue(record.rid, record.container_name, record.redo_para, true);
        }

        protected override BaseRes OnHandle(SetResDataReq req)
        {
            var r = ResourceService.LoadResource(req.rid);
            if (r == null) return Fail(req.rid.ResoucreNotExist());

            if (req.snap)
            {
                object currentVal = ResourceService.ReadPropertyValue(r, req.container_name, req.para.name);

                if (currentVal != null)
                {
                    var oldPara = req.para.AsValueCarrier();
                    oldPara.SetValue(currentVal, req.para.to.Type);
                    var record = new SetResDataReq
                    {
                        rid = req.rid,
                        container_name = req.container_name,
                        old_para = oldPara,
                        save = req.save,
                        snap = false
                    };
                    Publish(new NewUndoTypeActionEvent { t = record });
                }
            }

            ResourceService.UpdatePropertyValue(req.rid, req.container_name, req.para, req.save);

            return Success();
        }
    }
}
