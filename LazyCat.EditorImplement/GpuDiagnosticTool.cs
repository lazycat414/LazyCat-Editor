using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace LazyCat.EditorImplement
{
    /// <summary>
    /// 多显卡环境下排查 OpenGL / D3D11 / D3D9Ex / WPF 共享纹理失败的诊断工具
    /// 无需任何第三方 DX 封装库依赖，直接读取底层 LUID 与适配器拓扑
    /// </summary>
    internal static class GpuDiagnosticTool
    {
        /// <summary>
        /// 打印完整 GPU 拓扑和当前上下文/设备诊断报告
        /// </summary>
        /// <param name="wpfHwnd">WPF 主窗口句柄 (WindowInteropHelperHandle)</param>
        /// <param name="glHwnd">引擎渲染窗口句柄 (IWindow.Instance.HWND)</param>
        /// <param name="d3d11DevicePtr">可选：SharedTextureInfo.d11_device 指针</param>
        /// <param name="d3d11Device2Ptr">可选：SharedCom.D11Device2 指针</param>
        /// <param name="d3d9SurfacePtr">可选：SharedTextureInfo.d9_surface 指针</param>
        public static string InspectAndLog(
            IntPtr wpfHwnd = default,
            IntPtr glHwnd = default,
            IntPtr d3d11DevicePtr = default,
            IntPtr d3d11Device2Ptr = default,
            IntPtr d3d9SurfacePtr = default)
        {
            var sb = new StringBuilder();
            sb.AppendLine("==================== [GPU 共享纹理诊断报告] ====================");

            // 1. 窗口与显示器归属
            sb.AppendLine("--- 1. 窗口所在显示器 ---");
            DumpWindowMonitor(sb, "WPF 主窗口 (WindowInteropHelperHandle)", wpfHwnd);
            DumpWindowMonitor(sb, "引擎窗口 (IWindow.Instance.HWND)", glHwnd);

            // 2. 当前线程 OpenGL 上下文
            sb.AppendLine("--- 2. 当前线程 OpenGL 上下文 ---");
            string glRenderer = DumpOpenGL(sb);

            // 3. 枚举 DXGI 显卡 (D3D11 / Win11 图形设置顺序)
            sb.AppendLine("--- 3. DXGI (D3D11) 适配器列表 (Index 0 为 Win11 分配的首选卡) ---");
            var dxgiAdapters = DumpDxgiAdapters(sb);

            // 4. 枚举 D3D9Ex 显卡
            sb.AppendLine("--- 4. D3D9Ex 适配器列表 ---");
            var d3d9Adapters = DumpD3D9ExAdapters(sb);

            // 5. 检查实际已创建的设备指针落在哪张卡
            sb.AppendLine("--- 5. 已创建设备/表面的实际归属显卡 ---");
            LUID? d11Luid1 = InspectD3D11Device(sb, "SharedTexture.d11_device", d3d11DevicePtr);
            LUID? d11Luid2 = InspectD3D11Device(sb, "SharedCom.D11Device2 (dc2)", d3d11Device2Ptr);
            LUID? d9SurfLuid = InspectD3D9Surface(sb, "SharedTexture.d9_surface", d3d9SurfacePtr, d3d9Adapters);

            // 6. 自动诊断结论
            sb.AppendLine("--- 6. 自动诊断结论 ---");
            Analyze(sb, glRenderer, dxgiAdapters, d3d9Adapters, d11Luid1, d11Luid2, d9SurfLuid);

            sb.AppendLine("================================================================");

            string report = sb.ToString();
            Debug.WriteLine(report);
            Console.WriteLine(report);
            return report;
        }

        #region 核心排查逻辑

        private static void DumpWindowMonitor(StringBuilder sb, string label, IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                sb.AppendLine($"  {label}: <未传入 / IntPtr.Zero>");
                return;
            }

            IntPtr hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(hMon, ref mi))
            {
                sb.AppendLine($"  {label}: HWND=0x{hwnd.ToInt64():X}, HMONITOR=0x{hMon.ToInt64():X}, 显示设备={mi.szDevice}, 区域=({mi.rcMonitor.left},{mi.rcMonitor.top},{mi.rcMonitor.right},{mi.rcMonitor.bottom})");
            }
            else
            {
                sb.AppendLine($"  {label}: HWND=0x{hwnd.ToInt64():X}, GetMonitorInfo 失败");
            }
        }

        private static string DumpOpenGL(StringBuilder sb)
        {
            try
            {
                IntPtr ctx = wglGetCurrentContext();
                if (ctx == IntPtr.Zero)
                {
                    sb.AppendLine("  当前线程无激活的 OpenGL Context (wglGetCurrentContext == 0)");
                    return string.Empty;
                }

                string vendor = Marshal.PtrToStringAnsi(glGetString(GL_VENDOR)) ?? "";
                string renderer = Marshal.PtrToStringAnsi(glGetString(GL_RENDERER)) ?? "";
                string version = Marshal.PtrToStringAnsi(glGetString(GL_VERSION)) ?? "";
                sb.AppendLine($"  HGLRC=0x{ctx.ToInt64():X}");
                sb.AppendLine($"  GL_VENDOR   = {vendor}");
                sb.AppendLine($"  GL_RENDERER = {renderer}");
                sb.AppendLine($"  GL_VERSION  = {version}");
                return renderer;
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  查询 OpenGL 失败: {ex.Message}");
                return string.Empty;
            }
        }

        private record DxgiInfo(uint Index, string Name, LUID Luid, bool IsSoftware, List<string> Outputs);

        private static List<DxgiInfo> DumpDxgiAdapters(StringBuilder sb)
        {
            var list = new List<DxgiInfo>();
            Guid iid = typeof(IDXGIFactory1).GUID;
            int hr = CreateDXGIFactory1(ref iid, out IDXGIFactory1? factory);
            if (hr < 0 || factory == null)
            {
                sb.AppendLine($"  CreateDXGIFactory1 失败: 0x{hr:X8}");
                return list;
            }

            try
            {
                for (uint i = 0; factory.EnumAdapters1(i, out IDXGIAdapter1? adapter) == 0 && adapter != null; i++)
                {
                    try
                    {
                        adapter.GetDesc1(out DXGI_ADAPTER_DESC1 desc);
                        bool isSoftware = (desc.Flags & 2) != 0; // DXGI_ADAPTER_FLAG_SOFTWARE
                        var outputs = new List<string>();

                        for (uint o = 0; adapter.EnumOutputs(o, out IDXGIOutput? output) == 0 && output != null; o++)
                        {
                            try
                            {
                                output.GetDesc(out DXGI_OUTPUT_DESC oDesc);
                                outputs.Add($"{oDesc.DeviceName}(HMON=0x{oDesc.Monitor.ToInt64():X}, Desktop={oDesc.AttachedToDesktop})");
                            }
                            finally
                            {
                                Marshal.ReleaseComObject(output);
                            }
                        }

                        var info = new DxgiInfo(i, desc.Description, desc.AdapterLuid, isSoftware, outputs);
                        list.Add(info);

                        string outStr = outputs.Count > 0 ? string.Join(", ", outputs) : "无显示输出 (Headless)";
                        sb.AppendLine($"  [DXGI #{i}] {desc.Description} | LUID={desc.AdapterLuid} | Vendor=0x{desc.VendorId:X4} | 显存={desc.DedicatedVideoMemory.ToUInt64() / (1024 * 1024)}MB | Software={isSoftware} | 输出={outStr}");
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(adapter);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(factory);
            }

            return list;
        }

        private record D3D9Info(uint Index, string Description, string DeviceName, LUID Luid, IntPtr Monitor);

        private static List<D3D9Info> DumpD3D9ExAdapters(StringBuilder sb)
        {
            var list = new List<D3D9Info>();
            int hr = Direct3DCreate9Ex(32 /* D3D_SDK_VERSION */, out IDirect3D9Ex? d3d9);
            if (hr < 0 || d3d9 == null)
            {
                sb.AppendLine($"  Direct3DCreate9Ex 失败: 0x{hr:X8}");
                return list;
            }

            try
            {
                uint count = d3d9.GetAdapterCount();
                sb.AppendLine($"  D3D9Ex 可枚举适配器数量: {count}");
                for (uint i = 0; i < count; i++)
                {
                    d3d9.GetAdapterIdentifier(i, 0, out D3DADAPTER_IDENTIFIER9 id);
                    d3d9.GetAdapterLUID(i, out LUID luid);
                    IntPtr hMon = d3d9.GetAdapterMonitor(i);

                    var info = new D3D9Info(i, id.Description, id.DeviceName, luid, hMon);
                    list.Add(info);
                    sb.AppendLine($"  [D3D9 #{i}] {id.Description} | Device={id.DeviceName} | LUID={luid} | Vendor=0x{id.VendorId:X4} | HMON=0x{hMon.ToInt64():X}");
                }
            }
            finally
            {
                Marshal.ReleaseComObject(d3d9);
            }

            return list;
        }

        private static LUID? InspectD3D11Device(StringBuilder sb, string label, IntPtr d3d11DevicePtr)
        {
            if (d3d11DevicePtr == IntPtr.Zero)
            {
                sb.AppendLine($"  {label}: <未传入 / IntPtr.Zero>");
                return null;
            }

            object? obj = null;
            IDXGIAdapter? adapter = null;
            try
            {
                obj = Marshal.GetUniqueObjectForIUnknown(d3d11DevicePtr);
                var dxgiDev = (IDXGIDevice)obj;
                int hr = dxgiDev.GetAdapter(out adapter);
                if (hr < 0 || adapter == null)
                {
                    sb.AppendLine($"  {label}: IDXGIDevice.GetAdapter 失败 0x{hr:X8}");
                    return null;
                }

                adapter.GetDesc(out DXGI_ADAPTER_DESC desc);
                sb.AppendLine($"  {label}: 所属显卡 = {desc.Description} | LUID={desc.AdapterLuid}");
                return desc.AdapterLuid;
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  {label}: 解析失败 ({ex.Message})");
                return null;
            }
            finally
            {
                if (adapter != null) Marshal.ReleaseComObject(adapter);
                if (obj != null) Marshal.ReleaseComObject(obj);
            }
        }

        private static LUID? InspectD3D9Surface(StringBuilder sb, string label, IntPtr d3d9SurfacePtr, List<D3D9Info> d3d9Adapters)
        {
            if (d3d9SurfacePtr == IntPtr.Zero)
            {
                sb.AppendLine($"  {label}: <未传入 / IntPtr.Zero>");
                return null;
            }

            object? obj = null;
            IDirect3DDevice9? dev = null;
            try
            {
                obj = Marshal.GetUniqueObjectForIUnknown(d3d9SurfacePtr);
                var res = (IDirect3DResource9)obj;
                int hr = res.GetDevice(out dev);
                if (hr < 0 || dev == null)
                {
                    sb.AppendLine($"  {label}: IDirect3DResource9.GetDevice 失败 0x{hr:X8}");
                    return null;
                }

                hr = dev.GetCreationParameters(out D3DDEVICE_CREATION_PARAMETERS cp);
                if (hr < 0)
                {
                    sb.AppendLine($"  {label}: GetCreationParameters 失败 0x{hr:X8}");
                    return null;
                }

                var matched = d3d9Adapters.Find(a => a.Index == cp.AdapterOrdinal);
                if (matched != null)
                {
                    sb.AppendLine($"  {label}: AdapterOrdinal=#{cp.AdapterOrdinal} ({matched.Description}) | LUID={matched.Luid} | FocusHWND=0x{cp.hFocusWindow.ToInt64():X}");
                    return matched.Luid;
                }

                sb.AppendLine($"  {label}: AdapterOrdinal=#{cp.AdapterOrdinal} (未在 D3D9 列表中找到)");
                return null;
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  {label}: 解析失败 ({ex.Message})");
                return null;
            }
            finally
            {
                if (dev != null) Marshal.ReleaseComObject(dev);
                if (obj != null) Marshal.ReleaseComObject(obj);
            }
        }

        private static void Analyze(
            StringBuilder sb,
            string glRenderer,
            List<DxgiInfo> dxgiList,
            List<D3D9Info> d3d9List,
            LUID? d11Luid1,
            LUID? d11Luid2,
            LUID? d9SurfLuid)
        {
            if (dxgiList.Count == 0)
            {
                sb.AppendLine("  [错误] 未枚举到 DXGI 适配器。");
                return;
            }

            var win11Preferred = dxgiList[0];
            sb.AppendLine($"  * Win11 分配给本进程的首选卡 (DXGI #0): {win11Preferred.Name} (LUID={win11Preferred.Luid})");

            if (win11Preferred.Outputs.Count == 0)
            {
                sb.AppendLine("  [关键发现] DXGI #0 没有任何显示输出 (Headless / 未插显示器)！");
            }

            var matchingD3D9 = d3d9List.Find(a => a.Luid.Equals(win11Preferred.Luid));
            if (matchingD3D9 == null)
            {
                sb.AppendLine("  [致命冲突] D3D9Ex 枚举列表中【不存在】DXGI #0 的 LUID！");
                sb.AppendLine("    -> 原因：第 2 张显卡没有接显示器或未激活桌面扩展，D3D9Ex 无法创建无头显卡设备。");
                sb.AppendLine("    -> 后果：D3D9Ex 只能退回第 1 张卡，与第 2 张卡的 D3D11/OpenGL 跨卡共享纹理必败！");
                sb.AppendLine("    -> 解决：给第 2 张卡插显示器/显卡欺骗器并扩展屏幕；或改用 HwndHost+DXGI SwapChain 替代 D3DImage。");
            }
            else if (matchingD3D9.Index != 0)
            {
                sb.AppendLine($"  [可修复冲突] D3D9Ex 默认卡(#0, LUID={d3d9List[0].Luid}) 与 DXGI #0 (LUID={win11Preferred.Luid}) 不一致！");
                sb.AppendLine($"    -> 解决：创建 D3D9Ex 设备时，不要传 D3DADAPTER_DEFAULT(0) 或用窗口句柄反查，请显式传入 AdapterIndex = {matchingD3D9.Index}！");
            }
            else
            {
                sb.AppendLine("  [正常] DXGI #0 与 D3D9Ex #0 的 LUID 一致。");
            }

            if (!string.IsNullOrEmpty(glRenderer) && !win11Preferred.Name.Contains(glRenderer, StringComparison.OrdinalIgnoreCase) && !glRenderer.Contains(win11Preferred.Name, StringComparison.OrdinalIgnoreCase))
            {
                sb.AppendLine($"  [警告] OpenGL 渲染器 ({glRenderer}) 与 DXGI #0 ({win11Preferred.Name}) 名称不匹配，请检查是否跨卡运行！");
            }

            if (d11Luid1.HasValue && !d11Luid1.Value.Equals(win11Preferred.Luid))
            {
                sb.AppendLine($"  [警告] SharedTexture.d11_device (LUID={d11Luid1}) 未建在 DXGI #0 (LUID={win11Preferred.Luid}) 上！");
            }

            if (d11Luid1.HasValue && d9SurfLuid.HasValue && !d11Luid1.Value.Equals(d9SurfLuid.Value))
            {
                sb.AppendLine($"  [实锤失败原因] d11_device (LUID={d11Luid1}) 与 d9_surface (LUID={d9SurfLuid}) 不在同一张显卡上！共享句柄无法跨 LUID 打开。");
            }

            if (d11Luid1.HasValue && d11Luid2.HasValue && !d11Luid1.Value.Equals(d11Luid2.Value))
            {
                sb.AppendLine($"  [警告] d11_device (LUID={d11Luid1}) 与 dc2 (LUID={d11Luid2}) 不在同一张显卡上！");
            }
        }

        #endregion

        #region Win32 / OpenGL / DXGI / D3D9Ex 原生定义

        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint GL_VENDOR = 0x1F00;
        private const uint GL_RENDERER = 0x1F01;
        private const uint GL_VERSION = 0x1F02;

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

        [DllImport("opengl32.dll")]
        private static extern IntPtr wglGetCurrentContext();

        [DllImport("opengl32.dll")]
        private static extern IntPtr glGetString(uint name);

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IDXGIFactory1 ppFactory);

        [DllImport("d3d9.dll")]
        private static extern int Direct3DCreate9Ex(uint SDKVersion, out IDirect3D9Ex ppD3D);

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID : IEquatable<LUID>
        {
            public uint LowPart;
            public int HighPart;
            public bool Equals(LUID other) => LowPart == other.LowPart && HighPart == other.HighPart;
            public override string ToString() => $"0x{HighPart:X8}_{LowPart:X8}";
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left, top, right, bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DXGI_ADAPTER_DESC
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public UIntPtr DedicatedVideoMemory;
            public UIntPtr DedicatedSystemMemory;
            public UIntPtr SharedSystemMemory;
            public LUID AdapterLuid;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DXGI_ADAPTER_DESC1
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public UIntPtr DedicatedVideoMemory;
            public UIntPtr DedicatedSystemMemory;
            public UIntPtr SharedSystemMemory;
            public LUID AdapterLuid;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DXGI_OUTPUT_DESC
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            public RECT DesktopCoordinates;
            [MarshalAs(UnmanagedType.Bool)]
            public bool AttachedToDesktop;
            public int Rotation;
            public IntPtr Monitor;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        private struct D3DADAPTER_IDENTIFIER9
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 512)]
            public string Driver;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 512)]
            public string Description;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            public long DriverVersion;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public Guid DeviceIdentifier;
            public uint WHQLLevel;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DDEVICE_CREATION_PARAMETERS
        {
            public uint AdapterOrdinal;
            public uint DeviceType;
            public IntPtr hFocusWindow;
            public uint BehaviorFlags;
        }

        [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIFactory1
        {
            // IDXGIObject
            [PreserveSig] int SetPrivateData(ref Guid Name, uint DataSize, IntPtr pData);
            [PreserveSig] int SetPrivateDataInterface(ref Guid Name, IntPtr pUnknown);
            [PreserveSig] int GetPrivateData(ref Guid Name, ref uint pDataSize, IntPtr pData);
            [PreserveSig] int GetParent(ref Guid riid, out IntPtr ppParent);
            // IDXGIFactory
            [PreserveSig] int EnumAdapters(uint Adapter, out IntPtr ppAdapter);
            [PreserveSig] int MakeWindowAssociation(IntPtr WindowHandle, uint Flags);
            [PreserveSig] int GetWindowAssociation(out IntPtr pWindowHandle);
            [PreserveSig] int CreateSwapChain(IntPtr pDevice, IntPtr pDesc, out IntPtr ppSwapChain);
            [PreserveSig] int CreateSoftwareAdapter(IntPtr Module, out IntPtr ppAdapter);
            // IDXGIFactory1
            [PreserveSig] int EnumAdapters1(uint Adapter, out IDXGIAdapter1? ppAdapter);
            [PreserveSig][return: MarshalAs(UnmanagedType.Bool)] bool IsCurrent();
        }

        [ComImport, Guid("2411E7E1-12AC-4CCF-BD14-9798E8534DC0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIAdapter
        {
            // IDXGIObject
            [PreserveSig] int SetPrivateData(ref Guid Name, uint DataSize, IntPtr pData);
            [PreserveSig] int SetPrivateDataInterface(ref Guid Name, IntPtr pUnknown);
            [PreserveSig] int GetPrivateData(ref Guid Name, ref uint pDataSize, IntPtr pData);
            [PreserveSig] int GetParent(ref Guid riid, out IntPtr ppParent);
            // IDXGIAdapter
            [PreserveSig] int EnumOutputs(uint Output, out IDXGIOutput? ppOutput);
            [PreserveSig] int GetDesc(out DXGI_ADAPTER_DESC pDesc);
            [PreserveSig] int CheckInterfaceSupport(ref Guid InterfaceName, out long pUMDVersion);
        }

        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIAdapter1
        {
            // IDXGIObject
            [PreserveSig] int SetPrivateData(ref Guid Name, uint DataSize, IntPtr pData);
            [PreserveSig] int SetPrivateDataInterface(ref Guid Name, IntPtr pUnknown);
            [PreserveSig] int GetPrivateData(ref Guid Name, ref uint pDataSize, IntPtr pData);
            [PreserveSig] int GetParent(ref Guid riid, out IntPtr ppParent);
            // IDXGIAdapter
            [PreserveSig] int EnumOutputs(uint Output, out IDXGIOutput? ppOutput);
            [PreserveSig] int GetDesc(out DXGI_ADAPTER_DESC pDesc);
            [PreserveSig] int CheckInterfaceSupport(ref Guid InterfaceName, out long pUMDVersion);
            // IDXGIAdapter1
            [PreserveSig] int GetDesc1(out DXGI_ADAPTER_DESC1 pDesc);
        }

        [ComImport, Guid("ae02eedb-c735-4690-8d52-5a8dc20213aa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIOutput
        {
            // IDXGIObject
            [PreserveSig] int SetPrivateData(ref Guid Name, uint DataSize, IntPtr pData);
            [PreserveSig] int SetPrivateDataInterface(ref Guid Name, IntPtr pUnknown);
            [PreserveSig] int GetPrivateData(ref Guid Name, ref uint pDataSize, IntPtr pData);
            [PreserveSig] int GetParent(ref Guid riid, out IntPtr ppParent);
            // IDXGIOutput
            [PreserveSig] int GetDesc(out DXGI_OUTPUT_DESC pDesc);
        }

        [ComImport, Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIDevice
        {
            // IDXGIObject
            [PreserveSig] int SetPrivateData(ref Guid Name, uint DataSize, IntPtr pData);
            [PreserveSig] int SetPrivateDataInterface(ref Guid Name, IntPtr pUnknown);
            [PreserveSig] int GetPrivateData(ref Guid Name, ref uint pDataSize, IntPtr pData);
            [PreserveSig] int GetParent(ref Guid riid, out IntPtr ppParent);
            // IDXGIDevice
            [PreserveSig] int GetAdapter(out IDXGIAdapter? pAdapter);
        }

        [ComImport, Guid("02177241-69FC-400C-8FF1-93A44DF6861D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDirect3D9Ex
        {
            // IDirect3D9
            [PreserveSig] int RegisterSoftwareDevice(IntPtr pInitializeFunction);
            [PreserveSig] uint GetAdapterCount();
            [PreserveSig] int GetAdapterIdentifier(uint Adapter, uint Flags, out D3DADAPTER_IDENTIFIER9 pIdentifier);
            [PreserveSig] uint GetAdapterModeCount(uint Adapter, int Format);
            [PreserveSig] int EnumAdapterModes(uint Adapter, int Format, uint Mode, IntPtr pMode);
            [PreserveSig] int GetAdapterDisplayMode(uint Adapter, IntPtr pMode);
            [PreserveSig] int CheckDeviceType(uint Adapter, int DevType, int AdapterFormat, int BackBufferFormat, [MarshalAs(UnmanagedType.Bool)] bool bWindowed);
            [PreserveSig] int CheckDeviceFormat(uint Adapter, int DeviceType, int AdapterFormat, uint Usage, int RType, int CheckFormat);
            [PreserveSig] int CheckDeviceMultiSampleType(uint Adapter, int DeviceType, int SurfaceFormat, [MarshalAs(UnmanagedType.Bool)] bool Windowed, int MultiSampleType, out uint pQualityLevels);
            [PreserveSig] int CheckDepthStencilMatch(uint Adapter, int DeviceType, int AdapterFormat, int RenderTargetFormat, int DepthStencilFormat);
            [PreserveSig] int CheckDeviceFormatConversion(uint Adapter, int DeviceType, int SourceFormat, int TargetFormat);
            [PreserveSig] int GetDeviceCaps(uint Adapter, int DeviceType, IntPtr pCaps);
            [PreserveSig] IntPtr GetAdapterMonitor(uint Adapter);
            [PreserveSig] int CreateDevice(uint Adapter, int DeviceType, IntPtr hFocusWindow, uint BehaviorFlags, IntPtr pPresentationParameters, out IntPtr ppReturnedDeviceInterface);
            // IDirect3D9Ex
            [PreserveSig] uint GetAdapterModeCountEx(uint Adapter, IntPtr pFilter);
            [PreserveSig] int EnumAdapterModesEx(uint Adapter, IntPtr pFilter, uint Mode, IntPtr pMode);
            [PreserveSig] int GetAdapterDisplayModeEx(uint Adapter, IntPtr pMode, IntPtr pRotation);
            [PreserveSig] int CreateDeviceEx(uint Adapter, int DeviceType, IntPtr hFocusWindow, uint BehaviorFlags, IntPtr pPresentationParameters, IntPtr pFullscreenDisplayMode, out IntPtr ppReturnedDeviceInterface);
            [PreserveSig] int GetAdapterLUID(uint Adapter, out LUID pLUID);
        }

        [ComImport, Guid("05EEC05D-8F7D-4362-B999-D1BAF357C704"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDirect3DResource9
        {
            [PreserveSig] int GetDevice(out IDirect3DDevice9? ppDevice);
        }

        [ComImport, Guid("D0223B96-BF7A-43fd-92BD-A43B0D82B9EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDirect3DDevice9
        {
            [PreserveSig] int TestCooperativeLevel();
            [PreserveSig] uint GetAvailableTextureMem();
            [PreserveSig] int EvictManagedResources();
            [PreserveSig] int GetDirect3D(out IntPtr ppD3D9);
            [PreserveSig] int GetDeviceCaps(IntPtr pCaps);
            [PreserveSig] int GetDisplayMode(uint iSwapChain, IntPtr pMode);
            [PreserveSig] int GetCreationParameters(out D3DDEVICE_CREATION_PARAMETERS pParameters);
        }

        #endregion
    }
}
