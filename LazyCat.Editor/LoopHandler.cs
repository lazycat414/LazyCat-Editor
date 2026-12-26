using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Core.Net;
using LazyCat.Net;
using System.Windows.Interop;
using System.Windows.Threading;

namespace LazyCat.Editor
{
    class LoopHandler:IDisposable,
        IEventHandler<TickEvent>
    {

        readonly D3DImage editor_main_view;

        readonly D3DImage res_preview;

        public readonly Dispatcher Dispatcher;

        readonly CmdHandlerManager manager;

        readonly List<BaseCmd> temp =[];

        public LoopHandler(D3DImage editor_main_view,D3DImage res_preview, Dispatcher dispatcher)
        {
            this.editor_main_view = editor_main_view;
            this.res_preview = res_preview;

            Dispatcher = dispatcher;

            manager = new CmdHandlerManager();
            manager.Reg();

            EditorShared.EventBus.Reg(this);
        }

        void UpdateViewer()
        {

            editor_main_view.Lock();
            editor_main_view.AddDirtyRect(new System.Windows.Int32Rect(0, 0, (int)editor_main_view.Width, (int)editor_main_view.Height));
            editor_main_view.Unlock();

            res_preview.Lock();
            res_preview.AddDirtyRect(new System.Windows.Int32Rect(0, 0, (int)res_preview.Width, (int)res_preview.Height));
            res_preview.Unlock();
        }

        void WithCmd()
        {
            if (Socket != null)
            {
                Socket.TakeReceived(temp);

                if (temp.Count > 0)
                {
                    foreach (var cmd in temp)
                    {
                        try
                        {
                            manager.Handle(cmd);
                        }
                        catch (Exception ex)
                        {
                            GlobalLogger.Error(ex, 0);
                            // Debug.Print(ex.Message);
                        }
                    }

                    temp.Clear();
                }

                UpdateViewer();
            }
        }


        public void Dispose()
        {
            EditorShared.EventBus.UnReg(this);
        }

        readonly TimeLimitedActionHandler3 tlah = new(8.33f);

        public void Handle(TickEvent e)
        {
            if (!tlah) return; 

            WithCmd();
        }
    }
}
