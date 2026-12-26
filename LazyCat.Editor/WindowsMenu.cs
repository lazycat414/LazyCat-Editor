using LazyCat.Core;
using LazyCat.Editor.Controls;
using LazyCat.Editor.Controls.SceneTree;

namespace LazyCat.Editor
{
    abstract public class WindowsMenuVM : MenuVM
    {
        public static List<MenuVM> Create()
        {
            List<MenuVM> re = new();

            re.Add(new AnimaTool());
            re.Add(new Plugins());
            re.Add(new GlobalShaderPara());
            re.Add(new Shortcuts());
            re.Add(new ExportRes());
            re.Add(new Texture2DArrayTool());
            re.Add(new FontTool());
            re.Add(new MeshTool());
            re.Add(new SkyBoxTool());
            re.Add(new Doc());

            var tools = Tools();

            if (tools.Children.Count > 0)
            {
                re.Add(tools);
            }

            return re;
        }


        static SubMenuVM Tools()
        {
            ToolMenuVM re = new()
            {
                SubTitle = T(LangKey.Editor_Windows_Menu_Tools),
            };

            var tools= TypeMapper.GetTools();

            foreach(var t in tools)
            {
                var tool = new EditorToolVM
                {
                    header = t.mi.Name,
                    m = t.mi.CreateDelegate<Action>()
                };

                re.Children.Add(tool);
            }

            return re;
        }

    }

    internal class Doc : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Project_Menu_Doc);

        protected override void OnClick(object data)
        {
            HelpDocDialog._Show();
        }
    }

    internal class ExportRes : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Project_Menu_ExportRes);

        protected override void OnClick(object data)
        {
            string sourceFolder = CEM.ToFilePath(CONS.ResDir);
            string[] filterExtensions = new string[] { ".res", ".cs" };

            ExportWindow exportWindow = new ExportWindow(sourceFolder, filterExtensions);
            exportWindow.Owner = Application.Current.MainWindow; // 绑定到主窗口
            exportWindow.ShowDialog();
        }
    }

    class EditorToolVM : WindowsMenuVM
    {
        public override string Header => header;

        public string header;

        public Action m;

        protected override void OnClick(object data)
        {
            m?.DynamicInvoke();
        }
    }

    class ToolMenuVM:SubMenuVM
    {
        public override string Header => T(LangKey.Editor_Windows_Menu_Tools);   
    }

    internal class GlobalShaderPara : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Windows_Menu_GlobalParaDialog);

        protected override void OnClick(object data)
        {
            GlobalParaDialog dia = new GlobalParaDialog();

            dia.Owner = MainWindow.Instance;
            dia.WindowStartupLocation = System.Windows.WindowStartupLocation.CenterOwner;
            dia.ShowDialog();
        }
    }

    internal class MeshTool : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Windows_Menu_MeshTool);

        protected override void OnClick(object data)
        {
            MeshImportDialog s = new MeshImportDialog();
            s.Owner = MainWindow.Instance;
            s.Show();
        }
    }

    internal class FontTool : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Windows_Menu_FontTool);

        protected override void OnClick(object data)
        {
            FontImportDialog s = new FontImportDialog();
            s.Owner = MainWindow.Instance;
            s.Show();
        }
    }

    internal class SkyBoxTool : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Windows_Menu_SkyBoxTool);

        protected override void OnClick(object data)
        {
            SkyboxComposerWindow s = new SkyboxComposerWindow();
            s.Owner = MainWindow.Instance;
            s.Show();
        }
    }

    internal class Plugins : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Windows_Menu_Plugins);

        protected override void OnClick(object data)
        {
            PluginDialog s = new PluginDialog();
            s.Owner = MainWindow.Instance;
            s.Show();
        }
    }

    internal class Shortcuts : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Windows_Menu_Shortcuts);

        protected override void OnClick(object data)
        {
            var s = new ShortcutDialog();
            s.Owner = MainWindow.Instance;
            s.Show();
        }
    }


    internal class AnimaTool : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Windows_Menu_AnimaTool);

        protected override void OnClick(object data)
        {
           // MainWindow.Instance.animation_panel.Show();

            MainWindow.Instance.dockingManager.Show("anima_tool", true);
        }
    }

    internal class Texture2DArrayTool : WindowsMenuVM
    {
        public override string Header => T(LangKey.Editor_Windows_Texture2DArrayTool);

        protected override void OnClick(object data)
        {
            TextureArrayComposerWindow s = new TextureArrayComposerWindow();
            s.Owner = MainWindow.Instance;
            s.Show();
        }
    }


}
