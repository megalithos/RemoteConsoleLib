using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace RemoteConsoleLib
{
    internal class ServerTcpConnectionHandler : INewConnectionHandler
    {
        private TcpListener tcpListener;

        public ServerTcpConnectionHandler(string bindIpAddress, string port)
        {
            (IPAddress address, ushort portValue) = AddressUtil.ValidateAndGetAddress(bindIpAddress, port);

            this.tcpListener = new TcpListener(address, portValue);
            this.newConnections = new List<INetworkStream>();
        }

        public void Start()
        {
            tcpListener.Start();
        }

        public void Shutdown()
        {
            tcpListener.Stop();
            tcpListener = null;
        }

        private List<INetworkStream> newConnections;
        public IReadOnlyList<INetworkStream> GetNewConnections()
        {
            newConnections.Clear();

            if (tcpListener == null)
                return newConnections;

            while (this.tcpListener.Pending())
            {
                TcpClient tcpClient = this.tcpListener.AcceptTcpClient();
                Globals.ConfigureTcpClient(tcpClient);
                var obj = new SocketNetworkStream(new SocketWrap(tcpClient.Client), (tcpClient.Client.RemoteEndPoint as IPEndPoint).ToStringBasedOnIPFormat());
                newConnections.Add(obj);
            }

            return newConnections;
        }
    }
}
