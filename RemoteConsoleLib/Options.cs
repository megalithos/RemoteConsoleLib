using System;

namespace RemoteConsoleLib
{
    internal interface IRconOptions
    {
        public string Password { get; }
    }

    public class ClientOptions
    {
        public TimeSpan KeepaliveTimeoutThreshold => TimeSpan.FromSeconds(10);
    }

    public class ServerOptions : IRconOptions
    {
        public TimeSpan KeepaliveInterval { get; set; } = TimeSpan.FromSeconds(5);
        public TimeSpan KeepaliveTimeoutThreshold { get; set; } = TimeSpan.FromSeconds(10);
        public TimeSpan MaxConnectionTimeIfNotAuthenticated { get; set; } = TimeSpan.FromSeconds(60);
        public string Password { get; set; }
        public string rconPort { get; set; }
        public string rconBindIpAddr { get; set; }
    }
}
