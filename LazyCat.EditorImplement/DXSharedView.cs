using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Graphic.Shader.FSSS;
using LazyCat.Core.Resources;
using LazyCat.Graphic;
using Silk.NET.WGL;
using Silk.NET.WGL.Extensions.NV;
using GLEnum = Silk.NET.OpenGL.GLEnum;

namespace LazyCat.EditorImplement
{
    sealed internal class DXSharedView : SharedView
    {
        NVDXInterop interop;

        nint hDeviceInterop;

        SharedTexture tex;

        public FBO FrameBuffer { get; private set; }


        Material mat;

        public unsafe void Init(WGL wgl, SharedTextureInfo sti)
        {
            if (FrameBuffer != null) throw new Exception("??? why call");

            var _interop = new NVDXInterop(wgl.Context);

            var _hDeviceInterop = _interop.DxopenDevice((void*)sti.d11_device);

            if (_hDeviceInterop == nint.Zero)
                throw new Exception("DxopenDevice 失败，无法开启硬件互操作通道。");

            tex = new SharedTexture();

            nint _hInteropObject = _interop.DxregisterObject(
                      _hDeviceInterop,
                      (void*)sti.d11_shared_tex,
                      tex,
                      (NV)GLEnum.Texture2D,
                      NV.AccessWriteDiscardNV
                  );

            // 3. 检查绑定结果
            if (_hInteropObject == nint.Zero)
            {
                // 如果失败，通常是因为 D11 纹理格式不是 B8G8R8A8_UNORM 
                // 或者没有设置 D3D11_RESOURCE_MISC_SHARED 标志
                throw new Exception("DxregisterObject 失败。请检查 D11 纹理配置。");
            }

            interop = _interop;
            hDeviceInterop = _hDeviceInterop;

            tex.Width = sti.width;
            tex.Height = sti.height;
            tex.InteropHandle = _hInteropObject;

            FrameBuffer = new FBO();
            FrameBuffer.Attach(Graphic.FramebufferAttachment.ColorAttachment0, tex);

            SharedTextureInfo = sti;

        }

        public unsafe override void BlitFrom(GI gi, ISimpleView scene, int scene_width, int scene_height)
        {
            mat ??= new Material()
            {
                Shader = ResourceManager.Instance.LoadShader<FSSS_Blit2>(),
                Cull = CullMode.Off,
            };

            nint hObj = tex.InteropHandle;

            try
            {
                interop.DxlockObjects(hDeviceInterop, 1, &hObj);

                gi.Viewport(0, 0, tex.Size);
                FrameBuffer.Bind();
                CEM.RenderState(RenderPass.Color, FrameBuffer, [Graphic.ColorBuffer.ColorAttachment0], false, false, false, false);

                mat.SetPara(nameof(FSSS_Blit2.SOURCE), scene.Color);
                mat.Bind();
                BuiltInRes.Meshs.Triangle.Bind();

                gi.DrawElements(Primitive.Triangles, 3);

                gi.Flush();
            }
            finally
            {
                interop.DxunlockObjects(hDeviceInterop, 1, &hObj);
            }
        }


        public override void Dispose()
        {
            // 1. 先取消注册互操作对象（必须在销毁 GL 纹理之前进行）
            if (interop != null && hDeviceInterop != nint.Zero)
            {
                if (tex != null && tex.InteropHandle != nint.Zero)
                {
                    // 如果您的 bindings 提示需要 void* 指针，请将其放入 unsafe 块中：
                    // interop.DxunregisterObject((void*)hDeviceInterop, (void*)tex.InteropHandle);
                    interop.DxunregisterObject(hDeviceInterop, tex.InteropHandle);
                    tex.InteropHandle = nint.Zero;
                }
            }


            // 2. 释放 OpenGL FBO 资源
            if (FrameBuffer != null)
            {
                FrameBuffer.Dispose(); // 假设您的 FBO 类实现了 IDisposable 或有对应的释放/Delete 方法
                FrameBuffer = null;
            }

            // 3. 释放 OpenGL 纹理资源
            if (tex != null)
            {
                tex.Dispose(); // 假设您的 SharedTexture 类实现了 IDisposable 或有对应的释放/Delete 方法
                tex = null;
            }

            // 4. 最后关闭 DX 互操作设备通道
            if (interop != null && hDeviceInterop != nint.Zero)
            {
                // 如果您的 bindings 提示需要 void* 指针：
                // interop.DxcloseDevice((void*)hDeviceInterop);
                interop.DxcloseDevice(hDeviceInterop);
                hDeviceInterop = nint.Zero;
            }

            interop = null;
        }
    }
}
