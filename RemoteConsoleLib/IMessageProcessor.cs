using System;

namespace RemoteConsoleLib
{
    internal interface IMessageProcessor
    {
        int Process(IMessage message, Connection connection);
    }
}
