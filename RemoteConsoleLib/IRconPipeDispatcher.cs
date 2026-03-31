using System;

namespace RemoteConsoleLib
{
    internal interface IRconPipeDispatcher
    {
        RconPipeResponse AttachPipe(ConnectionId connectionId, string pipeName);

        RconPipeResponse DetachPipe(ConnectionId connectionId, string pipeName);

        void HandleClientDisconnected(ConnectionId connectionId);

        void FlushMessages(Action<ConnectionId, string> sendMessage);
    }
}
