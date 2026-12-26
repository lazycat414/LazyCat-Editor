using LazyCat.Core;
using LazyCat.Core.Net;
using LazyCat.Net;

namespace LazyCat.DevRunner
{
    internal class SocketFactory : ISocketManager
    {
        public static readonly SocketFactory Instance = new SocketFactory();

        SListener Listener;

        internal SSocket Socket;

        public void Init()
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
        }

        public SSocket GetReceiver()
        {
           return Socket;
        }

        public SSocket GetSender()
        {
            throw new Exception("wtf?5477");
        }
    }
}
