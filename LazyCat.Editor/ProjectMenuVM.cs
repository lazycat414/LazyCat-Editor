using LazyCat.Editor.Controls;
using LazyCat.EditorImplement;
using LazyCat.Services.Reqs;

namespace LazyCat.Editor
{

    abstract internal class ProjectMenuVM : MenuVM
    {
        public static List<ProjectMenuVM> Create()
        {
            List<ProjectMenuVM> re = new();
            re.Add(new Save());
            re.Add(new Settings());
            re.Add(new ExportProject());
    
            re.Add(new CleanUpRes());

#if DEBUG
            re.Add(new Test());
#endif

            return re;
        }
    }

    internal class ExportProject : ProjectMenuVM
    {
        public override string Header => T(LangKey.Editor_Project_Menu_ExportProject);

        protected override void OnClick(object data)
        {
            var folder = EEM.SelectFolder();

            if (string.IsNullOrEmpty(folder)) return;

            Task.Run(() =>
            {
                ExportHanlder.Instance.Export(folder);
            });
        }
    }

    internal class CleanUpRes : ProjectMenuVM
    {
        public override string Header => 
            T(LangKey.Editor_Project_Menu_CleanUpRes);

        protected override void OnClick(object data)
        {
            EEM.LocalRPC(new RemoveInvalidResourcesReq());
        }
    }


    internal class Settings : ProjectMenuVM
    {
        public override string Header => T(LangKey.Editor_Project_Menu_Settings);

        protected override void OnClick(object data)
        {
            var re = new SettingDialog();
            re.Owner = MainWindow.Instance;
            re.ShowDialog();
        }
    }

    internal class Save : ProjectMenuVM
    {
        public override string Header => T(LangKey.Editor_Project_Menu_Save);

        protected override void OnClick(object data)
        {
            EEM.LocalRPC(new SceneReq { mode = 1, save_all = true });
        }
    }


    internal class Test : ProjectMenuVM
    {
        public override string Header => T(LangKey.Editor_Project_Menu_Test);

        protected override void OnClick(object data)
        {

        }
    }
}
