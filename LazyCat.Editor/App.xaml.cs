using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Core.Logger;
using LazyCat.Core.UI;
using LazyCat.Editor.Imp;
using LazyCat.EditorImplement;
using LazyCat.Implement;
using LazyCat.Services;
using LazyCat.Shared;
using System.IO;
using System.Windows;

namespace LazyCat.Editor
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // Debugger.Launch();

            if (!SingleInstanceManager.TryAcquire())
            {
                Shutdown();
                return;
            }

            if (e.Args.Length > 0)
            {
                var path = e.Args[0];

                var fi = new FileInfo(path);

                SharedCom.Project = new ProjectInfo
                {
                    csproj = fi.FullName,
                    name = Path.GetFileNameWithoutExtension(fi.FullName),
                    work_dir = fi.Directory.FullName
                };
            }

            base.OnStartup(e);

            SharedCom.SetMode(RunningMode.Editor);

            DI.Reg<ILogger, MemoryLogger3>();
            DI.Reg<IRIOHandler, FileIOHandler>();

            DB.Init();

            DI.Reg<IDDSReader, DDSReader>();
            DI.Reg<IMeshReader, MeshReader>();
            DI.Reg<IAudioReader, AudioReader>();
            DI.Reg<IFontHandlerFactory, FTFontHandlerFactory>();

            DI.Reg<IResPackager, ResPackager>();
            DI.Reg<IMeshImporter, MeshImporter>();
            DI.Reg<IAudioImporter, AudioImporter>();
            DI.Reg<IImageImporter, ImageImporter>();
            DI.Reg<IAssetManager, AssetMananger>();
            DI.Reg<ISharedViewFactory, SharedViewFactory>();
            DI.Reg<IEditorViewUpdater, EditorViewUpdater>();
            DI.Reg<IGPUInfoReader, StandaloneDXGIGPUInfoReader>();
            DI.Reg<ILogFileFlusher,LogFileFlusher>();
            DI.Reg<IVideoReader, FFmpegVideoReader>();

            DI.Reg<IEditorKeyboard, EditorKeyBoard2>();
            DI.Reg<IExReqSet, ExReqSet>();

            DI.RegInstance<ISocketManager>(SocketManager.Instance);
            DI.RegInstance<IDXHanderManager>(DXHanderManager.Instance);
            DI.RegInstance<IYamlSerializer>(YamlSerializer.Instance);

            DI.Reg<IImageCompressor, ImageCompressor>();

            IAssetManager.Instance.Init();
            ILogFileFlusher.Instance.Init();

            if (IAssetManager.Instance is IEventHandler eh) 
                EditorShared.EventBus.Reg(eh);

            FileWatcher.Init();

            if (EventWaitHandle.TryOpenExisting("LazyCat_Editor_Ready_Signal", out var readyEvent))
            {
                readyEvent.Set();
            }

            EEM.CleanTemp();

            SharedCom.LoadPlugin();

            var build_re = EEM.BuildProject();

            if (build_re.success)
            {
                var p = SharedCom.Project;
                p.build_path = build_re.path;
                SharedCom.Project = p;
                SharedCom.LoadALC(false);
            }

            //Exception and Exit
            {
                this.DispatcherUnhandledException += (s, args) =>
                {
                    ILogger.GlobalLogger.Error(args.Exception, 10000);
                    args.Handled = true;
                };

                SharedCom.ExceptionAndExit();
            }

            SharedCom.RegDI();

            SharedCom.LoadDoc();

        } 


    }

 

}
