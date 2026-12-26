using LazyCat.Core;
using LazyCat.Graphic;
using Silk.NET.WGL;

namespace LazyCat.EditorImplement
{
    internal class SharedViewFactory : ISharedViewFactory
    {
        public SharedView Create(Core.Dto.SharedTextureInfo ti)
        {
            var ih = new DXSharedView();
            ih.Init(WGL.GetApi(), ti);
            return ih;
        }
    }
}
