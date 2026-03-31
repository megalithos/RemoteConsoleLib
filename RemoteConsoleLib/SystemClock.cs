using System;

namespace RemoteConsoleLib
{
    internal class SystemClock : ISystemClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
