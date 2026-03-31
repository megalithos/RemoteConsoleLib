using System.Collections.Generic;

namespace RemoteConsoleLib
{
    public interface IMessageReceiver
    {
        IReadOnlyList<IMessage> Receive();
    }
}
