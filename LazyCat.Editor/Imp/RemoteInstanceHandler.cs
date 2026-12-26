using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Core.Settings;
using LazyCat.Graphic;

using LazyCat.Services.Reqs;
using LazyCat.Shared;

namespace LazyCat.Editor.Imp
{
    internal class RemoteInstanceHandler :
        IEventHandler<RemoteConnected>,
        IEventHandler<RemoteDisconnected>,
        IEventHandler<ShareViewRes>
    {
        public static readonly RemoteInstanceHandler Instance = new RemoteInstanceHandler();

        private RemoteInstanceHandler()
        {
            EditorShared.EventBus.Reg(this);
        }

        public void ConnectRemote()
        {
            SocketManager.Instance.ChangeMode(1);
        }

        public void Handle(RemoteConnected e)
        {
            Socket.Send(new ShareViewReq { mode = 0 });
        }

        public void Handle(RemoteDisconnected e)
        {
            EEM.SetBackBuffer(EditorShared.editor_main_view.SharedTextureInfo);
            SharedCom.Pause = false;
        }

        public void Handle(ShareViewRes ev)
        {
            if (ev.success)
            {
                if (ev.mode == 0)
                {
                    var dxh = IDXHanderManager.Instance.GetDXHander();

                    if (ev.luid == dxh.DXDevice.Luid)
                    {
                        if (EditorShared.remote_editor_main_view != null)
                        {
                            var old = EditorShared.remote_editor_main_view;

                            SharedCom.RunOnEngineThread(() =>
                            {
                                try
                                {
                                    if (old != null)
                                    {
                                        var old_sti = old.SharedTextureInfo;
                                        old.Dispose();
                                        dxh.Release(ref old_sti);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    GlobalLogger.Error(ex, 4564);
                                }
                            });

                            EditorShared.remote_editor_main_view = null;
                        }

                        var sti = dxh.CreateSharedTexture((int)ev.size.X, (int)ev.size.Y);

                        SharedView sv = null;

                        SharedCom.RunOnEngineThread(() =>
                        {
                            sv = ISharedViewFactory.Instance.Create(sti);

                        }).Wait();

                        if (sv == null) return;

                        EditorShared.remote_editor_main_view = sv;

                        var shared_handler = dxh.GetSharedHandle(EditorShared.remote_editor_main_view.SharedTextureInfo);

                        Socket.Send(new ShareViewReq
                        {
                            SharedHandle = shared_handler.SharedHandle,
                            mode = 1
                        });
                    }
                }
                else if (ev.mode == 1)
                {
                    if (EditorShared.remote_editor_main_view != null)
                    {
                        EEM.SetBackBuffer(EditorShared.remote_editor_main_view.SharedTextureInfo);
                        SharedCom.Pause = true;
                    }
                }
            }
        }
    }

}
