using LazyCat.Base;
using LazyCat.Core.DB;
using LazyCat.Core.Settings;
using LazyCat.Net;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public partial class ReloadSettingReq : BaseReq
    {
        public EditorMarkSetting ms;
    }

    internal class HReloadSetting : BaseReqHandler<ReloadSettingReq>
    {
        protected override BaseRes OnHandle(ReloadSettingReq req)
        {
            MDB.Instance.Settings.Set(req.ms);

            return Success();
        }
    }
}
