using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

namespace RemoteConsoleLib
{
    internal static class Globals
    {
        public static readonly Encoding encoding = Encoding.UTF8;
        public const int messageHeaderLengthBytes = 5;
        public static readonly long maxPayloadSizeBytes = 1_000_000;

        public static void ConfigureTcpClient(TcpClient client)
        {
            client.ReceiveBufferSize = 1024 * 1024;
            client.SendBufferSize = 1024 * 1024;
            client.NoDelay = true;
        }
    }
}
