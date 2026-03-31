using System;

namespace RemoteConsoleLib
{
    public class RconServer : IRconCommandProcessor
    {
        private IRconLogger logger;
        private Server server;
        private ServerTcpConnectionHandler tcpConnectionHandler;
        private CommandHandler commandHandler;
        private readonly RconPipeManager pipeManager = new RconPipeManager();

        public RconServer(ServerOptions serverOptions, IRconLogger logger)
        {
            ISystemClock clock = new SystemClock();
            tcpConnectionHandler = new ServerTcpConnectionHandler(serverOptions.rconBindIpAddr, serverOptions.rconPort);
            var serverMessageProcessor = new ServerMessageProcessor(serverOptions, this, clock, logger);
            server = new Server(tcpConnectionHandler, serverOptions, clock, serverMessageProcessor, logger, pipeManager);
            this.logger = logger;
        }

        public void Start()
        {
            logger.Log(LogType.Info, "Server started");
            tcpConnectionHandler.Start();
            server.Start();
        }

        public void Update()
        {
            server.Update();
        }

        public void Shutdown()
        {
            tcpConnectionHandler.Shutdown();
            tcpConnectionHandler = null;
            pipeManager.Shutdown();
            server.Stop();

            logger.Log(LogType.Info, "Server shutdown completed");
        }

        public void RegisterPipeSource(string pipeName, IRconPipeSource pipeSource)
        {
            pipeManager.RegisterPipeSource(pipeName, pipeSource);
        }

        public void UnregisterPipeSource(string pipeName)
        {
            pipeManager.UnregisterPipeSource(pipeName);
        }

        public void SetCommandHandler(CommandHandler commandHandler)
        {
            if (commandHandler == null)
                throw new ArgumentNullException(nameof(commandHandler));

            this.commandHandler = commandHandler;
        }

        public void OnRconCommand(ConnectionId connectionId, string command)
        {
            if (string.IsNullOrEmpty(command))
            {
                server.TrySend(connectionId, new s2c_command_response { message = "command is empty" });
                return;
            }

            CmdResult? result = null;
            try
            {
                result = commandHandler(command);
            }
            catch (Exception ex)
            {
                logger.Log(LogType.Error, "Caught exception when invoking command handler, logging exception: {0}", ex);
                return;
            }

            server.TrySend(connectionId, new s2c_command_response { message = result.Value.message });
        }

        public int ClientCount => server.ClientCount;

        public RconPipeResponse AttachPipe(ConnectionId connectionId, string pipeName)
        {
            return pipeManager.AttachPipe(connectionId, pipeName);
        }

        public RconPipeResponse DetachPipe(ConnectionId connectionId, string pipeName)
        {
            return pipeManager.DetachPipe(connectionId, pipeName);
        }
    }
}
