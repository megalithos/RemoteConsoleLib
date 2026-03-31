using System;

namespace RemoteConsoleLib
{
    public interface INetworkStream : IMessageReceiver, IMessageSender, IDisposable
    {
        public string RemoteAddress { get; }
    }
}
