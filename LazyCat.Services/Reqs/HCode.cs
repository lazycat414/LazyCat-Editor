using System.Text.RegularExpressions;
using LazyCat.Core;

namespace LazyCat.Services.Reqs
{
    internal static class CSPathHelper
    {
        public static string GetSafeCSFilePath(string url)
        {
            if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"无效的 res 路径: {url}");
            }

            if (!url.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"仅支持 .cs 文件: {url}");
            }

            var rootPath = Path.GetFullPath(CEM.ToFilePath("res://"))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(CEM.ToFilePath(url));

            if (!fullPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException($"路径超出项目目录范围: {url}");
            }

            return fullPath;
        }
    }



    internal class HGetCSListReq : BaseReqHandler<GetCSListReq, GetCSListRes>
    {
        protected override GetCSListRes OnHandle(GetCSListReq req)
        {
            var rootPath = CEM.ToFilePath("res://");
            var hasKeyword = !string.IsNullOrWhiteSpace(req.keyword);
            List<string> list = [];

            foreach (var filePath in Directory.EnumerateFiles(rootPath, "*.cs", SearchOption.AllDirectories))
            {
                var relPath = Path.GetRelativePath(rootPath, filePath);
                var segments = relPath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (segments.Any(s =>
                    s.Equals("bin", StringComparison.OrdinalIgnoreCase) ||
                    s.Equals("obj", StringComparison.OrdinalIgnoreCase) ||
                    s.StartsWith('.')))
                {
                    continue;
                }

                var resPath = CEM.ToResPath(filePath);
                if (hasKeyword && !resPath.Contains(req.keyword, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                list.Add(resPath);
            }

            list.Sort(StringComparer.OrdinalIgnoreCase);
            return new GetCSListRes { urls = list.ToArray() };
        }
    }

    internal class HGetCSContentReq : BaseReqHandler<GetCSContentReq, GetCSContentRes>
    {
        protected override GetCSContentRes OnHandle(GetCSContentReq req)
        {
            var filePath = CSPathHelper.GetSafeCSFilePath(req.url);
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"找不到代码文件: {req.url}", filePath);
            }

            return new GetCSContentRes
            {
                content = File.ReadAllText(filePath)
            };
        }
    }


}