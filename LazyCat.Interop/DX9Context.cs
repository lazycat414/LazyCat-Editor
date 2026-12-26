using LazyCat.Core;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using Silk.NET.Direct3D9;
using Silk.NET.DXGI;

namespace LazyCat.Interop
{

    internal unsafe class DX9Context
    {
        private D3D9 _d3d9Ctx;

        private IDirect3DDevice9Ex* _device9Ex;

        // 修改：增加 adapterPtr 参数，确保匹配

        public DX9Context(IntPtr hwnd, nint dxgiAdapterPtr)
        {
            InitD3D9(hwnd, dxgiAdapterPtr);
        }

        void InitD3D9(IntPtr hwnd, nint dxgiAdapterPtr)
        {
            var d3d9_api = D3D9.GetApi(null);

            _d3d9Ctx = d3d9_api;

            // 1. 获取 D3D11 适配器的 LUID
            var dxgiAdapter = (IDXGIAdapter1*)dxgiAdapterPtr;
            AdapterDesc1 dxgiDesc;
            dxgiAdapter->GetDesc1(&dxgiDesc);
            var targetLuid = dxgiDesc.AdapterLuid;

            // 2. 创建 D3D9Ex 接口
            IDirect3D9Ex* ctx;
            d3d9_api.Direct3DCreate9Ex(D3D9.SdkVersion, &ctx);

            // 3. 寻找匹配的 D3D9 适配器索引
            uint adapterIndex = 0; // 默认 0 (主显卡)
            uint count = ctx->GetAdapterCount();
            bool found = false;

            for (uint i = 0; i < count; i++)
            {
                Luid d3d9Luid;
                // 获取 D3D9 对应索引的 LUID
                int hr = ctx->GetAdapterLUID(i, &d3d9Luid);
                if (hr >= 0)
                {
                    // 比较 LUID 的高位和低位
                    if (d3d9Luid.Low == targetLuid.Low &&
                        d3d9Luid.High == targetLuid.High)
                    {
                        adapterIndex = i;
                        found = true;
                        break;
                    }
                }
            }

            if (!found)
            {
                ILogger.GlobalLogger.Warning("警告：未找到匹配的 D3D9 适配器，将回退到默认适配器。");
            }

            // 4. 创建 DeviceEx
            var pp = new Silk.NET.Direct3D9.PresentParameters
            {
                Windowed = true,
                SwapEffect = Swapeffect.Discard,
                HDeviceWindow = hwnd,
                PresentationInterval = D3D9.PresentIntervalImmediate,
                BackBufferFormat = Silk.NET.Direct3D9.Format.A8R8G8B8 // 建议显式指定
            };

            uint behaviorFlags = D3D9.CreateHardwareVertexprocessing | D3D9.CreateMultithreaded;

            IDirect3DDevice9Ex* dev;
            // 使用寻找到的 adapterIndex
            int createHr = ctx->CreateDeviceEx(adapterIndex, Devtype.Hal, hwnd, behaviorFlags, &pp, null, &dev);

            if (createHr < 0) throw new Exception($"D3D9 Device 创建失败: {createHr:X}");

            _device9Ex = dev;

            // 释放临时接口
            ctx->Release();
        }

        public IDirect3DTexture9* GetD3D9Texture(ComPtr<ID3D11Texture2D> d3d11Texture)
        {
            // 1. 获取共享句柄
            void* pResource = null;
            Guid dxgiResourceGuid = IDXGIResource.Guid;
            d3d11Texture.Get().QueryInterface(&dxgiResourceGuid, &pResource);

            var dxgiResource = (IDXGIResource*)pResource;
            void* sharedHandle = null;
            dxgiResource->GetSharedHandle(&sharedHandle);
            dxgiResource->Release();

            // 2. 在 D3D9Ex 中创建共享纹理
            Texture2DDesc desc;
            d3d11Texture.Get().GetDesc(&desc);

            IDirect3DTexture9* d3d9Texture = null;

            // 重要：D3D11 纹理在创建时必须带上 ResourceOptionFlags.Shared 标志
            var hr = _device9Ex->CreateTexture(
                desc.Width,
                desc.Height,
                1,
                D3D9.UsageRendertarget,
                Silk.NET.Direct3D9.Format.A8R8G8B8,
                Pool.Default,
                &d3d9Texture,
                &sharedHandle // 传入提货码
            );

            if (hr < 0) throw new Exception($"D3D9 绑定共享纹理失败: {hr:X}");

            return d3d9Texture;
        }
    }
}
