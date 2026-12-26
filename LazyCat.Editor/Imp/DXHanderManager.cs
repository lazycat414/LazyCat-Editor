using LazyCat.Core;
using LazyCat.Interop;

namespace LazyCat.Editor.Imp
{
    internal class DXHanderManager : IDXHanderManager
    {
        public static readonly DXHanderManager Instance = new();

        IDXHander local_handler;

        private DXHanderManager()
        {
        }

        public void Init(nint hwnd)
        {
            local_handler = new DXHander1(hwnd);
        }

        public void Init(nint hwnd, ulong targetLuid)
        {
            local_handler = new DXHander1(hwnd, targetLuid);
        }

        public IDXHander GetDXHander()
        {
            return local_handler;
        }
    }
}