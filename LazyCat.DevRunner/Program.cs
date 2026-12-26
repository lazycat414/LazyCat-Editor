using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Core.Logger;
using LazyCat.Core.UI;
using LazyCat.EditorImplement;
using LazyCat.Implement;
using LazyCat.Reqs;
using LazyCat.Services;
using LazyCat.Shared;
using Silk.NET.Windowing;
using System.Reflection;

namespace LazyCat.DevRunner
{
    internal class Program
    {
        private static Mutex? _instanceMutex;

        static void Main(string[] args)
        {
            {
                string csproj = args.Length > 0 ? args[0] : "Default";
                string mutexName = SharedCom.GetMutexName(csproj);
                _instanceMutex = new Mutex(true, mutexName, out bool createdNew);
                if (!createdNew) return;
            }

            SharedCom.SetMode(RunningMode.DevPlay);

            LockAssembly();

            LoadConfig(args);

            DI.Reg<ILogger, RemoteLogger>();
            DI.Reg<IRIOHandler, FileIOHandler>();

            SharedCom.DB.Init();

            DI.Reg<IDDSReader, DDSReader>();
            DI.Reg<IMeshReader, MeshReader>();
            DI.Reg<IAudioReader, AudioReader>();
            DI.Reg<IFontHandlerFactory, FTFontHandlerFactory>();

            DI.Reg<IAssetManager, FakeAssetMananger>();
            DI.Reg<ISharedViewFactory, SharedViewFactory>();
            DI.Reg<IGPUInfoReader, StandaloneDXGIGPUInfoReader>();

            DI.Reg<IExReqSet, ExReqSet>();

            DI.Reg<IDXHanderManager, DXHanderManager>();
            DI.RegInstance<ISocketManager>(SocketFactory.Instance);


            DI.Reg<IEditorKeyboard, EditorKeyBoard2>();

            SharedCom.InitTheadPool();

            SharedCom.LoadPlugin();

            // if (!Debugger.IsAttached) Debugger.Launch();

            SharedCom.LoadALC(false);

            SharedCom.ExceptionAndExit();

            SharedCom.RegDI();

            Start();
        }

        static void LoadConfig(string[] args)
        {
            var fi = new FileInfo(args[0]);

            SharedCom.Project = new ProjectInfo
            {
                type = 1,
                csproj = fi.FullName,
                name = Path.GetFileNameWithoutExtension(fi.FullName),
                work_dir = fi.Directory.FullName,
                build_path = args[1]
            };
        }

        static void Start()
        {
            var window = IEM.CreateWindow(true);

            var os_window = IEM.CreateOffscreenWindow(window.GLContext);
            os_window.ClearContext();

            Core.IWindow.Instance = new GLWindow(window, os_window, new System.Numerics.Vector2(window.Size.X, window.Size.Y));

            //init
            {
                window.MakeCurrent();
                Core.IWindow.Instance.BindPresentGI(IEM.InitGI(window, false));
                IEM.InitInputInterface(window);
            }

            SharedCom.ThreadPool.CreateExclusiveThread(() => MainLoop(os_window), "MainLoop");

            var win = Core.IWindow.Instance;

            while (!win.IsClosing)
            {
                if (win.NeedPresent)
                {
                    win.NeedPresent = false;
                    win.DisplayToScreen();
                    win.NeedNewFrame = true;
                    win.SwapBuffers();
                }

                win.DoEvents(false);
            }

            window.IsVisible = false;
        }

        static void MainLoop(Silk.NET.Windowing.IWindow os_window)
        {
            os_window.MakeCurrent();

            IEM.InitAudioInterface();
            IEM.InitGI(os_window, true);

            SocketFactory.Instance.Init();

            SharedCom.InitEngine();

            var win = Core.IWindow.Instance;

            while (!win.IsClosing)
            {
                win.DoEvents(true);

                SharedCom.EngineInstance.Update();
            }

            SocketFactory.Instance.Socket?.Send(new DisConnectNote());
        }

        static readonly List<Assembly> assemblies = [];
        static void LockAssembly()
        {
            assemblies.Add(typeof(GetOpenedSceneReq).Assembly);
        }
    }
}
