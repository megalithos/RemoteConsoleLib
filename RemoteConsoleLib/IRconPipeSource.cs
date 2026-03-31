using System.Collections.Generic;

namespace RemoteConsoleLib
{
    public interface IRconPipeSource
    {
        void Start();

        void Stop();

        IReadOnlyList<string> DrainPendingMessages();
    }
}
