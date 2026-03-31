using System;
using System.Collections.Generic;
using System.Net.Sockets;

namespace RemoteConsoleLib
{
    /// <summary>
    /// Represents connection to a remote, that 
    /// we can use to send, receive and process data.
    /// </summary>
    internal class Connection : IDisposable
    {
        private INetworkStream networkStream;
        public ConnectionId id { get; set; }
        public bool authenticated { get; set; }
        public DateTime lastMessageRecvTime { get; set; }
        private IMessageProcessor processor;
        private readonly IRconLogger logger;

        public DateTime creationTime { get; set; }
        public string RemoteAddr { get; set; }

        public bool isConnected { get; private set; }

        public Connection(INetworkStream networkStream, IMessageProcessor messageProcessor, IRconLogger logger = null)
        {
            this.networkStream = networkStream;
            this.processor = messageProcessor;
            this.logger = logger;
            isConnected = true;
        }

        public void Update()
        {
            if (!isConnected)
                return;

            IReadOnlyList<IMessage> messages = null;
            try
            {
                messages = networkStream.Receive();
            }
            catch (Exception ex)
            {
                isConnected = false;
                logger?.Log(LogType.Error, "Caught exception when trying to receive from network stream, logging exception: {0}", ex);
                return;
            }

            if (messages != null)
            {
                foreach (var message in messages)
                {
                    try
                    {
                        processor.Process(message, this);
                    }
                    catch (Exception ex)
                    {
                        isConnected = false;
                        logger?.Log(LogType.Error, "Caught exception when trying to process received message, logging exception: {0}", ex);
                        return;
                    }
                }
            }
        }

        public void Send(IMessage message)
        {
            if (!isConnected)
                return;

            try
            {
                networkStream.Send(message);
            }
            catch (SocketException)
            {
                isConnected = false;
            }
            catch (Exception ex)
            {
                isConnected = false;
                logger?.Log(LogType.Error, "Caught exception when trying to send message, logging exception: {0}", ex);
                return;
            }
        }

        public void Dispose()
        {
            networkStream.Dispose();
        }

        public override string ToString()
        {
            return $"{nameof(Connection)} ({nameof(id)} = {id}, {nameof(RemoteAddr)}: {RemoteAddr})";
        }
    }
}
