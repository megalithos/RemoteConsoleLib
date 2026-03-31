using System.Net.Sockets;

namespace RemoteConsoleLib
{
    public interface ISocket
    {
        public int Available { get; }
        public int Receive(byte[] buffer, SocketFlags flags);
        public int Receive(byte[] buffer);
        public int Send(byte[] buffer, int offset, int size, SocketFlags socketFlags);
        public void Close();
        int Receive(byte[] buffer, int offset, int size, SocketFlags flags);
    }
}
