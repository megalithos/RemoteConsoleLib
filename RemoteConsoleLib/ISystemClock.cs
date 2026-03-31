using System;

namespace RemoteConsoleLib
{
    public interface ISystemClock
    {
        DateTime UtcNow { get; }
    }
}
