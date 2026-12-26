using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.Settings;
using LazyCat.Editor.Controls;
using LazyCat.Editor.Imp;
using LazyCat.Editor.ViewModel;
using LazyCat.Graphic;
using LazyCat.Implement;
using LazyCat.Interop;
using LazyCat.Shared;
using Silk.NET.Windowing;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;


namespace LazyCat.Editor
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : System.Windows.Window,
        IEventHandler<EngineInited>,
        IEventHandler<OpenAnimationEditor>,
        IEventHandler<ShowInspectorEvent>,
        IEventHandler<TickEvent>
    {
        public static MainWindow Instance { get; private set; }

        public MainWindow()
        {
            Instance = this;

            InitializeComponent();

            SourceInitialized += MainWindow_SourceInitialized;
        }


        private void MainWindow_SourceInitialized(object? sender, EventArgs e)
        {
            Inspector.Slot = 0;
            Inspector2.Slot = 1;

            dockingManager.Show("anima_tool", false);
            dockingManager.Show("inspector2", false);

            EditorShared.file_tree = FileHierarchyTree;

            EditorShared.EventBus.Reg(this);

            OnInit();

            AssetProgressManager.Instance.StartMonitoring();

            SharedCom.ThreadPool.CreateExclusiveThread(Tick, "Tick");
        }

        readonly TimeLimitedActionHandler tlah_tick = new(8.33f);

        bool stop = false;

        void Tick()
        {
            while (!stop)
            {
                if (tlah_tick)
                {
                    Dispatcher.Invoke(() =>
                    {
                        EditorShared.EventBus.Publish(new TickEvent { });
                    });
                }
                else
                {
                    Thread.Sleep(1);
                }
            }
        }

        void InitSceneViewer()
        {
            EditorShared.editor_main_d3dimage = new D3DImage();
            EditorShared.res_preview_d3dimage = new D3DImage();
            SceneEditor.D3DRenderTarget.Source = EditorShared.editor_main_d3dimage;
            EditorShared.WindowInteropHelperHandle = new WindowInteropHelper(this).Handle;
        }

        void EditorConfig()
        {
            var ws = CEM.GetWindowsSize();

            // 1. 以当前 MainLoop 已激活的 OpenGL 上下文为基准，解析目标 GPU 的 LUID
            var gpuPlan = GpuAdapterResolver.ResolveForCurrentOpenGL();
            ILogger.GlobalLogger.Debug($"[GPU 选卡] {gpuPlan.Summary}");

            // 2. 使用同一 LUID 初始化 D3D11 + D3D9Ex
            DXHanderManager.Instance.Init(EditorShared.WindowInteropHelperHandle, gpuPlan.Luid);

            SharedTextureInfo editor_view_shared_tex = IDXHanderManager.Instance.GetDXHander().CreateSharedTexture((int)ws.X, (int)ws.Y);
            {
                Dispatcher.Invoke(() =>
                {
                    EditorShared.editor_main_d3dimage.Lock();
                    EditorShared.editor_main_d3dimage.SetBackBuffer(D3DResourceType.IDirect3DSurface9, editor_view_shared_tex.d9_surface);
                    EditorShared.editor_main_d3dimage.Unlock();
                });
            }

            SharedTextureInfo res_preview_view_tex = IDXHanderManager.Instance.GetDXHander().CreateSharedTexture(CONS.ResPreviewSize, CONS.ResPreviewSize);
            {
                Dispatcher.Invoke(() =>
                {
                    EditorShared.res_preview_d3dimage.Lock();
                    EditorShared.res_preview_d3dimage.SetBackBuffer(D3DResourceType.IDirect3DSurface9, res_preview_view_tex.d9_surface);
                    EditorShared.res_preview_d3dimage.Unlock();
                });
            }

            {
                EditorShared.editor_main_view = ISharedViewFactory.Instance.Create(editor_view_shared_tex);

                EditorShared.res_preview_view = ISharedViewFactory.Instance.Create(res_preview_view_tex);

                SharedCom.SetSharedView(EditorShared.editor_main_view, EditorShared.res_preview_view);
            }

            EditorShared.loopHandler = new LoopHandler(EditorShared.editor_main_d3dimage, EditorShared.res_preview_d3dimage, Dispatcher);

            EditorShared.dc2 = new DX11Context(IDXHanderManager.Instance.GetDXHander().DXDevice.Adapter);

            SharedCom.D11Device2 = EditorShared.dc2.GetPtr();
            SharedCom.D11Device = editor_view_shared_tex.d11_device;

            // 3. 验证最终落卡结果（OpenGL / d11_device / D11Device2 / d9_surface）
            var report = LazyCat.EditorImplement.GpuDiagnosticTool.InspectAndLog(
                wpfHwnd: EditorShared.WindowInteropHelperHandle,
                glHwnd: Core.IWindow.Instance.HWND,
                d3d11DevicePtr: editor_view_shared_tex.d11_device,
                d3d11Device2Ptr: SharedCom.D11Device2,
                d3d9SurfacePtr: editor_view_shared_tex.d9_surface);

            ILogger.GlobalLogger.Debug(report);
        }

        void WindowLoop()
        {
            var window = IEM.CreateWindow(false);

            var os_window = IEM.CreateOffscreenWindow(window.GLContext);
            os_window.ClearContext();

            Core.IWindow.Instance = new GLWindow(window, os_window, new System.Numerics.Vector2(window.Size.X, window.Size.Y));

            GI gi;

            //init
            {
                window.MakeCurrent();
                gi = IEM.InitGI(window, false);
                Core.IWindow.Instance.BindPresentGI(gi);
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
        }

        void MainLoop(Silk.NET.Windowing.IWindow os_window)
        {
            os_window.MakeCurrent();

            IEM.InitAudioInterface();
            IEM.InitGI(os_window, true);

            EditorConfig();

            SharedCom.InitEngine();

            var win = Core.IWindow.Instance;

            while (!win.IsClosing)
            {
                win.DoEvents(true);

                SharedCom.EngineInstance.Update();
            }
        }

        void OnInit()
        {
            SharedCom.InitTheadPool();

            InitSceneViewer();

            SharedCom.ThreadPool.CreateExclusiveThread(WindowLoop, nameof(WindowLoop));
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            stop = true;

            EditorShared.loopHandler.Dispose();

            SharedCom.ThreadPool.Dispose();

            EngineInstance.OnClose();

            SceneEditor.OnClose();

            base.OnClosing(e);
        }

        private void dockingManager_Drop(object sender, DragEventArgs e)
        {
            EEM.DropAction(e);
        }

        void IEventHandler<EngineInited>.Handle(EngineInited e)
        {
            if (e.engine_instance_id != SharedCom.EngineInstanceID) return;

            EditorStateHandler.Instance.Load();

            EEM.LoadEditorState();
        }

        void IEventHandler<OpenAnimationEditor>.Handle(OpenAnimationEditor e)
        {
            dockingManager.Show("anima_tool", true);
        }

        private void GlobalKeyHandle(object sender, System.Windows.Input.KeyEventArgs e)
        {
            GlobalKeyHandler.GlobalKeyHandle(SceneEditor.SelectedViewport?.SceneID, sender, e);
        }

        ContextMenu _ProjectMenu;

        private void ProjectMenu(object sender, RoutedEventArgs e)
        {
            var tb = sender as FrameworkElement;

            _ProjectMenu ??= EEM.CreateMenu(ProjectMenuVM.Create());

            tb.ContextMenu = _ProjectMenu;
            tb.ContextMenu.PlacementTarget = tb;
            tb.ContextMenu.IsOpen = true;
        }

        ContextMenu _WindowsMenu;

        private void WindowsMenu(object sender, RoutedEventArgs e)
        {
            var tb = sender as FrameworkElement;

            _WindowsMenu ??= EEM.CreateMenu(WindowsMenuVM.Create());

            tb.ContextMenu = _WindowsMenu;
            tb.ContextMenu.PlacementTarget = tb;
            tb.ContextMenu.IsOpen = true;
        }

        private void Build(object sender, RoutedEventArgs e)
        {
            EEM.Build(false);
        }



        private void Play(object sender, RoutedEventArgs e)
        {
            EditorShared.EventBus.Publish(new BeforeRunInstance());

            var cmd = new SceneReq { mode = 1, save_all = true };

            cmd.LocalRPCAndWait();

            var s = DB.Settings.Get<UserHabitsSetting>();

            if (s.BuildWhenPlay)
            {
                EEM.Build(true);
            }
            else
            {
                EEM.RunInstance();
            }
        }

        private void MinimizeWindow(object sender, RoutedEventArgs e)
        {
            SystemCommands.MinimizeWindow(this);
        }

        private void MaximizeRestoreWindow(object sender, RoutedEventArgs e)
        {
            if (WindowState == System.Windows.WindowState.Maximized)
                SystemCommands.RestoreWindow(this);
            else
                SystemCommands.MaximizeWindow(this);
        }

        private void CloseWindow(object sender, RoutedEventArgs e)
        {
            SystemCommands.CloseWindow(this);
        }

        void IEventHandler<ShowInspectorEvent>.Handle(ShowInspectorEvent e)
        {
            if (e.slot == 0)
            {
                dockingManager.Show("inspector", true);
            }
            else if (e.slot == 1)
            {
                dockingManager.Show("inspector2", true);
            }
        }

        void IEventHandler<TickEvent>.Handle(TickEvent e)
        {
            ResourceType[] types = [ResourceType.Material, ResourceType.Mesh];

            if (Inspector.Target is ResVM vm1 && Inspector2.Target is ResVM vm2)
            {
                if (types.Contains(vm1.Type) && types.Contains(vm2.Type))
                {
                    dockingManager.Show("inspector2", false);
                }
            }

            if (Inspector2.Target == null)
            {
                dockingManager.Show("inspector2", false);
            }
        }
    }
}