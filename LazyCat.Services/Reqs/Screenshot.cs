using LazyCat.Core;

namespace LazyCat.Services.Reqs
{

    internal class HScreenshotReq : BaseReqHandler<ScreenshootReq, ScreenshootRes>
    {
        protected override ScreenshootRes OnHandle(ScreenshootReq req)
        {
            var (w, h, ba) = EngineShared.Engine.ScreenShoot();

            var c = DI.Resolve<IImageCompressor>();

            var ext = c == null ? "bmp" : "jpg";

            var rp = new ResPath($"{CONS.GenDir}/temp/{Guid.NewGuid()}.{ext}");

            rp.CreateDir();

            if (c != null)
            {
                c.SaveAsJpg(ba, new System.Numerics.Vector2(w, h), req.pixel, rp.fp);
            }
            else
            {
                CEM.SaveRgbaToBmp(ba, w, h, rp.fp);
            }

            return new ScreenshootRes { path = rp.fp };
        }
    }
}
