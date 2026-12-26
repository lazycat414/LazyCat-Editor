using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using System.Numerics;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public class ShareViewReq : BaseReq
    {

        /// <summary>
        /// 1
        /// </summary>
        public long SharedHandle;


        /// <summary>
        /// 0 获取信息 1 绑定 
        /// </summary>
        public byte mode = 0;
    }


    [HideInEditor]
    public class ShareViewRes : BaseRes, IEvent
    {
        public byte mode = 0;

        public ulong luid;

        public Vector2 size;
    }

    internal class HShareViewReqReq : BaseReqHandler<ShareViewReq, ShareViewRes>
    {
        protected override ShareViewRes OnHandle(ShareViewReq req)
        {
            if (req.mode == 0)
            {
                var size = CEM.GetWindowsSize();

                return new ShareViewRes
                {
                    luid = IDXHanderManager.Instance.GetDXHander().DXDevice.Luid,
                    mode = req.mode,
                    size = size
                };
            }
            else if (req.mode == 1)
            {
                //if (!Debugger.IsAttached) Debugger.Launch();

                var size = CEM.GetWindowsSize();

                nint shared_tex = IDXHanderManager.Instance.GetDXHander().OpenSharedResource((nint)req.SharedHandle);

                if (shared_tex == nint.Zero) return Fail($"shared_tex is zero");

                SharedTextureInfo ti = new SharedTextureInfo
                {
                    d11_shared_tex = shared_tex,
                    width = (int)size.X,
                    height = (int)size.Y,
                    d11_device = IDXHanderManager.Instance.GetDXHander().GetDevice()
                };

                EngineShared.EditorMainView = ISharedViewFactory.Instance.Create(ti);

                return new ShareViewRes
                {
                    mode = req.mode
                };
            }

            return Fail(REM.UnsupportedMode(req.mode));
        }
    }
}
