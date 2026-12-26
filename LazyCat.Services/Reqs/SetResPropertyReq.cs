using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.GlobalSystem;

namespace LazyCat.Services.Reqs
{

    internal class HSetResPropertyReq : BaseReqHandler<SetResPropertyReq>
    {
        protected override BaseRes OnHandle(SetResPropertyReq cmd)
        {
            if (!MDB.Instance.Resource.Query(cmd.res_path, out var r))
            {
                return Fail($"{cmd.res_path} not exist");
            }

            var ep = new EPData();
            ep.name = cmd.pro_name;

            if (typeof(Resource).IsAssignableFrom(TypeMapper.Map(cmd.val_type)))
            {
                if (MDB.Instance.Resource.Query(cmd.val, out var rr))
                {
                    ep.to = NodePropertyService.ConvertToTypelessObject(cmd.val_type, rr.rid.ToString());
                }
                else
                {
                    return Fail($"{cmd.val} not exist");
                }
            }
            else
            {
                ep.to = NodePropertyService.ConvertToTypelessObject(cmd.val_type, cmd.val);
            }

            ReqHandleSystem.Instance.Add(new SetResDataReq
            {
                container_name = cmd.container_name,
                para = ep,
                save = true,
                snap = true,
                rid = r.rid
            });

           // EngineShared.Sender.Send();

            return Success();
        }
    }
}
