using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Shared;
using System.Numerics;
using System.Windows.Interop;

namespace LazyCat.Editor
{



    public class EditorViewUpdater : IEditorViewUpdater
    {
        public void UpdateSize(Vector2 new_size)
        {
            var old = EditorShared.editor_main_view;
            var old_ti = old.SharedTextureInfo;

            var handler = IDXHanderManager.Instance.GetDXHander();

            SharedTextureInfo editor_view_shared_tex = handler.CreateSharedTexture((int)new_size.X, (int)new_size.Y);
            {
                EditorShared.loopHandler.Dispatcher.Invoke(() =>
                {
                    EEM.SetBackBuffer(editor_view_shared_tex);

                    SharedCom.RunOnEngineThread(() =>
                    {
                        handler.Release(ref old_ti);
                    });
                });
            }

            var ih = ISharedViewFactory.Instance.Create(editor_view_shared_tex);

            EditorShared.editor_main_view = ih;

            SharedCom.SetSharedView(ih, EditorShared.res_preview_view);

            old.Dispose();
        }      
    }


  
}
