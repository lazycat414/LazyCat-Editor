using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Core.Net;
using LazyCat.Net;

namespace LazyCat.Editor
{
    internal struct RemoteConnected : IEvent
    {

    }

    internal struct RemoteDisconnected : IEvent
    {

    }

    internal class SocketManager : ISocketManager
    {
        public static readonly SocketManager Instance = new SocketManager();

        readonly InProcessSocket_SendSide fs = new();

        SocketClient remote_client;

        byte mode = 0;

        public byte Mode => mode;

        private SocketManager()
        {

        }

        public SSocket Local => fs;

        public SSocket GetReceiver()
        {
            return fs.ReceiveSide;
        }

        public SSocket GetSender()
        {
            if (mode == 0) return fs;

            return remote_client;
        }

        public void ChangeMode(byte new_mode)
        {
            if (new_mode == 1)
            {
                DisConntect();

                var client = new SocketClient();

                client.Closed += Client_Closed;

                bool success = false;

                for (int i = 0; i < 10; i++)
                {
                    try
                    {
                        client.Connect("127.0.0.1", CONS.DevPort);
                        success = true;
                        break;
                    }
                    catch (Exception ex)
                    {
                        ILogger.GlobalLogger.Error(ex, 1564);
                        Thread.Sleep(1000);
                    }
                }

                if (success)
                {
                    client.is_play_mode = true;
                    this.remote_client = client;
                    mode = 1;
                    EditorShared.EventBus.Publish(new RemoteConnected());

                }
            }
            else if (new_mode == 0)
            {
                DisConntect();
            }
        }

        void DisConntect()
        {
            if (remote_client != null)
            {
                mode = 0;

                remote_client?.Dispose();
                remote_client = null;

                EditorShared.EventBus.Publish(new RemoteDisconnected());
            }
        }

        private void Client_Closed(SSocket obj)
        {
            if (remote_client != null)
            {
                mode = 0;

                remote_client = null;

                EditorShared.EventBus.Publish(new RemoteDisconnected());
            }

        }
    }

    [Obsolete]
    internal class SocketFactory2 : ISocketManager
    {
        public static readonly SocketFactory2 Instance = new SocketFactory2();

        SListener Listener;

        SSocket Socket;

        SocketClient client;

        public SocketFactory2()
        {
            Listener = new SListener(CONS.DevPort);
            Listener.Accepted += s =>
            {
                if (Socket == null)
                {
                    Socket = s;
                    s.BeginReceive();
                }
            };

            Listener.Start();

            {
                var client = new SocketClient();

                for (int i = 0; i < 10; i++)
                {
                    try
                    {
                        client.Connect("127.0.0.1", CONS.DevPort);
                        break;
                    }
                    catch (Exception ex)
                    {
                        ILogger.GlobalLogger.Error(ex, 1564);
                        Thread.Sleep(20);
                    }
                }

                this.client = client;
            }

        }

        public SSocket GetReceiver()
        {
            return Socket;
        }

        public SSocket GetSender()
        {
            return client;
        }
    }
}
