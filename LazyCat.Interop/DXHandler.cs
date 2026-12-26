using LazyCat.Core;
using LazyCat.Core.Dto;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using Silk.NET.Direct3D9;
using Silk.NET.DXGI;
using System.Runtime.InteropServices;

namespace LazyCat.Interop
{
    static internal class DXEM
    {
        static public unsafe nint FindAdapterByLuid(ulong targetLuid)
        {
            var dxgi = DXGI.GetApi(null);
            IDXGIFactory1* factory = null;
            Guid factoryGuid = IDXGIFactory1.Guid;
            int hr = dxgi.CreateDXGIFactory1(&factoryGuid, (void**)&factory);
            if (hr < 0 || factory == null)
                throw new Exception($"CreateDXGIFactory1 失败: 0x{hr:X8}");

            try
            {
                uint adapterIndex = 0;
                IDXGIAdapter1* adapter = null;
                while (factory->EnumAdapters1(adapterIndex, &adapter) >= 0 && adapter != null)
                {
                    AdapterDesc1 desc;
                    adapter->GetDesc1(&desc);
                    ulong luid = *(ulong*)&desc.AdapterLuid;

                    if (luid == targetLuid)
                    {
                        return (nint)adapter;
                    }

                    adapter->Release();
                    adapter = null;
                    adapterIndex++;
                }

                return nint.Zero;
            }
            finally
            {
                factory->Release();
            }
        }

        static public DXDeviceInfo GetDXGIAdapterByLuid(ulong targetLuid)
        {
            nint adapter = FindAdapterByLuid(targetLuid);
            if (adapter == nint.Zero)
                throw new InvalidOperationException($"未在 DXGI 中找到目标 LUID=0x{targetLuid:X16} 对应的显卡适配器。");

            return new DXDeviceInfo(adapter, targetLuid);
        }

        static public unsafe DXDeviceInfo GetDXGIAdapter(nint hwnd)
        {
            IntPtr hMonitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);

            MONITORINFOEX info = new MONITORINFOEX();
            info.cbSize = Marshal.SizeOf(info);
            GetMonitorInfo(hMonitor, ref info);
            string monitorName = info.szDevice;

            var dxgi = DXGI.GetApi(null);
            IDXGIFactory1* factory = null;
            Guid factoryGuid = IDXGIFactory1.Guid;
            int hr = dxgi.CreateDXGIFactory1(&factoryGuid, (void**)&factory);
            if (hr < 0 || factory == null)
                return DXDeviceInfo.Null;

            try
            {
                uint adapterIndex = 0;
                IDXGIAdapter1* adapter = null;
                while (factory->EnumAdapters1(adapterIndex, &adapter) >= 0 && adapter != null)
                {
                    uint outputIndex = 0;
                    IDXGIOutput* output = null;

                    while (adapter->EnumOutputs(outputIndex, &output) >= 0 && output != null)
                    {
                        OutputDesc desc;
                        output->GetDesc(&desc);
                        string outputName = Marshal.PtrToStringUni((IntPtr)desc.DeviceName);

                        if (outputName == monitorName)
                        {
                            output->Release();

                            AdapterDesc1 desc1;
                            adapter->GetDesc1(&desc1);
                            ulong luid = *(ulong*)&desc1.AdapterLuid;

                            return new((nint)adapter, luid);
                        }

                        output->Release();
                        output = null;
                        outputIndex++;
                    }

                    adapter->Release();
                    adapter = null;
                    adapterIndex++;
                }

                return DXDeviceInfo.Null;
            }
            finally
            {
                factory->Release();
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFOEX
        {
            public int cbSize;
            public Rect rcMonitor;
            public Rect rcWork;
            public uint dwFlags;
            [MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

        private const uint MONITOR_DEFAULTTONEAREST = 2;
    }

    abstract public class DXHanderBase : IDXHander
    {
        protected readonly DX11Context d11;

        readonly DXDeviceInfo device_info;

        public DXDeviceInfo DXDevice => device_info;

        public DXHanderBase(DXDeviceInfo info)
        {
            device_info = info;

            if (device_info.IsNull) throw new Exception("DXDeviceInfo is null");

            d11 = new DX11Context(device_info.Adapter);
        }

        public unsafe nint GetDevice() => (nint)d11._device.Handle;

        public unsafe nint OpenSharedResource(nint SharedHandle)
        {
            ID3D11Device* pDevice = d11._device.Handle;
            void* handle = (void*)SharedHandle;

            Guid texture2DGuid = ID3D11Texture2D.Guid;
            ID3D11Texture2D* pImportedTexture = null;

            int hr = pDevice->OpenSharedResource(handle, ref texture2DGuid, (void**)&pImportedTexture);
            if (hr < 0)
            {
                throw new Exception($"OpenSharedResource 失败，HRESULT: 0x{hr:X}");
            }

            return (nint)pImportedTexture;
        }

        public unsafe SharedResourcePacket GetSharedHandle(SharedTextureInfo ti)
        {
            ID3D11Texture2D* pTexture = (ID3D11Texture2D*)ti.d11_shared_tex;
            Guid dxgiResourceGuid = IDXGIResource.Guid;
            IDXGIResource* pDXGIResource = null;

            int hr = pTexture->QueryInterface(ref dxgiResourceGuid, (void**)&pDXGIResource);
            if (hr < 0) throw new Exception("QueryInterface IDXGIResource 失败");

            void* sharedHandle = null;
            hr = pDXGIResource->GetSharedHandle(&sharedHandle);
            pDXGIResource->Release();

            if (hr < 0) throw new Exception("GetSharedHandle 失败");

            return new SharedResourcePacket
            {
                SharedHandle = (nint)sharedHandle,
                Width = ti.width,
                Height = ti.height,
                DrmFormat = 0,
                Stride = 0,
                Offset = 0
            };
        }

        public unsafe void Release(ref SharedTextureInfo ti)
        {
            if (ti.d9_surface != nint.Zero)
            {
                ((IDirect3DSurface9*)ti.d9_surface)->Release();
                ti.d9_surface = nint.Zero;
            }

            if (ti.d9_texture != nint.Zero)
            {
                ((IDirect3DTexture9*)ti.d9_texture)->Release();
                ti.d9_texture = nint.Zero;
            }

            if (ti.d11_shared_tex != nint.Zero)
            {
                ((ID3D11Texture2D*)ti.d11_shared_tex)->Release();
                ti.d11_shared_tex = nint.Zero;
            }
        }

        public abstract SharedTextureInfo CreateSharedTexture(int w, int h);
    }

    public class DXHander1 : DXHanderBase
    {
        readonly DX9Context d9;

        public DXHander1(nint editor_hwnd) : base(DXEM.GetDXGIAdapter(editor_hwnd))
        {
            d9 = new DX9Context(editor_hwnd, DXDevice.Adapter);
        }

        public DXHander1(nint editor_hwnd, ulong luid) : base(DXEM.GetDXGIAdapterByLuid(luid))
        {
            d9 = new DX9Context(editor_hwnd, DXDevice.Adapter);
        }

        public override SharedTextureInfo CreateSharedTexture(int w, int h)
        {
            unsafe
            {
                using ComPtr<ID3D11Texture2D> d11_tex = d11.CreateSharedTexture(w, h);

                IDirect3DTexture9* d9_tex = d9.GetD3D9Texture(d11_tex);

                IDirect3DSurface9* pSurface = null;
                int hr = d9_tex->GetSurfaceLevel(0, &pSurface);

                if (hr < 0 || pSurface == null)
                    throw new Exception("无法从纹理获取 Surface");

                SharedTextureInfo re;
                re.d11_shared_tex = (nint)d11_tex.Handle;
                re.d9_texture = (nint)d9_tex;
                re.d9_surface = (nint)pSurface;
                re.d11_device = (nint)d11._device.Handle;
                re.width = w;
                re.height = h;

                d11_tex.Handle->AddRef();

                return re;
            }
        }
    }

    public class DXHander2 : DXHanderBase
    {
        public DXHander2(nint hwnd) : base(DXEM.GetDXGIAdapter(hwnd))
        {

        }

        public DXHander2(nint hwnd, ulong targetLuid) : base(DXEM.GetDXGIAdapterByLuid(targetLuid))
        {

        }


        public override SharedTextureInfo CreateSharedTexture(int w, int h)
        {
            throw new NotImplementedException();
        }
    }
}