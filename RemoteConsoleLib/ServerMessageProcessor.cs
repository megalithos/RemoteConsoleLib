using System;

namespace RemoteConsoleLib
{
    internal class ServerMessageProcessor : IMessageProcessor
    {
        private IRconOptions options;
        private IRconCommandProcessor rconCommandProcessor;
        private ISystemClock clock;
        private readonly IRconLogger logger;

        public ServerMessageProcessor(IRconOptions options,
            IRconCommandProcessor rconCommandProcessor,
            ISystemClock clock,
            IRconLogger logger)
        {
            this.options = options ?? throw new ArgumentNullException(nameof(options));
            this.rconCommandProcessor = rconCommandProcessor ?? throw new ArgumentNullException(nameof(rconCommandProcessor));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public int Process(IMessage message, Connection c)
        {
            c.lastMessageRecvTime = clock.UtcNow;

            if (message is c2s_auth authPacket)
            {
                if (c.authenticated) return 0;

                if (authPacket.password == options.Password)
                {
                    c.Send(new s2c_auth_response { ok = true });
                    c.authenticated = true;
                    logger.Log(LogType.Debug, "Client ({0}) authenticated successfully", c);
                    return 0;
                }
                else
                {
                    c.Send(new s2c_auth_response { ok = false });
                    logger.Log(LogType.Debug, "Client ({0}) tried to authenticate with wrong password", c);
                    return 0;
                }
            }

            if (!c.authenticated)
            {
                logger.Log(LogType.Debug, "Client ({0}) is not authenticated, refusing to handle the packet", c);
                return 1;
            }

            if (message is c2s_command command)
            {
                rconCommandProcessor.OnRconCommand(c.id, command.command);
                return 0;
            }

            if (message is c2s_attach_pipe attachPipe)
            {
                RconPipeResponse response = rconCommandProcessor.AttachPipe(c.id, attachPipe.pipeName);
                c.Send(new s2c_attach_pipe_response
                {
                    ok = response.ok,
                    error = response.error
                });
                return 0;
            }

            if (message is c2s_detach_pipe detachPipe)
            {
                RconPipeResponse response = rconCommandProcessor.DetachPipe(c.id, detachPipe.pipeName);
                c.Send(new s2c_detach_pipe_response
                {
                    ok = response.ok,
                    error = response.error
                });
                return 0;
            }

            return 0;
        }
    }
}
