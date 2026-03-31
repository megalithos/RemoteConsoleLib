namespace RemoteConsoleLib
{
    public interface IRconCommandProcessor
    {
        public void OnRconCommand(ConnectionId connectionId, string command);

        public RconPipeResponse AttachPipe(ConnectionId connectionId, string pipeName);

        public RconPipeResponse DetachPipe(ConnectionId connectionId, string pipeName);
    }
}
