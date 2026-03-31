using System;
using System.Net.Sockets;

namespace RemoteConsoleLib
{
    internal class SocketWrap : ISocket
    {
        private Socket socket;

        public SocketWrap(Socket socket)
        {
            this.socket = socket ?? throw new ArgumentNullException(nameof(socket));
        }

        public int Available => socket.Available;

        public void Close()
        {
            socket.Close();
        }

        public int Receive(byte[] buffer, SocketFlags flags)
        {
            return socket.Receive(buffer, flags);
        }

        public int Receive(byte[] buffer)
        {
            return socket.Receive(buffer);
        }

        public int Receive(byte[] buffer, int offset, int size, SocketFlags flags)
        {
            return socket.Receive(buffer, offset, size, flags);
        }

        public int Send(byte[] buffer, int offset, int size, SocketFlags socketFlags)
        {
            return socket.Send(buffer, offset, size, socketFlags);
        }
    }
}
