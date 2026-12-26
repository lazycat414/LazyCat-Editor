using LazyCat.Core;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using Silk.NET.DXGI;

namespace LazyCat.Interop
{

    public unsafe class DX11Context : IDisposable
    {
        internal ComPtr<ID3D11Device> _device;

        private ComPtr<ID3D11DeviceContext> _deviceContext;

        private D3D11 _d3d11;
        public DX11Context(nint ada)
        {
            InitializeD3D11(ada);
        }

        public nint GetPtr() => (nint)_device.Handle;

        private void InitializeD3D11(nint ada)
        {
            // 1. 获取 D3D11 API 实例
            _d3d11 = D3D11.GetApi(null);

            // 2. 设置驱动类型和标志
            // D3D11_CREATE_DEVICE_BGRA_SUPPORT 是必须的，因为 WPF 的 Direct3DImage 兼容性要求 BGRA
            uint creationFlags = (uint)CreateDeviceFlag.BgraSupport;

#if DEBUG
            // 开发阶段可以开启调试层（需要安装 Windows SDK 图形辅助工具）
            creationFlags |= (uint)CreateDeviceFlag.Debug;
#endif

            // 3. 定义支持的特性等级
            D3DFeatureLevel[] featureLevels =
            [
            D3DFeatureLevel.Level111,
            D3DFeatureLevel.Level110,
            D3DFeatureLevel.Level101,
            D3DFeatureLevel.Level100
            ];

            // 4. 创建设备和上下文
            fixed (D3DFeatureLevel* pFeatureLevels = featureLevels)
            {
                ID3D11Device* pDevice = null;
                ID3D11DeviceContext* pContext = null;
                D3DFeatureLevel actualLevel = D3DFeatureLevel.Level110;

                D3DDriverType type = ada==nint.Zero? D3DDriverType.Hardware : D3DDriverType.Unknown;
                IDXGIAdapter* adapter = ada == nint.Zero ? null : (IDXGIAdapter*)ada;

                var hr = _d3d11.CreateDevice(
                    adapter,    
                    type,     
                    0,                          // 软件渲染器句柄 (不用)
                    creationFlags,              // 标志
                    pFeatureLevels,             // 请求等级列表
                    (uint)featureLevels.Length, // 等级数量
                    D3D11.SdkVersion,           // SDK 版本
                    &pDevice,                   // 输出设备指针
                    &actualLevel,               // 实际获得的等级
                    &pContext                   // 输出上下文指针
                );

                if (hr < 0)
                {
                    throw new Exception($"无法创建 D3D11 设备。错误码: {hr}");
                }

                // 使用 ComPtr 包装，方便管理生命周期
                _device = new ComPtr<ID3D11Device>(pDevice);
                _deviceContext = new ComPtr<ID3D11DeviceContext>(pContext);
            }

            ILogger.GlobalLogger.Debug($"D3D11 设备已创建。特性等级: {_device.Get().GetFeatureLevel()}");
        }

        public ComPtr<ID3D11Texture2D> CreateSharedTexture(int width, int height)
        {
            Texture2DDesc desc = new Texture2DDesc
            {
                Width = (uint)width,
                Height = (uint)height,
                MipLevels = 1,
                ArraySize = 1,
                Format = Silk.NET.DXGI.Format.FormatB8G8R8A8Unorm, // WPF 喜欢的 BGRA 格式
                SampleDesc = new SampleDesc(1, 0),
                Usage = Usage.Default,
                BindFlags = (uint)(BindFlag.RenderTarget | BindFlag.ShaderResource),
                CPUAccessFlags = 0,
                MiscFlags = (uint)ResourceMiscFlag.Shared // 核心：允许跨 API 共享
            };

            ID3D11Texture2D* pTexture = null;
            var hr = _device.Get().CreateTexture2D(desc, null, &pTexture);

            if (hr < 0) throw new Exception("创建纹理失败");

            return new ComPtr<ID3D11Texture2D>(pTexture);
        }

        public void Dispose()
        {
            _deviceContext.Dispose();
            _device.Dispose();
            _d3d11?.Dispose();
        }
    }
}
