
using LazyCat.Core;
using static LazyCat.Services.REM;

namespace LazyCat.Services.Reqs
{
    internal class HResourceReq : BaseReqHandler<ResourceReq, ResourceRes>
    {
        private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        protected override ResourceRes OnHandle(ResourceReq req)
        {
            string resRootFp = NormalizePath(new ResPath(CONS.ResDir).fp);

            if (!TryGetUserResPath(req.path, resRootFp, out var rp, out var err))
                return Fail(err);

            var fi = new FileInfo(NormalizePath(rp.fp));

            switch (req.mode)
            {
                case 0:
                    var rid = ResourceCreationService.CreateResource(req.type, new ResPath(req.path));
                    return new ResourceRes { rid = rid };
                case 1: // move
                    {
                        if (!fi.Exists)
                            return Fail($"Source file not found: {fi.FullName}");

                        if (!TryGetUserResPath(req.new_path, resRootFp, out var targetRp, out var targetErr))
                            return Fail(targetErr);

                        string targetFull = NormalizePath(targetRp.fp);
                        if (string.Equals(targetFull, fi.FullName, PathComparison))
                            return Fail("Source and target path are the same");

                        if (File.Exists(targetFull))
                            return Fail($"Target file already exists: {targetFull}");

                        string targetParent = Path.GetDirectoryName(targetFull);
                        if (!string.IsNullOrEmpty(targetParent))
                            Directory.CreateDirectory(targetParent);

                        IAssetManager.Instance.MoveResource(fi.FullName, targetFull);
                        break;
                    }

                case 2: // rename
                    {
                        if (!fi.Exists)
                            return Fail($"Source file not found: {fi.FullName}");

                        if (fi.Directory == null)
                            return Fail("Invalid source file directory");

                        if (string.IsNullOrWhiteSpace(req.new_name))
                            return Fail("new_name is required for rename");

                        if (req.new_name is "." or ".." || req.new_name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                            return Fail($"Invalid file name: {req.new_name}");

                        string targetFull = NormalizePath(Path.Combine(fi.Directory.FullName, req.new_name));
                        if (!IsStrictSubPathOf(targetFull, resRootFp))
                            return Fail($"Forbidden target path: {targetFull}");

                        if (File.Exists(targetFull))
                            return Fail($"Target file already exists: {targetFull}");

                        IAssetManager.Instance.MoveResource(fi.FullName, targetFull);
                        break;
                    }

                case 3: // copy
                    {
                        if (!fi.Exists)
                            return Fail($"Source file not found: {fi.FullName}");

                        if (!TryGetUserResPath(req.new_path, resRootFp, out var targetRp, out var targetErr))
                            return Fail(targetErr);

                        string to = NormalizePath(targetRp.fp);
                        if (string.Equals(to, fi.FullName, PathComparison))
                            return Fail("Source and target path are the same");

                        if (File.Exists(to))
                            return Fail($"Target file already exists: {to}");

                        string targetParent = Path.GetDirectoryName(to);
                        if (!string.IsNullOrEmpty(targetParent))
                            Directory.CreateDirectory(targetParent);

                        IAssetManager.Instance.CopyResource(fi.FullName, to);
                        break;
                    }

                case 4: // del（只允许删除 CONS.ResDir 内部的文件）
                    {
                        if (!fi.Exists)
                            return Fail($"File not found: {fi.FullName}");

                        if (!IsStrictSubPathOf(fi.FullName, resRootFp))
                            return Fail($"Forbidden delete path (must be inside {CONS.ResDir}): {req.path}");

                        if (fi.Extension.Equals(".res", StringComparison.OrdinalIgnoreCase))
                        {
                            var head = CEM.ReadHeader(fi.FullName);
                            IAssetManager.Instance.DeleteRes(head.rid);
                        }

                        if (File.Exists(fi.FullName))
                        {
                            fi.Delete();
                        }

                        break;
                    }

                default:
                    return Fail($"Unsupported mode: {req.mode}");
            }

            return Success();
        }
    }
}
