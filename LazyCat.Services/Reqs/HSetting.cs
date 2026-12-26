using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Settings;
using System.Runtime.Loader;

namespace LazyCat.Services.Reqs
{
    internal class HSettingReq : BaseReqHandler<SettingReq, SettingRes>
    {
        protected override SettingRes OnHandle(SettingReq req)
        {
            if (req.mode == 0)
            {
                var types = CEM.GetAllTypeBaseOn<ISetting>(AssemblyLoadContext.Default.Assemblies.Where(t => t.ContainLazyCatElements()), false, false);

                return new SettingRes
                {
                    types = types.Select(t => t.Name).ToArray()
                };
            }
            else if (req.mode == 1)
            {
                object setting = MDB.Instance.Settings.Get(req.type);

                if (setting == null) return Fail($"setting ({req.type}) not exist");

                return new SettingRes
                {
                    detail = setting,
                };
            }
            else if (req.mode == 2)
            {
                var type = TypeMapper.Map(req.type);

                if (type == null) return Fail(req.type.TypeNotExist());

                if (type.IsAssignableTo(typeof(ISetting)) == false) return Fail($"{type} is not ISetting");

                var v = CEM.DeSerialize(req.value_json, type);

                MDB.Instance.Settings.Set(v, save: true);

                return Success();
            }

            return Fail(REM.UnsupportedMode(req.mode));
        }
    }
}
