using LazyCat.Core;
using LazyCat.Interop;

namespace LazyCat.DevRunner
{
    internal class DXHanderManager : IDXHanderManager
    {
        readonly IDXHander local_handler;
        public DXHanderManager()
        {
            local_handler = new DXHander2(IWindow.Instance.HWND, GpuAdapterResolver.ResolveForCurrentOpenGL().Luid);
        }


        public IDXHander GetDXHander()
        {
            return local_handler;
        }
    }
}
