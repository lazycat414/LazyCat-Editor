using System.Runtime.InteropServices;

namespace LazyCat.Interop
{
    public sealed class GpuResolveResult
    {
        public ulong Luid { get; init; }
        public string LuidString { get; init; } = string.Empty;
        public string AdapterName { get; init; } = string.Empty;
        public uint DxgiIndex { get; init; }
        public int D3d9Index { get; init; } = -1;
        public string GlVendor { get; init; } = string.Empty;
        public string GlRenderer { get; init; } = string.Empty;
        public string ResolveMethod { get; init; } = string.Empty;
        public string Summary { get; init; } = string.Empty;
    }

    /// <summary>
    /// 在当前线程已激活 OpenGL 上下文的前提下，解析 OpenGL 实际所在显卡的 LUID，
    /// 供 D3D11 与 D3D9Ex 严格对齐到同一张 GPU。
    /// </summary>
    public static class GpuAdapterResolver
    {
        public static GpuResolveResult ResolveForCurrentOpenGL()
        {
            var dxgiList = EnumDxgiAdapters();
            if (dxgiList.Count == 0)
                throw new InvalidOperationException("未枚举到任何 DXGI 显卡适配器。");

            var d3d9List = EnumD3D9ExAdapters();

            string glVendor = GetGlString(GL_VENDOR);
            string glRenderer = GetGlString(GL_RENDERER);

            // 1. 优先通过 GL_EXT_memory_object_win32 获取 OpenGL 精确 LUID
            LUID? glLuid = TryGetOpenGLLuid();
            DxgiEntry? targetDxgi = null;
            string method;

            if (glLuid.HasValue)
            {
                targetDxgi = dxgiList.Find(a => a.Luid.Equals(glLuid.Value));
                method = targetDxgi != null ? "GL_DEVICE_LUID_EXT 精确匹配" : "GL_DEVICE_LUID_EXT 未命中 DXGI，回退匹配";
            }
            else
            {
                method = "GL_RENDERER 字符串匹配";
            }

            // 2. 若驱动不支持 GL_DEVICE_LUID_EXT，则按 GL_VENDOR + GL_RENDERER 匹配 DXGI
            if (targetDxgi == null && !string.IsNullOrEmpty(glRenderer))
            {
                targetDxgi = MatchDxgiByRenderer(dxgiList, glVendor, glRenderer);
            }

            // 3. 兜底：若当前线程无 GL 上下文或无法识别，选第一个在 D3D9Ex 中也存在的硬件 DXGI 适配器
            if (targetDxgi == null)
            {
                method = "兜底选卡 (首个可用硬件 DXGI/D3D9Ex 适配器)";
                targetDxgi = dxgiList.Find(a => !a.IsSoftware && d3d9List.Exists(d => d.Luid.Equals(a.Luid)))
                             ?? dxgiList[0];
            }

            var d3d9Matched = d3d9List.Find(d => d.Luid.Equals(targetDxgi.Luid));
            int d3d9Index = d3d9Matched != null ? (int)d3d9Matched.Index : -1;

            ulong luidU64 = targetDxgi.Luid.ToUInt64();
            string summary =
                $"方法={method} | GL=[{glRenderer}] | 目标显卡=[{targetDxgi.Name}] " +
                $"LUID={targetDxgi.Luid} (0x{luidU64:X16}) | DXGI=#{targetDxgi.Index} | " +
                $"D3D9Ex={(d3d9Index >= 0 ? $"#{d3d9Index}" : "无匹配")}";

            return new GpuResolveResult
            {
                Luid = luidU64,
                LuidString = targetDxgi.Luid.ToString(),
                AdapterName = targetDxgi.Name,
                DxgiIndex = targetDxgi.Index,
                D3d9Index = d3d9Index,
                GlVendor = glVendor,
                GlRenderer = glRenderer,
                ResolveMethod = method,
                Summary = summary
            };
        }

        #region OpenGL 查询

        private const uint GL_VENDOR = 0x1F00;
        private const uint GL_RENDERER = 0x1F01;
        private const uint GL_EXTENSIONS = 0x1F03;
        private const uint GL_NUM_EXTENSIONS = 0x821D;
        private const uint GL_DEVICE_LUID_EXT = 0x9599;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr GlGetStringiDelegate(uint name, uint index);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void GlGetUnsignedBytevExtDelegate(uint pname, [Out] byte[] data);

        private static string GetGlString(uint name)
        {
            if (wglGetCurrentContext() == IntPtr.Zero) return string.Empty;
            return Marshal.PtrToStringAnsi(glGetString(name)) ?? string.Empty;
        }

        private static bool HasGlExtension(string extName)
        {
            IntPtr getStringiPtr = wglGetProcAddress("glGetStringi");
            if (IsValidGlProc(getStringiPtr))
            {
                var glGetStringi = Marshal.GetDelegateForFunctionPointer<GlGetStringiDelegate>(getStringiPtr);
                glGetIntegerv(GL_NUM_EXTENSIONS, out int count);
                for (uint i = 0; i < count; i++)
                {
                    string? ext = Marshal.PtrToStringAnsi(glGetStringi(GL_EXTENSIONS, i));
                    if (string.Equals(ext, extName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                return false;
            }

            string all = GetGlString(GL_EXTENSIONS);
            return all.Contains(extName, StringComparison.OrdinalIgnoreCase);
        }

        private static LUID? TryGetOpenGLLuid()
        {
            if (wglGetCurrentContext() == IntPtr.Zero) return null;
            if (!HasGlExtension("GL_EXT_memory_object_win32")) return null;

            IntPtr fnPtr = wglGetProcAddress("glGetUnsignedBytevEXT");
            if (!IsValidGlProc(fnPtr)) return null;

            // 先清掉历史 GL 错误
            while (glGetError() != 0) { }

            var glGetUnsignedBytevEXT = Marshal.GetDelegateForFunctionPointer<GlGetUnsignedBytevExtDelegate>(fnPtr);
            byte[] bytes = new byte[8];
            glGetUnsignedBytevEXT(GL_DEVICE_LUID_EXT, bytes);

            if (glGetError() != 0) return null;

            var luid = new LUID
            {
                LowPart = BitConverter.ToUInt32(bytes, 0),
                HighPart = BitConverter.ToInt32(bytes, 4)
            };

            if (luid.LowPart == 0 && luid.HighPart == 0) return null;
            return luid;
        }

        private static bool IsValidGlProc(IntPtr ptr)
        {
            long v = ptr.ToInt64();
            return v != 0 && v != 1 && v != 2 && v != 3 && v != -1;
        }

        private static DxgiEntry? MatchDxgiByRenderer(List<DxgiEntry> list, string vendor, string renderer)
        {
            uint expectedVendorId = 0;
            if (vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) expectedVendorId = 0x10DE;
            else if (vendor.Contains("AMD", StringComparison.OrdinalIgnoreCase) || vendor.Contains("ATI", StringComparison.OrdinalIgnoreCase)) expectedVendorId = 0x1002;
            else if (vendor.Contains("Intel", StringComparison.OrdinalIgnoreCase)) expectedVendorId = 0x8086;

            string cleanRenderer = renderer.Split('/')[0]
                .Replace("(R)", "", StringComparison.OrdinalIgnoreCase)
                .Replace("(TM)", "", StringComparison.OrdinalIgnoreCase)
                .Trim();

            DxgiEntry? sameVendorFallback = null;
            foreach (var item in list)
            {
                if (item.IsSoftware) continue;
                if (expectedVendorId != 0 && item.VendorId != expectedVendorId) continue;

                string cleanDesc = item.Name
                    .Replace("(R)", "", StringComparison.OrdinalIgnoreCase)
                    .Replace("(TM)", "", StringComparison.OrdinalIgnoreCase)
                    .Trim();

                if (cleanDesc.Contains(cleanRenderer, StringComparison.OrdinalIgnoreCase) ||
                    cleanRenderer.Contains(cleanDesc, StringComparison.OrdinalIgnoreCase))
                {
                    return item;
                }

                sameVendorFallback ??= item;
            }

            return sameVendorFallback;
        }

        #endregion

        #region DXGI / D3D9Ex 枚举

        private sealed record DxgiEntry(uint Index, string Name, uint VendorId, LUID Luid, bool IsSoftware);
        private sealed record D3D9Entry(uint Index, LUID Luid);

        private static List<DxgiEntry> EnumDxgiAdapters()
        {
            var result = new List<DxgiEntry>();
            Guid iid = typeof(IDXGIFactory1).GUID;
            if (CreateDXGIFactory1(ref iid, out IDXGIFactory1? factory) < 0 || factory == null)
                return result;

            try
            {
                for (uint i = 0; factory.EnumAdapters1(i, out IDXGIAdapter1? adapter) >= 0 && adapter != null; i++)
                {
                    try
                    {
                        adapter.GetDesc1(out DXGI_ADAPTER_DESC1 desc);
                        bool isSoftware = (desc.Flags & 2) != 0;
                        result.Add(new DxgiEntry(i, desc.Description, desc.VendorId, desc.AdapterLuid, isSoftware));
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

            return result;
        }

        private static List<D3D9Entry> EnumD3D9ExAdapters()
        {
            var result = new List<D3D9Entry>();
            if (Direct3DCreate9Ex(32, out IDirect3D9Ex? d3d9) < 0 || d3d9 == null)
                return result;

            try
            {
                uint count = d3d9.GetAdapterCount();
                for (uint i = 0; i < count; i++)
                {
                    if (d3d9.GetAdapterLUID(i, out LUID luid) >= 0)
                        result.Add(new D3D9Entry(i, luid));
                }
            }
            finally
            {
                Marshal.ReleaseComObject(d3d9);
            }

            return result;
        }

        #endregion

        #region Win32 / OpenGL / DXGI / D3D9Ex Native

        [DllImport("opengl32.dll")]
        private static extern IntPtr wglGetCurrentContext();

        [DllImport("opengl32.dll")]
        private static extern IntPtr glGetString(uint name);

        [DllImport("opengl32.dll")]
        private static extern void glGetIntegerv(uint pname, out int data);

        [DllImport("opengl32.dll")]
        private static extern uint glGetError();

        [DllImport("opengl32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern IntPtr wglGetProcAddress(string procName);

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IDXGIFactory1? ppFactory);

        [DllImport("d3d9.dll")]
        private static extern int Direct3DCreate9Ex(uint SDKVersion, out IDirect3D9Ex? ppD3D);

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID : IEquatable<LUID>
        {
            public uint LowPart;
            public int HighPart;
            public bool Equals(LUID other) => LowPart == other.LowPart && HighPart == other.HighPart;
            public ulong ToUInt64() => ((ulong)(uint)HighPart << 32) | LowPart;
            public override string ToString() => $"0x{HighPart:X8}_{LowPart:X8}";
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

        [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIFactory1
        {
            [PreserveSig] int SetPrivateData(ref Guid Name, uint DataSize, IntPtr pData);
            [PreserveSig] int SetPrivateDataInterface(ref Guid Name, IntPtr pUnknown);
            [PreserveSig] int GetPrivateData(ref Guid Name, ref uint pDataSize, IntPtr pData);
            [PreserveSig] int GetParent(ref Guid riid, out IntPtr ppParent);
            [PreserveSig] int EnumAdapters(uint Adapter, out IntPtr ppAdapter);
            [PreserveSig] int MakeWindowAssociation(IntPtr WindowHandle, uint Flags);
            [PreserveSig] int GetWindowAssociation(out IntPtr pWindowHandle);
            [PreserveSig] int CreateSwapChain(IntPtr pDevice, IntPtr pDesc, out IntPtr ppSwapChain);
            [PreserveSig] int CreateSoftwareAdapter(IntPtr Module, out IntPtr ppAdapter);
            [PreserveSig] int EnumAdapters1(uint Adapter, out IDXGIAdapter1? ppAdapter);
            [PreserveSig][return: MarshalAs(UnmanagedType.Bool)] bool IsCurrent();
        }

        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIAdapter1
        {
            [PreserveSig] int SetPrivateData(ref Guid Name, uint DataSize, IntPtr pData);
            [PreserveSig] int SetPrivateDataInterface(ref Guid Name, IntPtr pUnknown);
            [PreserveSig] int GetPrivateData(ref Guid Name, ref uint pDataSize, IntPtr pData);
            [PreserveSig] int GetParent(ref Guid riid, out IntPtr ppParent);
            [PreserveSig] int EnumOutputs(uint Output, out IntPtr ppOutput);
            [PreserveSig] int GetDesc(out IntPtr pDesc);
            [PreserveSig] int CheckInterfaceSupport(ref Guid InterfaceName, out long pUMDVersion);
            [PreserveSig] int GetDesc1(out DXGI_ADAPTER_DESC1 pDesc);
        }

        [ComImport, Guid("02177241-69FC-400C-8FF1-93A44DF6861D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDirect3D9Ex
        {
            [PreserveSig] int RegisterSoftwareDevice(IntPtr pInitializeFunction);
            [PreserveSig] uint GetAdapterCount();
            [PreserveSig] int GetAdapterIdentifier(uint Adapter, uint Flags, IntPtr pIdentifier);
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
            [PreserveSig] uint GetAdapterModeCountEx(uint Adapter, IntPtr pFilter);
            [PreserveSig] int EnumAdapterModesEx(uint Adapter, IntPtr pFilter, uint Mode, IntPtr pMode);
            [PreserveSig] int GetAdapterDisplayModeEx(uint Adapter, IntPtr pMode, IntPtr pRotation);
            [PreserveSig] int CreateDeviceEx(uint Adapter, int DeviceType, IntPtr hFocusWindow, uint BehaviorFlags, IntPtr pPresentationParameters, IntPtr pFullscreenDisplayMode, out IntPtr ppReturnedDeviceInterface);
            [PreserveSig] int GetAdapterLUID(uint Adapter, out LUID pLUID);
        }

        #endregion
    }
}