using System.Collections.Generic;

namespace RemoteConsoleLib
{
    public interface INewConnectionHandler
    {
        public IReadOnlyList<INetworkStream> GetNewConnections();
    }
}
