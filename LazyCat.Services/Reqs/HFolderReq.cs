
using static LazyCat.Services.REM;
using LazyCat.Core;

namespace LazyCat.Services.Reqs
{
    internal class HFolderReq : BaseReqHandler<FolderReq>
    {
   
        protected override BaseRes OnHandle(FolderReq req)
        {
            string resRootFp = NormalizePath(new ResPath(CONS.ResDir).fp);

            if (!TryGetUserResPath(req.path, resRootFp, out var rp, out var err))
                return Fail(err);

            var di = new DirectoryInfo(NormalizePath(rp.fp));

            switch (req.mode)
            {
                case 0: // create
                    {
                        if (di.Exists)
                            return Fail($"{di.FullName} already exists");

                        Directory.CreateDirectory(di.FullName);
                        break;
                    }

                case 1: // move
                    {
                        if (!di.Exists)
                            return Fail($"Source folder not found: {di.FullName}");

                        if (!TryGetUserResPath(req.new_path, resRootFp, out var targetRp, out var targetErr))
                            return Fail(targetErr);

                        string targetFull = NormalizePath(targetRp.fp);
                        if (Directory.Exists(targetFull))
                            return Fail($"Target folder already exists: {targetFull}");

                        // 防止移动到自身或自身子目录下
                        string srcWithSep = di.FullName + Path.DirectorySeparatorChar;
                        if (string.Equals(targetFull, di.FullName, PathComparison) ||
                            targetFull.StartsWith(srcWithSep, PathComparison))
                        {
                            return Fail("Cannot move folder into itself or its subdirectory");
                        }

                        string targetParent = Path.GetDirectoryName(targetFull);
                        if (!string.IsNullOrEmpty(targetParent))
                            Directory.CreateDirectory(targetParent);

                        IAssetManager.Instance.MoveFolder(di.FullName, targetFull,false);
                        break;
                    }

                case 2: // rename
                    {
                        if (!di.Exists)
                            return Fail($"Source folder not found: {di.FullName}");

                        if (di.Parent == null)
                            return Fail("Cannot rename root folder");

                        if (string.IsNullOrWhiteSpace(req.new_name))
                            return Fail("new_name is required for rename");

                        if (req.new_name is "." or ".." || req.new_name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                            return Fail($"Invalid folder name: {req.new_name}");

                        string targetFull = NormalizePath(Path.Combine(di.Parent.FullName, req.new_name));
                        if (!IsStrictSubPathOf(targetFull, resRootFp))
                            return Fail($"Forbidden target path: {targetFull}");

                        if (Directory.Exists(targetFull))
                            return Fail($"Target folder already exists: {targetFull}");

                        IAssetManager.Instance.MoveFolder(di.FullName, targetFull,true);
                        break;
                    }

                case 3: // copy
                    {
                        if (!di.Exists)
                            return Fail($"Source folder not found: {di.FullName}");

                        if (!TryGetUserResPath(req.new_path, resRootFp, out var targetRp, out var targetErr))
                            return Fail(targetErr);

                        string to = NormalizePath(targetRp.fp);
                        if (Directory.Exists(to))
                            return Fail($"Target folder already exists: {to}");

                        // 防止复制到自身或自身子目录下
                        string srcWithSep = di.FullName + Path.DirectorySeparatorChar;
                        if (string.Equals(to, di.FullName, PathComparison) ||
                            to.StartsWith(srcWithSep, PathComparison))
                        {
                            return Fail("Cannot copy folder into itself or its subdirectory");
                        }

                        string targetParent = Path.GetDirectoryName(to);
                        if (!string.IsNullOrEmpty(targetParent))
                            Directory.CreateDirectory(targetParent);

                        IAssetManager.Instance.CopyFolder(di.FullName, to);
                        break;
                    }

                case 4: // del（只允许删除 CONS.ResDir 内部的子文件夹）
                    {
                        if (!di.Exists)
                            return Fail($"Folder not found: {di.FullName}");

                        if (!IsStrictSubPathOf(di.FullName, resRootFp))
                            return Fail($"Forbidden delete path (must be inside {CONS.ResDir}): {req.path}");

                        foreach (var f in di.GetFiles("*.res", SearchOption.AllDirectories))
                        {
                            try
                            {
                                var head = CEM.ReadHeader(f.FullName);
                                IAssetManager.Instance.DeleteRes(head.rid);
                            }
                            catch (Exception ex)
                            {
                                ILogger.GlobalLogger.Error(ex, 0);
                            }
                        }

                        di.Delete(true);
                        break;
                    }

                default:
                    return Fail($"Unsupported mode: {req.mode}");
            }

            return Success();
        }

  
    }


}