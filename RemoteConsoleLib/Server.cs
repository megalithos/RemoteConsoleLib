using System;
using System.Collections.Generic;
using System.Linq;

namespace RemoteConsoleLib
{
    internal class Server
    {
        private Dictionary<ConnectionId, Connection> idDataMap;
        private INewConnectionHandler connectionHandler;
        private ServerOptions opts;
        private ISystemClock clock;
        private ConnectionId nextConnectionId = 1;
        private IMessageProcessor messageProcessor;
        private List<(ConnectionId, string)> kickList;
        private IRconLogger logger;
        private readonly IRconPipeDispatcher pipeDispatcher;
        private readonly Action<ConnectionId, string> sendPipeMessageAction;

        public event Action<ConnectionId> OnClientConnected;
        public event Action<ConnectionId> OnClientDisconnected;

        internal Server(INewConnectionHandler connectionHandler,
            ServerOptions opts,
            ISystemClock clock,
            IMessageProcessor messageProcessor,
            IRconLogger logger,
            IRconPipeDispatcher pipeDispatcher = null)
        {
            if (opts == null)
                throw new ArgumentNullException(nameof(opts));
            if (string.IsNullOrEmpty(opts.Password))
                throw new ArgumentException($"{nameof(opts.Password)} cannot be null or empty!");

            this.idDataMap = new Dictionary<ConnectionId, Connection>();
            this.connectionHandler = connectionHandler;
            this.kickList = new List<(ConnectionId, string)>();
            this.opts = opts;
            this.clock = clock;
            this.messageProcessor = messageProcessor;
            this.logger = logger;
            this.pipeDispatcher = pipeDispatcher;
            sendPipeMessageAction = SendPipeMessage;
        }

        private void ProcessKickList()
        {
            foreach ((ConnectionId id, string reason) in kickList)
            {
                if (idDataMap.TryGetValue(id, out Connection connection))
                {
                    try
                    {
                        connection.Dispose();
                    }
                    catch (Exception ex)
                    {
                        logger.Log(LogType.Error,
                            "Caught exception when disposing connection ({0}), logging exception: {1}",
                            connection,
                            ex);
                    }

                    idDataMap.Remove(id);
                    pipeDispatcher?.HandleClientDisconnected(id);

                    logger.Log(LogType.Info, "Disconnected client ({0}), reason: '{1}'", connection, (reason ?? string.Empty));
                    OnClientDisconnected?.Invoke(id);
                }
            }

            kickList.Clear();
        }

        private void HandleNewConnections()
        {
            var newConnections = connectionHandler.GetNewConnections();
            if (newConnections == null)
                return;

            foreach (INetworkStream networkStream in newConnections)
            {
                Connection connection = new Connection(networkStream, messageProcessor, logger);

                connection.id = nextConnectionId;
                connection.RemoteAddr = networkStream.RemoteAddress;
                connection.creationTime = clock.UtcNow;
                connection.lastMessageRecvTime = clock.UtcNow;
                nextConnectionId++;

                idDataMap.Add(connection.id, connection);

                logger.Log(LogType.Info, "New client connected ({0})", connection);
                OnClientConnected?.Invoke(connection.id);

                TrySend(connection.id, new s2c_welcome { message = null });
            }
        }

        private void UpdateConnections()
        {
            foreach (var kvp in idDataMap)
            {
                kvp.Value.Update();
            }
        }

        private void KickStaleClients()
        {
            foreach (var kvp in idDataMap)
            {
                Connection connection = kvp.Value;

                TimeSpan staleFor = clock.UtcNow - connection.lastMessageRecvTime;
                if (staleFor >= opts.KeepaliveTimeoutThreshold)
                {
                    QueueDisconnect(connection.id, "timed out");
                }
            }
        }

        private void KickUnauthenticatedClients()
        {
            foreach (var kvp in idDataMap)
            {
                Connection connection = kvp.Value;

                if (connection.authenticated)
                    continue;

                if (clock.UtcNow - connection.creationTime >= opts.MaxConnectionTimeIfNotAuthenticated)
                {
                    QueueDisconnect(connection.id, "client did not authenticate in time");
                }
            }
        }

        private DateTime lastSendPingTime;
        private void SendPings()
        {
            TimeSpan elapsed = clock.UtcNow - lastSendPingTime;

            if (elapsed < opts.KeepaliveInterval)
                return;

            lastSendPingTime = clock.UtcNow;

            foreach (var kvp in idDataMap)
            {
                kvp.Value.Send(new s2c_ping());
            }
        }

        // "disconnect" those connections that consider themselves as disconnected
        private void KickDisconnectedClients()
        {
            foreach (var kvp in idDataMap)
            {
                Connection connection = kvp.Value;
                if (!connection.isConnected)
                    QueueDisconnect(connection.id);
            }
        }

        private void QueueDisconnect(ConnectionId connectionId, string reason = null)
        {
            kickList.Add((connectionId, reason));
        }


        public virtual void Update()
        {
            if (!_running)
                return;

            HandleNewConnections();
            UpdateConnections();
            KickStaleClients();
            KickUnauthenticatedClients();
            SendPings();
            KickDisconnectedClients();

            // kick list last!
            ProcessKickList();
            pipeDispatcher?.FlushMessages(sendPipeMessageAction);
        }

        private bool _running = false;
        public void Start()
        {
            _running = true;
        }

        public void Stop()
        {
            _running = false;
            foreach (var kvp in idDataMap)
            {
                kvp.Value.Dispose();
            }

            idDataMap.Clear();
        }

        public void TrySend(ConnectionId id, IMessage message)
        {
            if (idDataMap.TryGetValue(id, out Connection c))
            {
                c.Send(message);
            }
        }

        public int ClientCount => idDataMap.Count;

        private void SendPipeMessage(ConnectionId connectionId, string message)
        {
            TrySend(connectionId, new s2c_message { message = message });
        }
    }
}
