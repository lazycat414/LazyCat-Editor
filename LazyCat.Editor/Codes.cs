using AvalonDock;
using AvalonDock.Layout;
using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Dto;
using LazyCat.Core.Net;
using LazyCat.Editor.Controls;
using LazyCat.Editor.Imp;
using LazyCat.Editor.ViewModel;
using LazyCat.EditorImplement;
using LazyCat.Net;
using LazyCat.Services.Reqs;
using LazyCat.Shared;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using CKey = LazyCat.Core.Key;
using Path = System.IO.Path;
using SKey = System.Windows.Input.Key;

namespace LazyCat.Editor
{

    internal interface IHandlePaste
    {
        void OnPaste(object[] copy_source, KeyEventArgs e);

        object[] OnCopy(KeyEventArgs e);
    }

    internal interface IAdaptiveControlCompatible
    {
        Visibility Removeable { get; }

        Visibility Cloneable { get; }

        ICommand RemoveCommand { get; }

        ICommand CopyCommand { get; }
    }



    internal class ClickDeterminer
    {

        public ClickDeterminer()
        {
            Limit = new Vector2((float)SystemParameters.MinimumHorizontalDragDistance, (float)SystemParameters.MinimumVerticalDragDistance);
        }

        public ClickDeterminer(Vector2 limit)
        {
            Limit = limit;
        }

        public readonly Vector2 Limit;

        Vector2 _startPoint;

        bool _isDragging;

        public bool IsDragging => _isDragging;

        public void OnMouseDown(Vector2 v)
        {
            _startPoint = v;
            _isDragging = true;
        }

        public void OnMouseDown(MouseEventArgs v) => OnMouseDown(v.GetPosition(null).ToVector2());

        /// <summary>
        /// 0 click 1 drag
        /// </summary>
        /// <param name="v"></param>
        /// <returns></returns>
        public int OnMouseUp(Vector2 v)
        {
            var re = IsDragMove(v);

            _isDragging = false;

            return re ? 1 : 0;
        }

        public bool IsDragMove(MouseEventArgs p) => IsDragMove(p.GetPosition(null).ToVector2());

        public bool IsDragMove(Vector2 p)
        {
            if (!_isDragging) return false;

            Vector2 diff = _startPoint - p;

            // 3. 检查移动距离是否超过系统定义的拖拽阈值
            if (Math.Abs(diff.X) > Limit.X || Math.Abs(diff.Y) > Limit.Y)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// 0 click 1 drag
        /// </summary>
        /// <param name="v"></param>
        /// <returns></returns>
        public int OnMouseUp(MouseEventArgs v) => OnMouseUp(v.GetPosition(null).ToVector2());

        public void Reset()
        {
            _isDragging = false;
        }
    }

    public struct SimpleCost : IDisposable
    {
        readonly DateTime beg;

        bool disposed = false;

        public readonly string mark;

        public SimpleCost()
        {
            beg = DateTime.Now;
        }

        public SimpleCost(string mark)
        {
            this.mark = mark;
            beg = DateTime.Now;
        }

        public void Dispose()
        {
            if (disposed) return;

            disposed = true;

            var past = (DateTime.Now - beg).Ticks;

            ILogger.GlobalLogger.Info($"{mark} time past:{past} tick");
        }
    }


    internal static class SingleInstanceManager
    {
        private static Mutex _mutex;

        #region Win32 API
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        private const int SW_RESTORE = 9; // 还原窗口常量

        #endregion

        private const string AppUniqueId = "LazyCat.Editor";

        /// <summary>
        /// 尝试获取单实例运行权限
        /// </summary>
        /// <param name="uniqueAppId">唯一标识字符串（建议用项目的 GUID）</param>
        /// <param name="bringExistingToFront">若已存在实例，是否唤醒并置顶原有窗口（默认 true）</param>
        /// <returns>true: 当前为唯一实例，允许继续启动；false: 已经有实例运行，应退出</returns>
        public static bool TryAcquire(bool bringExistingToFront = true)
        {
            // 加 Global\ 前缀可跨 Windows 用户会话检测
            string mutexName = $@"Global\{AppUniqueId}";

            _mutex = new Mutex(true, mutexName, out bool createdNew);

            if (!createdNew)
            {
                if (bringExistingToFront)
                {
                    ActivateExistingInstance();
                }
                return false;
            }

            return true;
        }

        /// <summary>
        /// 释放互斥体资源（通常在程序退出时调用）
        /// </summary>
        public static void Release()
        {
            if (_mutex != null)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // 防止未拥有互斥锁时释放引发的异常
                }
                finally
                {
                    _mutex.Dispose();
                    _mutex = null;
                }
            }
        }

        /// <summary>
        /// 查找正在运行的同名进程并将其置顶
        /// </summary>
        private static void ActivateExistingInstance()
        {
            Process currentProcess = Process.GetCurrentProcess();

            foreach (Process process in Process.GetProcessesByName(currentProcess.ProcessName))
            {
                // 排除当前正在尝试启动的新进程
                if (process.Id != currentProcess.Id)
                {
                    IntPtr handle = process.MainWindowHandle;
                    if (handle != IntPtr.Zero)
                    {
                        // 如果窗口被最小化了，先恢复到正常状态
                        if (IsIconic(handle))
                        {
                            ShowWindowAsync(handle, SW_RESTORE);
                        }
                        // 置顶激活窗口
                        SetForegroundWindow(handle);
                    }
                    break;
                }
            }
        }
    }



    internal static class EEM
    {

  


        public static LModifierKeys GetCurrentModifiers()
        {
            var wpfMods = Keyboard.Modifiers;
            var mods = LModifierKeys.None;
            if (wpfMods.HasFlag(ModifierKeys.Control)) mods |= LModifierKeys.Control;
            if (wpfMods.HasFlag(ModifierKeys.Shift)) mods |= LModifierKeys.Shift;
            if (wpfMods.HasFlag(ModifierKeys.Alt)) mods |= LModifierKeys.Alt;
            return mods;
        }

        public static bool IsModifierKey(SKey key) => key is
            SKey.LeftCtrl or SKey.RightCtrl or
            SKey.LeftShift or SKey.RightShift or
            SKey.LeftAlt or SKey.RightAlt or
            SKey.LWin or SKey.RWin;

        public static bool TryConvertKey(SKey wpfKey, out CKey keyCode)
        {
            // A ~ Z
            if (wpfKey is >= SKey.A and <= SKey.Z)
            {
                keyCode = CKey.A + (wpfKey - SKey.A);
                return true;
            }

            // 主键盘 0 ~ 9
            if (wpfKey is >= SKey.D0 and <= SKey.D9)
            {
                keyCode = CKey.Number0 + (wpfKey - SKey.D0);
                return true;
            }

            // 小键盘 0 ~ 9
            if (wpfKey is >= SKey.NumPad0 and <= SKey.NumPad9)
            {
                keyCode = CKey.Keypad0 + (wpfKey - SKey.NumPad0);
                return true;
            }

            // F1 ~ F24
            if (wpfKey is >= SKey.F1 and <= SKey.F24)
            {
                keyCode = CKey.F1 + (wpfKey - SKey.F1);
                return true;
            }

            keyCode = wpfKey switch
            {
                SKey.Space => CKey.Space,
                SKey.OemQuotes => CKey.Apostrophe,
                SKey.OemComma => CKey.Comma,
                SKey.OemMinus => CKey.Minus,
                SKey.OemPeriod => CKey.Period,
                SKey.OemQuestion => CKey.Slash,
                SKey.OemSemicolon => CKey.Semicolon,
                SKey.OemPlus => CKey.Equal,
                SKey.OemOpenBrackets => CKey.LeftBracket,
                SKey.OemPipe or SKey.OemBackslash => CKey.BackSlash,
                SKey.OemCloseBrackets => CKey.RightBracket,
                SKey.OemTilde => CKey.GraveAccent,
                SKey.Escape => CKey.Escape,
                SKey.Enter => CKey.Enter,
                SKey.Tab => CKey.Tab,
                SKey.Back => CKey.Backspace,
                SKey.Insert => CKey.Insert,
                SKey.Delete => CKey.Delete,
                SKey.Right => CKey.Right,
                SKey.Left => CKey.Left,
                SKey.Down => CKey.Down,
                SKey.Up => CKey.Up,
                SKey.PageUp => CKey.PageUp,
                SKey.PageDown => CKey.PageDown,
                SKey.Home => CKey.Home,
                SKey.End => CKey.End,
                SKey.CapsLock => CKey.CapsLock,
                SKey.Scroll => CKey.ScrollLock,
                SKey.NumLock => CKey.NumLock,
                SKey.PrintScreen => CKey.PrintScreen,
                SKey.Pause => CKey.Pause,
                SKey.Decimal => CKey.KeypadDecimal,
                SKey.Divide => CKey.KeypadDivide,
                SKey.Multiply => CKey.KeypadMultiply,
                SKey.Subtract => CKey.KeypadSubtract,
                SKey.Add => CKey.KeypadAdd,
                SKey.Apps => CKey.Menu,
                _ => CKey.Unknown
            };

            return keyCode != CKey.Unknown;
        }


        static public void Show(this DockingManager dockManager,string ContentId, bool value)
        {
            var anchorable = dockManager.Layout.Hidden
                .OfType<LayoutAnchorable>()
                .FirstOrDefault(a => a.ContentId == ContentId)
                ?? dockManager.Layout.Descendents()
                .OfType<LayoutAnchorable>()
                .FirstOrDefault(a => a.ContentId == ContentId);

            if(value)
                anchorable?.Show();
            else 
                anchorable?.Hide();

        }

        static public void LocalRPC(BaseReq req) => SocketManager.Instance.Local.Send(req);

        static public BaseRes LocalRPCAndWait(this BaseReq req) => SocketManager.Instance.Local.SendAndWaitResult(req);

        static public bool LocalRPCAndWait<T>(this BaseReq req, out T res, out string error) where T : BaseRes
        {
            var br = SocketManager.Instance.Local.SendAndWaitResult(req);

            error = br.error;

            if (br.success && br is T t)
            {
                res = t;
                return true;
            }

            res = null;
            return false;
        }


        public static int GetJobsCount()
        {
            return ProgressManager.Instance.GetProgressInfo().Remain;
        }

        public static bool IsRemoteMode()
        {
            return Socket is SocketClient;
        }


        static public void LoadEditorState()
        {
            foreach (var os in EditorStateHandler.Instance.OpenedScenes.ToArray())
            {
                if (DB.Resource.Query(os, out var r) == false)
                {
                    EditorStateHandler.Instance.OnSceneClosed(os, default);
                }
            }

            int len = EditorStateHandler.Instance.OpenedScenes.Count;

            for (int i = 0; i < len; i++)
            {
                // SharedCom.CMD(new SceneCMD { mode = 4, active = true, scene_id = EditorStateHandler.Instance.OpenedScenes[i] });
                EEM.LocalRPC(new SceneReq { mode = 4, active = true, scene_id = EditorStateHandler.Instance.OpenedScenes[i] });
            }

            if (EditorStateHandler.Instance.ActiveScene.IsValid)
            {
                //SharedCom.CMD(new SceneCMD { mode = 4, active = true, scene_id = EditorStateHandler.Instance.ActiveScene });
                EEM.LocalRPC(new SceneReq { mode = 4, active = true, scene_id = EditorStateHandler.Instance.ActiveScene });
            }
        }

        static public void DropAction(DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                // 获取拖入的所有文件路径（是个字符串数组）
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);

                if (files != null && files.Length > 0)
                {
                    if (files.Any(t => EditorShared.MESH_EXTS.Contains(Path.GetExtension(t))))
                    {
                        e.Handled = true;

                        MeshImportDialog s = new()
                        {
                            Owner = MainWindow.Instance,
                            WindowStartupLocation = WindowStartupLocation.CenterOwner
                        };

                        s.Show();
                        s.AddMeshFiles(files);
                    }
                    else if (files.Any(t => Path.GetExtension(t) == ".package"))
                    {
                        e.Handled = true;

                        foreach (string filePath in files)
                        {
                            if (Path.GetExtension(filePath) == ".package")
                            {
                                if (File.Exists(filePath))
                                {
                                    ImportWindow w = new(filePath)
                                    {
                                        Owner = MainWindow.Instance,
                                        WindowStartupLocation = WindowStartupLocation.CenterOwner
                                    };
                                    w.ShowDialog();
                                }
                            }
                        }
                    }
                }
            }
        }

        static bool ScrollToItem(ItemsControl container, object targetData)
        {
            if (container == null || targetData == null) return false;

            if (container.DataContext == targetData)
            {
                if (container is ItemsControl targetTvi)
                {
                    targetTvi.BringIntoView();
                    GlobalLogger.Info($"ScrollToItem {targetTvi.Name}");
                    return true;
                }
            }

            for (int i = 0; i < container.Items.Count; i++)
            {
                if (container.Items[i] == targetData)
                {
                    var subContainer = container.ItemContainerGenerator.ContainerFromIndex(i) as ItemsControl;

                    if (subContainer == null)
                    {
                        container.ApplyTemplate();
                        container.UpdateLayout();

                        subContainer = container.ItemContainerGenerator.ContainerFromIndex(i) as ItemsControl;
                    }

                    //永远为null
                    if (subContainer != null)
                    {
                        subContainer.BringIntoView();
                        GlobalLogger.Info($"ScrollToItem {subContainer.Name}");
                        return true;
                    }
                }
                else
                {
                    var subContainer = container.ItemContainerGenerator.ContainerFromIndex(i) as ItemsControl;

                    // 如果容器未生成，尝试刷新布局
                    if (subContainer == null)
                    {
                        container.UpdateLayout();
                        subContainer = container.ItemContainerGenerator.ContainerFromIndex(i) as ItemsControl;
                    }

                    if (subContainer != null)
                    {
                        // 递归查找子节点
                        if (ScrollToItem(subContainer, targetData))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public static bool Expand(ItemsControl container, object targetData)
        {
            if (container == null || targetData == null) return false;

            if (container.DataContext == targetData)
            {
                if (container is TreeViewItem tvi)
                {
                    GlobalLogger.Info($"Expanded {tvi.Name}");
                    tvi.IsExpanded = true;
                    return true;
                }
            }

            for (int i = 0; i < container.Items.Count; i++)
            {
                var subContainer = container.ItemContainerGenerator.ContainerFromIndex(i) as ItemsControl;

                // 如果容器未生成，尝试刷新布局
                if (subContainer == null)
                {
                    container.UpdateLayout();
                    subContainer = container.ItemContainerGenerator.ContainerFromIndex(i) as ItemsControl;
                }

                if (subContainer != null)
                {
                    // 递归查找子节点
                    if (Expand(subContainer, targetData))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static IEnumerable<FileInfo> GetFiles(this DirectoryInfo di, IEnumerable<string> exts)
        {
            foreach (var f in di.GetFiles())
            {
                if (exts.Contains(f.Extension))
                {
                    yield return f;
                }
            }
        }

        public static FileHierarchyNode ToFileHierarchyNode(this FileInfo f)
        {
            try
            {
                if (f.Exists && f.Length > 0)
                {
                    if (f.Extension == ".res")
                    {
                        var head = CEM.ReadHeader(f.FullName);

                        return new FileHierarchyNode()
                        {
                            Header = head,
                            FileInfo = f,
                            Name = f.Name,
                        };
                    }
                    else if (f.Extension == ".cs")
                    {
                        return new FileHierarchyNode()
                        {
                            Header = new Core.DB.RResource
                            {
                                type = ResourceType.CSharpScript
                            },
                            FileInfo = f,
                            Name = f.Name,
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                GlobalLogger.Error(ex, 223);
            }

            return null;
        }

        public static string ToYaml(object o) => IYamlSerializer.Instance.Serialize(o);

        public static object FromYaml(string o, Type type) => IYamlSerializer.Instance.DeSerialize(o, type);

        public static object FromYaml(string o, string type) => FromYaml(o, TypeMapper.Map(type));

        public static string[] CopyToProject(string[] paths)
        {
            string[] re = new string[paths.Length];

            HashSet<string> copyed = new HashSet<string>();

            for (int i = 0; i < paths.Length; i++)
            {
                if (paths[i].StartsWith("res://"))
                {
                    re[i] = paths[i];
                    continue;
                }

                if (paths[i].StartsWith(SharedCom.Project.work_dir))
                {
                    re[i] = paths[i];
                    continue;
                }

                var fi = new FileInfo(paths[i]);

                var copy_dir = CEM.ToFilePath($"{CONS.GenDir}/Copy/{fi.Name}");

                var copy_fi = new FileInfo(copy_dir);

                if (copy_fi.Directory.Exists == false) copy_fi.Directory.Create();

                if (copyed.Contains(fi.FullName) == false)
                {
                    File.Copy(fi.FullName, copy_dir, true);
                    copyed.Add(fi.FullName);
                }

                re[i] = copy_dir;
            }

            return re;
        }


        public static EnumMember[] UpdateOptions(Type enumType)
        {
            if (!enumType.IsEnum) return [];

            var EnumOptions = Enum.GetValues(enumType)
                .Cast<Enum>()
                .Select(e =>
                {
                    var to = new WeaktypeObject().SetValue(e, TypeMapper.Map(enumType));

                    return new EnumMember
                    {
                        to = to,
                        DisplayName = EEM.GetDisplayName(to)
                    };

                }).ToArray();

            return EnumOptions;
        }

        public static string GetDisplayName(WeaktypeObject to)
        {
            if (TypeMapper.Map(to.Type) is Type type && type.IsEnum)
            {
                return Enum.GetName(type, to.Value);
            }

            return "MissingType";
        }


        public static void Init(this IEPNPTrigger t)
        {
            t.Save = false;
            t.Snap = false;
        }

        public static void Save(this IEPNPTrigger t)
        {
            t.Save = true;
            t.CallChanged();
            t.Save = false;
        }

        public static void Snap(this IEPNPTrigger t)
        {
            t.Snap = true;
            t.CallChanged();
            t.Snap = false;
        }


        public static void SnapAndSave(this IEPNPTrigger t)
        {
            t.Save = true;
            t.Snap = true;
            t.CallChanged();
            t.Save = false;
            t.Snap = false;
        }




        public static void SetBackBuffer(SharedTextureInfo SharedTextureInfo)
        {
            var d3dImage = EditorShared.editor_main_d3dimage;
            if (d3dImage == null) return;

            // 1. 检查当前是否在 UI 线程，如果不是，则异步调度到 UI 线程执行
            if (!d3dImage.Dispatcher.CheckAccess())
            {
                d3dImage.Dispatcher.BeginInvoke(new Action(() => SetBackBuffer(SharedTextureInfo)));
                return;
            }

            // 2. 以下代码已确保在 UI 线程安全执行
            bool lockTaken = false;
            try
            {
                // 限制锁等待时间
                if (d3dImage.TryLock(new Duration(TimeSpan.FromSeconds(1))))
                {
                    lockTaken = true;
                    d3dImage.SetBackBuffer(D3DResourceType.IDirect3DSurface9, SharedTextureInfo.d9_surface);
                }
                else
                {
                    GlobalLogger.Error(new Exception("无法锁定 d3dimage (TryLock 超时)"), 48564);
                }
            }
            catch (Exception ex)
            {
                GlobalLogger.Error(ex, 48564);
            }
            finally
            {
                // 3. 只有在成功获得锁的前提下，才调用 Unlock，避免二次报错
                if (lockTaken)
                {
                    d3dImage.Unlock();
                }
            }
        }

        public static TT Cast<TF, TT>(TF tf) where TF : unmanaged where TT : unmanaged
        {
            return Unsafe.BitCast<TF, TT>(tf);
        }


        public static void HandleResDrop(IEnumerable<RResource> rs, LCID scene_id, LCID parent_id, bool use_mouse, LCID move_to, DropAdornerLocation l)
        {
            if (!rs.Any()) return;

            var cmd = new SpawnAssetReq
            {
                asset_path = rs.Select(tt => tt.rdata).ToArray(),
                scene_id = scene_id,
                parent_id = parent_id,
                use_mouse_pos = use_mouse,
                move_to = move_to,
                move_type = (byte)l
            };

            Socket.Send(cmd);

            //if (cmd.Send().Wait().Success)
            //{
            //    EditorShared.EventBus.Publish(new SelecteNodeEvent
            //    {
            //        scene_id = cmd.scene_id,
            //        node_id = cmd.out_new_res_node_id
            //    });
            //}
        }

        public static bool DeleteWarn()
        {
            MessageBoxResult result = MessageBox.Show(
                T(LangKey.Editor_DeleteWarnMsg),
                T(LangKey.Editor_DeleteWarnTitle),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning
           );

            return result == MessageBoxResult.Yes;
        }


        public static void UpdateItem(ObservableCollection<EPNP> Items, EPData kv, IReadOnlyList<EPData> Properties, Wrapper<UpdateRemoteAction> UpdateRemote)
        {
            var l = Properties.Count;

            for (var i = 0; i < l; i++)
            {
                var ep = Properties[i];

                if (i < Items.Count)
                {
                    var a = ep;
                    var b = Items[i].data;

                    if (a.name == b.name && a.type == b.type && a.eptype == b.eptype)
                    {
                        Items[i].UpdateValueFromRemote(ep, true);
                    }
                    else
                    {
                        Items[i].Dispose();
                        Items[i] = new EPNP(ep) { DictName = kv.name };
                    }
                }
                else
                {
                    Items.Add(new EPNP(ep) { DictName = kv.name });
                }
            }

            var c = Items.Count;

            for (var i = c; i > l; i--)
            {
                Items[i - 1].Dispose();
                Items.RemoveAt(i - 1);
            }

            foreach (var i in Items)
            {
                i.UpdateRemote = UpdateRemote;
            }
        }

        public static IEnumerable<object> MenuForeach(ContextMenu menu) => MenuForeadch(menu.Items);

        static IEnumerable<object> MenuForeadch(ItemCollection ic)
        {
            foreach (var f in ic)
            {
                yield return f;

                if (f is MenuItem mi)
                {
                    foreach (var c in MenuForeadch(mi.Items))
                    {
                        yield return c;
                    }
                }
            }
        }

        public static ContextMenu CreateMenu(IEnumerable<MenuVM> Menus)
        {
            ContextMenu menu = new ContextMenu();

            foreach (var item in Menus)
            {
                if (item is SeparatorVM)
                {
                    menu.Items.Add(new Separator());
                }
                else
                {
                    // 递归构建菜单项
                    var menuItem = CreateMenuItem(item);
                    menu.Items.Add(menuItem);
                }
            }

            return menu;
        }

        static MenuItem CreateMenuItem(MenuVM vm)
        {
            var menuItem = new MenuItem
            {
                Header = vm?.Header,
                Command = vm?.Command,
                CommandParameter = vm?.Data,
                Visibility = vm?.Visible ?? Visibility.Collapsed,
                DataContext = vm,
            };



            // 如果存在子菜单，则递归添加
            if (vm.Children != null && vm.Children.Count > 0)
            {
                foreach (var child in vm.Children)
                {
                    if (child is SeparatorVM)
                    {
                        menuItem.Items.Add(new Separator());
                    }
                    else
                    {
                        // 递归调用自身生成子菜单
                        var childMenuItem = CreateMenuItem(child);
                        menuItem.Items.Add(childMenuItem);
                    }
                }
            }

            return menuItem;
        }


        public static string ChangeName(this FileInfo fi, string name)
        {
            return Path.Combine(fi.Directory.Name, name);
        }



        public static string GetUniqueDirectoryPath(FileInfo fi)
        {
            var d = fi.Directory.Name;

            var n = fi.Name;

            return CEM.GetUniqueDirectoryPath(d, n);
        }

        public static string GetUniqueFilePath(FileInfo fi)
        {

            if (fi.Exists == false) return fi.Name;

            var name = Path.GetFileNameWithoutExtension(fi.Name);

            int index = 2;
            while (true)
            {
                string new_name = $"{name}_{index}";
                var path = Path.Combine(fi.Directory.FullName, $"{new_name}{fi.Extension}");

                if (!File.Exists(path))
                {
                    return $"{new_name}{fi.Extension}";
                }
                index++;
            }
        }

        public static string GetUniqueFilePath(string parentPath, string baseName, string Extension)
        {
            var fi = new FileInfo(Path.Combine(parentPath, $"{baseName}{Extension}"));

            if (fi.Exists == false) return baseName;

            var name = Path.GetFileNameWithoutExtension(fi.Name);

            int index = 2;

            for (int i = 0; i < 10000; i++)
            {
                string new_name = $"{name}_{index}";

                var path = Path.Combine(fi.Directory.FullName, $"{new_name}{fi.Extension}");

                if (!File.Exists(path))
                {
                    return $"{new_name}";
                }
                index++;
            }

            throw new Exception("GetUniqueFilePath Fail");
        }


        public static void DeleteRes(FileHierarchyNode fn)
        {
            if (fn.IsDir)
            {
                foreach (var f in fn.DirectoryInfo.GetFiles("*.res", SearchOption.AllDirectories))
                {
                    try
                    {
                        var head = CEM.ReadHeader(f.FullName);
                        IAssetManager.Instance.DeleteRes(head.rid);
                    }
                    catch (Exception ex)
                    {
                        GlobalLogger.Error(ex, 0);
                    }
                }

                fn.DirectoryInfo.Delete(true);
            }
            else
            {
                IAssetManager.Instance.DeleteRes(fn.Header.rid);

                if (fn.FileInfo.Exists) fn.FileInfo.Delete();
            }
        }

        //public static string ReNameRes(string path,bool is_dir, string new_name)
        //{
        //    if (string.IsNullOrWhiteSpace(new_name)) return null;

        //    if (is_dir)
        //    {
        //        IAssetMananger.Instance.MoveFolder(fn.DirectoryInfo.FullName, Path.Combine(fn.DirectoryInfo.Parent.FullName, d.NewName));
        //    }
        //    else if (fn.FileInfo?.Extension == ".cs")
        //    {
        //        IAssetMananger.Instance.MoveScript(fn.FileInfo.FullName, Path.Combine(fn.FileInfo.Directory.FullName, d.NewName));
        //    }
        //    else
        //    {
        //        IAssetMananger.Instance.MoveResource(fn.FileInfo.FullName, Path.Combine(fn.FileInfo.Directory.FullName, d.NewName));
        //    }

        //    return d.NewName;

        //}


        public static string ReNameRes(FileHierarchyNode fn)
        {
            ReNameDialog d = new(fn.Name)
            {
                Owner = MainWindow.Instance
            };

            d.ShowDialog();

            if (string.IsNullOrWhiteSpace(d.NewName)) return null;

            if (fn.IsDir)
            {
                IAssetManager.Instance.MoveFolder(fn.DirectoryInfo.FullName, Path.Combine(fn.DirectoryInfo.Parent.FullName, d.NewName), true);
            }
            else if (fn.FileInfo?.Extension == ".cs")
            {
                IAssetManager.Instance.MoveScript(fn.FileInfo.FullName, Path.Combine(fn.FileInfo.Directory.FullName, d.NewName));
            }
            else
            {
                IAssetManager.Instance.MoveResource(fn.FileInfo.FullName, Path.Combine(fn.FileInfo.Directory.FullName, d.NewName));
            }

            if (!string.IsNullOrEmpty(d.NewName))
            {
                EditorShared.EventBus.Publish(new ResRenamedEvent { new_name = d.NewName });
            }

            return d.NewName;
        }


        /// <summary>
        /// 枚举指定文件夹下所有指定后缀名的文件，返回其完整路径。
        /// </summary>
        /// <param name="folderPath">目标文件夹的绝对或相对路径</param>
        /// <param name="extension">文件后缀名（支持带点或不带点，例如 ".txt" 或 "txt"）</param>
        /// <param name="searchOption">搜索选项，默认仅搜索当前目录。若要递归搜索子文件夹，可传入 SearchOption.AllDirectories</param>
        /// <returns>文件完整路径的延迟加载集合</returns>
        /// <exception cref="ArgumentException">路径或后缀名为空时抛出</exception>
        /// <exception cref="DirectoryNotFoundException">目标文件夹不存在时抛出</exception>
        public static IEnumerable<string> GetFullPathsByExtension(
            string folderPath,
            string extension,
            SearchOption searchOption = SearchOption.AllDirectories)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
            {
                throw new ArgumentException("文件夹路径不能为空。", nameof(folderPath));
            }

            if (!Directory.Exists(folderPath))
            {
                throw new DirectoryNotFoundException($"找不到指定的文件夹: {folderPath}");
            }

            if (string.IsNullOrWhiteSpace(extension))
            {
                throw new ArgumentException("后缀名不能为空。", nameof(extension));
            }

            // 统一后缀名格式，确保其为 "*.suffix" 的形式
            string trimmedExtension = extension.Trim().TrimStart('.');
            string searchPattern = $"*.{trimmedExtension}";

            // EnumerateFiles 默认返回的就是文件的完整路径（绝对路径或输入的相对路径）
            return Directory.EnumerateFiles(folderPath, searchPattern, searchOption);
        }

        public static List<SceneHierarchyNode> BuildTree(IEnumerable<HierarchyTreeItem> flatList)
        {
            // 1. 使用字典快速定位节点
            var nodeDict = new Dictionary<LCID, SceneHierarchyNode>();

            var roots = new List<SceneHierarchyNode>();

            // 2. 第一遍遍历：创建所有节点实例
            foreach (var item in flatList)
            {
                nodeDict[item.id] = new SceneHierarchyNode(item);
            }

            // 3. 第二遍遍历：建立父子关系
            foreach (var item in flatList)
            {
                var currentNode = nodeDict[item.id];

                // 如果 parent 是 0 (或者你定义的根节点标识)，则它是顶层节点
                if (item.parent.IsZero)
                {
                    roots.Add(currentNode);
                }
                else
                {
                    // 找到父节点并把自己加入父节点的 Children 中
                    if (nodeDict.TryGetValue(item.parent, out var parentNode))
                    {
                        parentNode.Insert(currentNode);
                    }
                    else
                    {
                        // 如果找不到父节点，可以视作根节点或进行错误处理
                        roots.Add(currentNode);
                    }
                }
            }

            return roots;
        }

        public static void SyncEPS(ObservableCollection<EPNP> Items, IList<EPData> Properties)
        {
            var l = Properties.Count;

            for (var i = 0; i < l; i++)
            {
                var ep = Properties[i];

                if (i < Items.Count)
                {
                    var a = ep;
                    var b = Items[i].data;

                    if (a.name == b.name && a.eptype == b.eptype && a.type == b.type)
                    {
                        Items[i].UpdateValueFromRemote(ep);
                    }
                    else
                    {
                        Items[i].Dispose();
                        Items[i] = new EPNP(ep);
                    }
                }
                else
                {
                    Items.Add(new EPNP(ep));
                }
            }

            var c = Items.Count;

            for (var i = c; i > l; i--)
            {
                Items[i - 1].Dispose();
                Items.RemoveAt(i - 1);
            }
        }

        public static void RenameNode(SceneHierarchyNode data, LCID SceneID)
        {
            ReNameDialog d = new ReNameDialog(data.Name);
            d.Owner = MainWindow.Instance;
            d.ShowDialog();

            if (string.IsNullOrWhiteSpace(d.NewName))
            {
                GlobalLogger.Error("name can not be null",55578);
                return;
            }

            data.Name = d.NewName;

            var ep = new EPData
            {
                name = nameof(Node.Name),
                type = TypeMapper.@string
            };

            ep.SetValue(data.Name, TypeMapper.@string);

  
            Socket.Send(new SetComponentDataReq
            {
                data = ep,
                node_ids = [data.node_id],
                scene_id = SceneID,
                snap = true,
                component_type = TypeMapper.Node
            });
        }


        public static Vector2 ToVector2(this Point p) => new((float)p.X, (float)p.Y);

        public static Vector2 GetUV(Image image, Point p)
        {
            if (image == null || image.Source == null) return Vector2.Zero;

            // 2. 获取图片和控件的尺寸
            double sourceWidth = image.Source.Width;
            double sourceHeight = image.Source.Height;
            double actualWidth = image.ActualWidth;
            double actualHeight = image.ActualHeight;

            // 3. 计算缩放比例和偏移（处理 Uniform 逻辑）
            double ratioX = actualWidth / sourceWidth;
            double ratioY = actualHeight / sourceHeight;

            // 根据 Stretch 模式计算实际缩放倍数
            // Uniform: 取较小值；UniformToFill: 取较大值
            double scale = Math.Min(ratioX, ratioY);

            // 计算图片在控件内实际显示的宽度和高度
            double imageRenderWidth = sourceWidth * scale;
            double imageRenderHeight = sourceHeight * scale;

            // 计算偏移量（图片默认居中显示）
            double offsetX = (actualWidth - imageRenderWidth) / 2;
            double offsetY = (actualHeight - imageRenderHeight) / 2;

            // 4. 将点击点转换到图片局部坐标系并计算 UV
            double u = (p.X - offsetX) / imageRenderWidth;
            double v = (p.Y - offsetY) / imageRenderHeight;

            return new Vector2((float)u, (float)v);
        }

        public static Vector2 GetUV(Image image, MouseEventArgs e) => GetUV(image, e.GetPosition(image));

        static string GetIniDir()
        {
            var inidir = CEM.ToFilePath(CONS.ResDir);

            if (EditorShared.file_tree.SelectedNodes.Count > 0)
            {
                var n = EditorShared.file_tree.SelectedNodes.Last();

                var di = n.GetDirectoryInfo();

                inidir = di.FullName;
            }

            return inidir;
        }

        public static string SaveTo(string name, string ext, string inidir = null)
        {
            if (string.IsNullOrEmpty(inidir))
            {
                inidir = GetIniDir();
            }

            SaveFileDialog saveFileDialog = new SaveFileDialog();

            // 2. 设置对话框属性
            saveFileDialog.Title = "请选择保存路径";         // 对话框标题
            saveFileDialog.FileName = name;            // 默认文件名
            saveFileDialog.DefaultExt = ext;             // 默认后缀
            saveFileDialog.Filter = $"资源文件 ({ext})|*{ext}"; // 过滤器

            if (!string.IsNullOrEmpty(inidir))
            {
                saveFileDialog.InitialDirectory = inidir;
            }

            // 3. 调用 ShowDialog() 显示对话框
            // ShowDialog() 返回一个 bool? (Nullable<bool>)
            if (saveFileDialog.ShowDialog() == true)
            {
                // 4. 获取用户选择的完整路径
                string filePath = saveFileDialog.FileName;

                return new FileInfo(filePath).FullName;
            }

            return null;
        }

        public static string SelectFolder(string title = "请选择导出文件夹", string inidir = null)
        {
            // .NET 8+ 新增的类
            OpenFolderDialog dialog = new OpenFolderDialog();

            dialog.Title = title;
            if (!string.IsNullOrEmpty(inidir))
            {
                dialog.InitialDirectory = inidir;
            }

            if (dialog.ShowDialog(MainWindow.Instance) == true)
            {
                return dialog.FolderName; // 返回文件夹路径
            }

            return null;
        }


        public static void Build(bool run)
        {
            try
            {
                SharedCom.Building = true;

                var build_re = BuildProject();

                if (!build_re.success)
                {
                    GlobalLogger.Error("项目编译失败，取消热重载。", 5477);
                    SharedCom.Building = false;
                    return;
                }

                EditorShared.EventBus.Publish(new BeginALCUnloadEvent());

                foreach (var ass in SharedCom.GetProjectALCAssemblies())
                {
                    WpfNuclearCleaner.Nuke(ass);
                }

                SharedCom.RunOnEngineThread(() =>
                {
                    using var freeze = SharedCom.Freeze();

                    try
                    {
                        var unload = SharedCom.UnLoadALC(null);

                        while (!unload.over)
                        {
                            Thread.Sleep(1);
                        }

                        //if (!unload.success)
                        //{
                        //    //RestoreAndRecoverALC();
                        //    return;
                        //}

                        var p = SharedCom.Project;
                        p.build_path = build_re.path;
                        SharedCom.Project = p;

                        // 3.3 加载全新 ALC 并初始化
                        SharedCom.LoadALC(true);

                        GlobalLogger.Info("Load Project ALC Success");
                    }
                    catch (Exception ex)
                    {
                        GlobalLogger.Error($"构建流程遇到未知严重异常: {ex}，尝试强制恢复 ALC", 544);
                    }
                    finally
                    {
                        SharedCom.Building = false;
                    }

                    MainWindow.Instance.Dispatcher.Invoke(() =>
                    {
                        EditorShared.EventBus.Publish(new AfterALCReloadEvent());

                        if(run)
                        {
                            RunInstance();
                        }

                    });
                });
            }
            catch (Exception ex)
            {
                SharedCom.Building = false;
                GlobalLogger.Error($"构建任务调度异常: {ex}", 545);
            }
        }


        private static void RestoreAndRecoverALC()
        {
            try
            {
                SharedCom.LoadALC(true);
            }
            catch (Exception ex)
            {
                GlobalLogger.Error($"严重错误: 回滚加载程序集失败: {ex}", 22118);
            }
        }
        static public void CleanTemp()
        {
            string shadowDir = Path.Combine(Path.GetTempPath(), "LazyCat");
            if (!Directory.Exists(shadowDir))
            {
                return;
            }

            DateTime today = DateTime.Today;
            CleanDirectory(new DirectoryInfo(shadowDir), today);
        }

        private static void CleanDirectory(DirectoryInfo dir, DateTime today)
        {
            // 1. 删除不是今天创建的文件
            foreach (FileInfo file in dir.EnumerateFiles())
            {
                if (file.CreationTime.Date != today)
                {
                    try
                    {
                        file.Delete();
                    }
                    catch
                    {
                        // 忽略正在被占用或无权限删除的文件
                    }
                }
            }

            // 2. 递归处理子文件夹
            foreach (DirectoryInfo subDir in dir.EnumerateDirectories())
            {
                CleanDirectory(subDir, today);

                // 如果子文件夹不是今天创建的，且内部已经清空，则删除该空文件夹
                if (subDir.CreationTime.Date != today && subDir.GetFileSystemInfos().Length == 0)
                {
                    try
                    {
                        subDir.Delete();
                    }
                    catch
                    {
                        // 忽略正在被占用或无权限删除的文件夹
                    }
                }
            }
        }

        public static (bool success, string path) BuildProject()
        {

            if (EditorShared.building) return (false, null);

            try
            {
                EditorShared.building = true;

                string shadowDir = Path.Combine(Path.GetTempPath(), "LazyCat", Guid.NewGuid().ToString());

                var startInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = $"build \"{SharedCom.Project.csproj}\" -c Debug -o \"{shadowDir}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8,
                    StandardErrorEncoding = System.Text.Encoding.UTF8,
                };

                using var process = new Process { StartInfo = startInfo };

                var outputBuilder = new StringBuilder();
                var errorBuilder = new StringBuilder();

                process.OutputDataReceived += (sender, e) =>
                {
                    if (e.Data != null) outputBuilder.AppendLine(e.Data);
                };
                process.ErrorDataReceived += (sender, e) =>
                {
                    if (e.Data != null) errorBuilder.AppendLine(e.Data);
                };

                if (!process.Start())
                {
                    GlobalLogger.Error("Failed to start dotnet build process.", 1);
                    return (false, null);
                }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit();

                string output = outputBuilder.ToString();
                string error = errorBuilder.ToString();

                if (process.ExitCode != 0)
                {
                    GlobalLogger.Error(output, 1);

                    if (!string.IsNullOrEmpty(error))
                    {
                        GlobalLogger.Error(error, 2);
                    }
                }
                else
                {
                    GlobalLogger.Debug(output);
                }

                return (process.ExitCode == 0, shadowDir);
            }
            finally
            {
                EditorShared.building = false;
            }
        }

        public static void RunInstance()
        {
            if (CheckIsRunning(SharedCom.Project.csproj))
            {
                GlobalLogger.Error("already exist running instance", 55504);
                return;
            }

            EditorStateHandler.Instance.Save();

            string programPath;

#if DEBUG
            programPath= @"E:\VSProjects\LazyCat\LazyCat-Editor\LazyCat.DevRunner\bin\Debug\net10.0\LazyCat.DevRunner.exe";
#else
            programPath = Path.Combine(AppContext.BaseDirectory, @"..\DevRunner\LazyCat.DevRunner.exe");
#endif

            var startInfo = new ProcessStartInfo
            {
                FileName = programPath,
                RedirectStandardOutput = false,
                RedirectStandardError = false,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            startInfo.ArgumentList.Add(SharedCom.Project.csproj);
            startInfo.ArgumentList.Add(SharedCom.Project.build_path);

            Process process = Process.Start(startInfo);

            Task.Run(() =>
            {
                try
                {
                    SharedCom.Connecting = true;

                    RemoteInstanceHandler.Instance.ConnectRemote();
                }
                finally
                {
                    SharedCom.Connecting = false;
                }
            });
        }

        public static bool CheckIsRunning(string csproj)
        {
            string mutexName = GetMutexName(csproj);

            // 尝试打开系统中的 Mutex
            if (Mutex.TryOpenExisting(mutexName, out Mutex? mutex))
            {
                try
                {
                    // 探测锁是否被持有：尝试等待 0ms（非阻塞）
                    bool acquired = mutex.WaitOne(0);
                    if (acquired)
                    {
                        // 能拿到锁，说明虽然对象在，但没有被持有（或刚刚被释放）
                        mutex.ReleaseMutex();
                        return false;
                    }
                    else
                    {
                        // 拿不到锁，说明有另一个 DevRunner 进程正死死咬着它 -> 正在运行！
                        return true;
                    }
                }
                catch (AbandonedMutexException)
                {
                    // 如果先前的实例异常被杀了，系统抛此异常，同时锁已归还
                    mutex.ReleaseMutex();
                    return false;
                }
                finally
                {
                    mutex.Dispose();
                }
            }

            return false;
        }
    }



}
