using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Settings;
using LazyCat.Shared;
using Microsoft.NET.HostModel.AppHost;
using System.Diagnostics;
using System.IO.Compression;
using System.Text;

namespace LazyCat.EditorImplement
{
    internal class ExportHanlder
    {

        public static readonly ExportHanlder Instance = new ExportHanlder();

        static CompressionLevel CLevel = CompressionLevel.Optimal;

        public void Export(string folder)
        {

            try
            {
                var set = MDB.Instance.Settings.Get<ProjectSetting>();

                CLevel = set.ResourceCompress switch
                {
                    CompressLevel.Fast => CompressionLevel.Fastest,
                    CompressLevel.High => CompressionLevel.SmallestSize,
                    _ => CompressionLevel.Optimal
                };

                var path = Path.Combine(folder, "Project");

                if (Directory.Exists(path) == false)
                {
                    Directory.CreateDirectory(path);
                }

                if (Build(path, set.BuildMode == BuildMode.Release) == false) return;

                GenRes(folder);

                UnzipToDirectory(folder);

                CreateConfig(folder);

                CreateHost(folder);
            }
            finally
            {
                ProgressManager.Instance.ExportProject = ProgressInfo.Empty;
            }

        }

        public static void UnzipToDirectory(string extractPath, bool overwrite = true)
        {
            var zipPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Runner.zip");

            // 1. 检查 Zip 文件是否存在
            if (!File.Exists(zipPath))
            {
                throw new FileNotFoundException($"找不到指定的 Zip 文件: {zipPath}");
            }

            // 2. 如果目标文件夹不存在，该方法会自动创建
            // 在 .NET Core / .NET 5+ 中，ExtractToDirectory 有直接支持覆盖的重载
            try
            {
                ZipFile.ExtractToDirectory(zipPath, extractPath, overwrite);
            }
            catch (IOException ex) when (!overwrite)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw;
            }
        }

        static void GenRes(string folder)
        {
            string zip = Path.Combine(folder, "Resources");

            if (File.Exists(zip)) File.Delete(zip);

            using var fs = new FileStream(zip, FileMode.CreateNew);
            using var archive = new ZipArchive(fs, ZipArchiveMode.Create);

            var all = SharedCom.DB.Resource.GetAll();

            var total = all.Length + 1;

            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];

                ProgressManager.Instance.ExportProject = new(i, total);

                if (r.state != ResourceState.Normal) continue;

                if (r.ID.IsBuiltIn) continue;

                var rd = new ResDto(r);

                if (File.Exists(rd.rdata.fp))
                {
                    var en = rd.rdata.rp.Substring(6);

                    archive.AddFileToZip(rd.rdata.fp, en, CLevel);
                }

                if (File.Exists(rd.imported.fp))
                {
                    var en = rd.imported.rp.Substring(6);

                    archive.AddFileToZip(rd.imported.fp, en, CLevel);
                }
            }

            {
                var data = SharedCom.DB.GlobalShaderPara.GetData();
                var json = CEM.Serialize(data);

                ResPath path = new ResPath(GetSavePath(nameof(GlobalShaderPara)));

                var en = path.rp.Substring(6);

                archive.WriteString(json, en);
            }

            {
                foreach (var s in SharedCom.DB.Settings.GetAll())
                {
                    ResPath path = new ResPath(GetSettingPath(s.name));

                    var en = path.rp.Substring(6);

                    var json = CEM.Serialize(s);

                    archive.WriteString(json, en);
                }
            }

            ProgressManager.Instance.ExportProject = new(total - 1, total);

            {
                var fp = CEM.ToFilePath(CONS.RawFileDir);
                AddFolderToZip(archive, fs, fp, "RawFile");
            }
        }

        static string GetSavePath(string name)
        {
            return $"res://{name}.json";
        }

        static string GetSettingPath(string name) => $"res://.Setting/{name}.json";

        static void CreateHost(string folder)
        {
            var p = SharedCom.Project;

            var name = p.name;

            var host = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "apphost.exe");

            HostWriter.CreateAppHost(
               appHostSourceFilePath: host,
               appHostDestinationFilePath: Path.Combine(folder, $"{name}.exe"),
               appBinaryFilePath: "Runner/LazyCat.Runner.dll",
               windowsGraphicalUserInterface: true,
               assemblyToCopyResorcesFrom: Path.Combine(folder, "Project", $"{name}.dll")
           );
        }


        static void CreateConfig(string folder)
        {
            string path = Path.Combine(folder, "Config.json");

            RunnerConfig cfg = new RunnerConfig()
            {
                log_level = 3,
                project = SharedCom.Project.name
            };

            var json = CEM.Serialize(cfg);

            File.WriteAllText(path, json);
        }


        static void AddFolderToZip(ZipArchive archive, Stream s, string sourceFolder, string folderNameInZip)
        {
            DirectoryInfo di = new DirectoryInfo(sourceFolder);
            // 获取所有文件，包括子文件夹中的文件
            foreach (FileInfo file in di.GetFiles("*", SearchOption.AllDirectories))
            {
                // 计算相对路径，以保持 ZIP 内部的层级结构
                // 例如：C:\MyFolder\Sub\file.txt -> Sub/file.txt
                string relativePath = Path.GetRelativePath(di.FullName, file.FullName);

                // 如果指定了文件夹前缀，则拼接到前面
                string entryName = string.IsNullOrEmpty(folderNameInZip)
                                   ? relativePath
                                   : Path.Combine(folderNameInZip, relativePath);

                // 替换反斜杠为 ZIP 标准的正斜杠
                entryName = entryName.Replace("\\", "/");

                archive.AddFileToZip(file.FullName, entryName, CLevel);
            }
        }

        static bool Build(string path, bool isRelease)
        {
            ProgressManager.Instance.ExportProject = new(0, 1);

            var p = SharedCom.Project;
            string config = isRelease ? "Release" : "Debug";

            string iconPath = null;

            if (!string.IsNullOrEmpty(MDB.Instance.Settings.Get<ProjectSetting>().AppIcon))
            {
                var t = CEM.ToFilePath(MDB.Instance.Settings.Get<ProjectSetting>().AppIcon);

                if (File.Exists(t))
                {
                    iconPath = t;
                }
            }

            string args = $"build \"{p.csproj}\" -c {config} --no-incremental -o \"{path}\"";
            args += $" -p:Product=\"{p.name}\"" +
                    $" -p:AssemblyTitle=\"{p.name}\"";

            if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
            {
                args += $" -p:ApplicationIcon=\"{Path.GetFullPath(iconPath)}\"";
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = args,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
                StandardErrorEncoding = System.Text.Encoding.UTF8,
            };

            using var process = Process.Start(startInfo)!;

            // 并行读取 stdout 和 stderr，防止缓冲区满导致死锁
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();

            Task.WaitAll(outputTask, errorTask);
            process.WaitForExit();

            string output = outputTask.Result;
            string error = errorTask.Result;

            // 必须用 ExitCode 判断是否编译成功
            if (process.ExitCode != 0)
            {
                string msg = string.IsNullOrWhiteSpace(error) ? output : $"{output}\n{error}";
                ILogger.GlobalLogger.Error(msg, 0);
                return false;
            }

            ILogger.GlobalLogger.Info(output);
            return true;
        }
    }
}
