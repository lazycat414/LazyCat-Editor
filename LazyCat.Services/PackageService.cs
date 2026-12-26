using LazyCat.Core;
using System;
using System.Collections.Generic;
using System.Text;

namespace LazyCat.Services
{
    /// <summary>
    /// 资产打包与解包核心服务
    /// 统一处理 .package 资源包的导出打包与导入解压
    /// </summary>
    internal static class PackageService
    {
        /// <summary>
        /// 导出指定的资产列表并保存为 .package 文件
        /// </summary>
        public static void Export(string[] files, string exportPath)
        {
            if (files == null || files.Length == 0)
            {
                throw new ArgumentException("Files to export cannot be empty.");
            }

            if (string.IsNullOrEmpty(exportPath))
            {
                throw new ArgumentException("Export path cannot be empty.");
            }

            IResPackager.Instance.Export(exportPath,files);

        }

        /// <summary>
        /// 从 .package 文件解包导入资产
        /// </summary>
        public static void Import(string packagePath, ImportConfig config, string[] files = null)
        {
            if (string.IsNullOrEmpty(packagePath))
            {
                throw new ArgumentException("Package path cannot be empty.");
            }

            if (!File.Exists(packagePath))
            {
                throw new FileNotFoundException($"Package file not found: '{packagePath}'");
            }

            IResPackager.Instance.Import(config, packagePath, files);

       
        }
    }
}
