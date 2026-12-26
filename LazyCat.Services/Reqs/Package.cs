using LazyCat.Core;

namespace LazyCat.Services.Reqs
{
  

    internal class HPackageReq : BaseReqHandler<PackageReq>
    {
        protected override BaseRes OnHandle(PackageReq cmd)
        {
            if (cmd.mode == 0)
            {
                PackageService.Export(cmd.files, cmd.export_path);

                return Success();
            }
            else if (cmd.mode == 1)
            {
                PackageService.Import(cmd.package_path, cmd.config, cmd.files);

                return Success();
            }

            return Fail(REM.UnsupportedMode(cmd.mode));
        }
    }
}
