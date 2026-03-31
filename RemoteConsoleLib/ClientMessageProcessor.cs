namespace RemoteConsoleLib
{
    internal class ClientMessageProcessor : IMessageProcessor
    {
        public void Dispose()
        {
        }

        public int Process(IMessage message, Connection connection)
        {
            return 0;
        }
    }
}
