using LazyCat.Core;
using LazyCat.Graphic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Path = System.IO.Path;

namespace LazyCat.Editor.Controls.FileTree
{
    abstract public class FileMenuVM : MenuVM
    {

        public static List<FileMenuVM> Create()
        {
            List<FileMenuVM> re = new();
            re.Add(new NewFolder());
            re.Add(new NewRes());

            re.Add(new NewRenderShaderScript());
            re.Add(new NewUIShaderScript());
            re.Add(new NewComputeShaderScript());
            re.Add(new NewFullScreenShaderScript());
            re.Add(new NewScript());
            re.Add(new OpenFolder());
            re.Add(new Rename());
            re.Add(new DeleRes());
            return re;
        }
    }

    internal class Rename : FileMenuVM
    {
        public override string Header => 
            T(LangKey.Editor_FTM_Rename); //"重命名";

        public override Visibility Visible
        {
            get
            {
                if (Data is FileHierarchyNode)
                {
                    return Visibility.Visible;
                }

                return Visibility.Collapsed;
            }
        }

        protected override void OnClick(object data)
        {
            if (data is FileHierarchyNode fn)
            {
                var new_name = EEM.ReNameRes(fn);

     
            }
        }
    
    }


    internal class OpenFolder : FileMenuVM
    {
        public override string Header => T(LangKey.Editor_FTM_OpenFloder);

        public override Visibility Visible
        {
            get
            {
                if (Data is FileHierarchyNode fn) return Visibility.Visible;

                return Visibility.Collapsed;
            }
        }

        protected override void OnClick(object data)
        {
            if (data is FileHierarchyNode fn)
            {
                var path = fn.IsDir? fn.DirectoryInfo.FullName: fn.FileInfo.FullName;

                if (string.IsNullOrEmpty(path) || (!File.Exists(path) && !Directory.Exists(path)))
                {
                    return;
                }

                string argument = $"/select,\"{path}\"";

                Process.Start("explorer.exe", argument);
            }
        }
    }
    internal class NewFolder : FileMenuVM
    {
        public override string Header => T(LangKey.Editor_FTM_NewFloder);

        public override Visibility Visible
        {
            get
            {
                if (Data == null) return Visibility.Visible;

                if (Data is FileHierarchyNode fn && fn.IsDir) return Visibility.Visible;

                return Visibility.Collapsed;
            }
        }

        protected override void OnClick(object data)
        {
            string parentPath = null;

            if (data == null)
            {
                var rp = new ResPath(CONS.ResDir);
                parentPath = rp.fp;
            }
            else if (data is FileHierarchyNode fn && fn.IsDir)
            {
                parentPath = fn.DirectoryInfo.FullName;
            }

            // 如果获取到了有效的父级路径
            if (!string.IsNullOrEmpty(parentPath))
            {
                try
                {
                    if (data is FileHierarchyNode fn && fn.IsDir)
                    {
                        EditorShared.EventBus.Publish(new ExpandEvent { n = fn });
                    }

                    // 获取不重复的可用路径
                    string targetPath = CEM.GetUniqueDirectoryPath(parentPath, "新建文件夹");

                    // 直接创建文件夹（Directory.CreateDirectory 在目录不存在时会自动创建）
                    var di = Directory.CreateDirectory(targetPath);

                    EditorShared.last_new_res_name = di.Name;
                }
                catch (Exception ex)
                {
                    ILogger.GlobalLogger.Error(ex, 154);
                }
            }
        }


    }

    internal class DeleRes : FileMenuVM
    {
        public override Visibility Visible
        { 
            get
            {
                if (Data is FileHierarchyNode)
                {
                    return Visibility.Visible;
                }

                return Visibility.Collapsed;
            }
        }

        public override string Header => T(LangKey.Editor_FTM_DeleRes);

        protected override void OnClick(object data)
        {
            if (data is FileHierarchyNode fn)
            {
                if (!EEM.DeleteWarn()) return;

                EEM.DeleteRes(fn);
            }        
        }
    }

    internal class NewRes : FileMenuVM
    {
        public override string Header => T(LangKey.Editor_FTM_NewRes);

        public override Visibility Visible => Visibility.Visible;

        protected override void OnClick(object _data)
        {
            string dir;

            if (_data is FileHierarchyNode data)
            {
                dir = data.IsDir ? data.DirectoryInfo.FullName : data.FileInfo.Directory.FullName;
            }
            else
            {
                dir = CEM.ToFilePath(CONS.ResDir);
            }

            ResourceDialog dia = new ResourceDialog();
            dia.Owner = MainWindow.Instance;

            if (dia.ShowDialog()==true)
            {
                if(!string.IsNullOrEmpty(dia.SelectedResourceType))
                {
                    var Prefix = dia.SelectedResourceType;

                    var name = $"{Prefix}.res";

                    for (int i = 1; i < 100; i++)
                    {
                        if (File.Exists(Path.Combine(dir, name)) == false) break;

                        name = $"{Prefix}{i}.res";
                    }

                    if (_data is FileHierarchyNode fn && fn.IsDir)
                    {
                        EditorShared.EventBus.Publish(new ExpandEvent { n = fn });
                    }

                    //SharedCom.CMD(new CreateResourceCMD { res_path = new ResPath(dir, name), type = dia.SelectedResourceType });
                    EEM.LocalRPC(new ResourceReq { mode=0, path = Path.Combine(dir, name), type = dia.SelectedResourceType });

                    EditorShared.last_new_res_name= name;
                }
            }
            
        }
    }


    abstract internal class CreateResBase : FileMenuVM
    {
        public override Visibility Visible =>  Visibility.Visible ;

        abstract protected string Prefix { get; }

        abstract protected string Type { get; }

        abstract protected string Ext { get; }

        protected override void OnClick(object _data)
        {
            string dir;

            if (_data is FileHierarchyNode data)
            {
                dir = data.IsDir ? data.DirectoryInfo.FullName : data.FileInfo.Directory.FullName;
            }
            else
            {
                dir = CEM.ToFilePath(CONS.ResDir);
            }

            var name = $"{Prefix}.{Ext}";

            for (int i = 1; i < 100; i++)
            {
                if (File.Exists(Path.Combine(dir, name)) == false) break;

                name = $"{Prefix}{i}.{Ext}";
            }

            if (_data is FileHierarchyNode fn && fn.IsDir)
            {
                EditorShared.EventBus.Publish(new ExpandEvent { n = fn });
            }


            //SharedCom.CMD(new CreateResourceCMD { res_path = new ResPath(dir, name), type = Type });
            EEM.LocalRPC(new ResourceReq { mode = 0, path = Path.Combine(dir, name), type = Type });

            EditorShared.last_new_res_name = name;
        }
    }

    internal class NewFullScreenShaderScript : CreateResBase
    {
        public override string Header => T(LangKey.Editor_FTM_NewFullScreenShaderScript);

        protected override string Prefix => "NewFullScreenShaderScript";

        protected override string Type => TypeMapper.Map<FullScreenShaderScript>();

        protected override string Ext => "cs";
    }


    internal class NewScript : CreateResBase
    {
        public override string Header => T(LangKey.Editor_FTM_NewScript);

        protected override string Prefix => "NewScript";

        protected override string Type => TypeMapper.Map<Script>();

        protected override string Ext => "cs";
    }


    internal class NewUIShaderScript : CreateResBase
    {
        public override string Header => T(LangKey.Editor_FTM_NewUIShaderScript);

        protected override string Prefix => "NewUIShaderScript";

        protected override string Type => TypeMapper.Map<UIShaderScript>();

        protected override string Ext => "cs";
    }


    internal class NewRenderShaderScript : CreateResBase
    {
        public override string Header => T(LangKey.Editor_FTM_NewRenderShaderScript);

        protected override string Prefix => "NewShaderScript";

        protected override string Type => TypeMapper.Map<RenderShaderScript>();

        protected override string Ext => "cs";
    }




    internal class NewComputeShaderScript : CreateResBase
    {
        public override string Header => T(LangKey.Editor_FTM_NewComputeShaderScript);

        protected override string Prefix => "NewComputeShaderScript";

        protected override string Type => TypeMapper.Map<ComputeShaderScript>();

        protected override string Ext => "cs";
    }


}
