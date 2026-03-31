using NUnit.Framework;
using NSubstitute;
using System.Collections.Generic;
using System.Linq;

namespace RemoteConsoleLib.Tests
{
    public class ServerTests
    {
        private Server server;
        private DateTime startTime;
        private DateTime testTime;
        private ISystemClock clock;
        private TestConnectionHandler testConnectionHandler;
        private string testPassword = "testpwd123";
        private IRconCommandProcessor rconCommandProcessor;
        private ServerOptions options;

        [SetUp]
        public void Setup()
        {
            rconCommandProcessor = Substitute.For<IRconCommandProcessor>();

            testConnectionHandler = new TestConnectionHandler();

            options = new ServerOptions();
            options.Password = testPassword;

            clock = Substitute.For<ISystemClock>();
            startTime = DateTime.UtcNow;
            testTime = startTime;
            clock.UtcNow.Returns(_ => testTime);

            server = new Server(testConnectionHandler,
                options,
                clock,
                new ServerMessageProcessor(options, rconCommandProcessor, clock, Substitute.For<IRconLogger>()), Substitute.For<IRconLogger>());

            server.Start();
        }

        [Test]
        public void ClientIsNotDisconnected_IfWeReceivePacketsFromHim()
        {
            var clientOneNetworkStream = new TestNetworkStream();

            server.Update();

            testConnectionHandler.AddPending(clientOneNetworkStream);

            server.Update();

            Assert.That(server.ClientCount, Is.EqualTo(1));

            SetTestTimeOffsetFromStartTime(options.KeepaliveTimeoutThreshold * 0.99);
            server.Update();

            Assert.That(server.ClientCount, Is.EqualTo(1));

            clientOneNetworkStream.AddPending(new c2s_auth());

            SetTestTimeOffsetFromStartTime(options.KeepaliveTimeoutThreshold * 1.01);
            server.Update();

            Assert.That(server.ClientCount, Is.EqualTo(1));

            SetTestTimeOffsetFromStartTime(options.KeepaliveTimeoutThreshold * 1.99);
            server.Update();
            Assert.That(server.ClientCount, Is.EqualTo(1));
        }

        [Test]
        public void ClientIsDisconnected_IfWeDontReceivePackets_AfterConnection()
        {
            var clientOneNetworkStream = new TestNetworkStream();

            server.Update();

            testConnectionHandler.AddPending(clientOneNetworkStream);

            server.Update();

            Assert.That(server.ClientCount, Is.EqualTo(1));

            SetTestTimeOffsetFromStartTime(options.KeepaliveTimeoutThreshold * 0.99);
            server.Update();

            Assert.That(server.ClientCount, Is.EqualTo(1));

            SetTestTimeOffsetFromStartTime(options.KeepaliveTimeoutThreshold * 1.01);
            server.Update();

            Assert.That(server.ClientCount, Is.EqualTo(0));
        }

        [Test]
        public void IfClientDoesNotAuthenticate_WeWillEventuallyKickHim()
        {
            var clientOneNetworkStream = new TestNetworkStream();

            server.Update();

            testConnectionHandler.AddPending(clientOneNetworkStream);

            server.Update();

            Assert.That(server.ClientCount, Is.EqualTo(1));

            var threshold = options.MaxConnectionTimeIfNotAuthenticated;
            int i = 0;

            TimeSpan offset = TimeSpan.Zero;
            TimeSpan timeStep = TimeSpan.FromSeconds(1);

            while (offset < threshold - TimeSpan.FromSeconds(1))
            {
                if (i++ > 10_000)
                    throw new Exception("long running while loop");

                offset += timeStep;
                SetTestTimeOffsetFromStartTime(offset);

                clientOneNetworkStream.AddPending(new c2s_pong());
                server.Update();
                Assert.That(server.ClientCount, Is.EqualTo(1));
            }

            SetTestTimeOffsetFromStartTime(threshold + TimeSpan.FromSeconds(1));
            server.Update();

            Assert.That(server.ClientCount, Is.EqualTo(0), "client should be disconnected because he didnt authenticate in time");
        }

        [Test]
        public void ClientCanNotExecRconCommandBeforeAuthentication_ButCanAfterAuthentication()
        {
            var clientOneNetworkStream = new TestNetworkStream();

            server.Update();

            testConnectionHandler.AddPending(clientOneNetworkStream);

            server.Update();

            Assert.That(server.ClientCount, Is.EqualTo(1));

            clientOneNetworkStream.AddPending(new c2s_command { command = "test abcdef hijklm" });
            server.Update();

            rconCommandProcessor.DidNotReceive().OnRconCommand(Arg.Any<ConnectionId>(), Arg.Any<string>());

            clientOneNetworkStream.AddPending(new c2s_auth { password = "obviouslywrongpwd123124123" });
            server.Update();

            clientOneNetworkStream.AddPending(new c2s_command { command = "test abcdef hijklm" });
            server.Update();
            rconCommandProcessor.DidNotReceive().OnRconCommand(Arg.Any<ConnectionId>(), Arg.Any<string>());

            // authenticate
            clientOneNetworkStream.AddPending(new c2s_auth { password = testPassword });
            server.Update();

            clientOneNetworkStream.AddPending(new c2s_command { command = "test abcdef hijklm" });
            server.Update();
            rconCommandProcessor.Received().OnRconCommand(Arg.Any<ConnectionId>(), "test abcdef hijklm");
        }

        [Test]
        public void ClientCanAttachAndDetachPipeAfterAuthentication()
        {
            var clientOneNetworkStream = new TestNetworkStream();

            server.Update();

            testConnectionHandler.AddPending(clientOneNetworkStream);

            server.Update();

            clientOneNetworkStream.AddPending(new c2s_auth { password = testPassword });
            server.Update();

            rconCommandProcessor.AttachPipe(Arg.Any<ConnectionId>(), "logs")
                .Returns(RconPipeResponse.Success());

            clientOneNetworkStream.AddPending(new c2s_attach_pipe { pipeName = "logs" });
            server.Update();

            rconCommandProcessor.Received().AttachPipe(Arg.Any<ConnectionId>(), "logs");

            var attachResponse = clientOneNetworkStream.GetSentMessages().Last() as s2c_attach_pipe_response;
            Assert.That(attachResponse, Is.Not.Null);
            Assert.That(attachResponse.ok, Is.True);
            Assert.That(attachResponse.error, Is.Null);

            rconCommandProcessor.DetachPipe(Arg.Any<ConnectionId>(), "logs")
                .Returns(RconPipeResponse.Success());

            clientOneNetworkStream.AddPending(new c2s_detach_pipe { pipeName = "logs" });
            server.Update();

            rconCommandProcessor.Received().DetachPipe(Arg.Any<ConnectionId>(), "logs");

            var detachResponse = clientOneNetworkStream.GetSentMessages().Last() as s2c_detach_pipe_response;
            Assert.That(detachResponse, Is.Not.Null);
            Assert.That(detachResponse.ok, Is.True);
            Assert.That(detachResponse.error, Is.Null);
        }

        [Test]
        public void LogsAreOnlyPipedToRegisteredConnection()
        {
            var pipeManager = new RconPipeManager();
            var pipeSource = new TestRconPipeSource();
            var pipeCommandProcessor = new PipeAwareCommandProcessor(rconCommandProcessor, pipeManager);
            pipeManager.RegisterPipeSource("logs", pipeSource);

            server = new Server(testConnectionHandler,
                options,
                clock,
                new ServerMessageProcessor(options, pipeCommandProcessor, clock, Substitute.For<IRconLogger>()),
                Substitute.For<IRconLogger>(),
                pipeManager);
            server.Start();

            var clientOneNetworkStream = new TestNetworkStream();
            var clientTwoNetworkStream = new TestNetworkStream();

            server.Update();

            testConnectionHandler.AddPending(clientOneNetworkStream);
            testConnectionHandler.AddPending(clientTwoNetworkStream);
            server.Update();

            clientOneNetworkStream.AddPending(new c2s_auth { password = testPassword });
            clientTwoNetworkStream.AddPending(new c2s_auth { password = testPassword });
            server.Update();

            clientOneNetworkStream.AddPending(new c2s_attach_pipe { pipeName = "logs" });
            server.Update();

            var attachResponses = clientOneNetworkStream.GetSentMessages()
                .OfType<s2c_attach_pipe_response>()
                .ToList();
            Assert.That(attachResponses.Count, Is.EqualTo(1));
            Assert.That(attachResponses[0].ok, Is.True);

            pipeSource.Enqueue("[INFO] piped log");
            server.Update();

            var clientOnePipeMessages = clientOneNetworkStream.GetSentMessages()
                .OfType<s2c_message>()
                .ToList();
            var clientTwoPipeMessages = clientTwoNetworkStream.GetSentMessages()
                .OfType<s2c_message>()
                .ToList();

            Assert.That(clientOnePipeMessages.Count, Is.EqualTo(1));
            Assert.That(clientOnePipeMessages[0].message, Is.EqualTo("[INFO] piped log"));
            Assert.That(clientTwoPipeMessages, Is.Empty);
        }

        [Test]
        public void ClientCantAttachPipeIfNotAuthenticated()
        {
            var pipeManager = new RconPipeManager();
            var pipeSource = new TestRconPipeSource();
            var pipeCommandProcessor = new PipeAwareCommandProcessor(rconCommandProcessor, pipeManager);
            pipeManager.RegisterPipeSource("logs", pipeSource);

            server = new Server(testConnectionHandler,
                options,
                clock,
                new ServerMessageProcessor(options, pipeCommandProcessor, clock, Substitute.For<IRconLogger>()),
                Substitute.For<IRconLogger>(),
                pipeManager);
            server.Start();

            var clientOneNetworkStream = new TestNetworkStream();

            server.Update();

            testConnectionHandler.AddPending(clientOneNetworkStream);
            server.Update();

            clientOneNetworkStream.AddPending(new c2s_attach_pipe { pipeName = "logs" });
            server.Update();

            Assert.That(clientOneNetworkStream.GetSentMessages().OfType<s2c_attach_pipe_response>(), Is.Empty);
            Assert.That(clientOneNetworkStream.GetSentMessages().OfType<s2c_message>(), Is.Empty);

            pipeSource.Enqueue("[INFO] should not send");
            server.Update();

            Assert.That(clientOneNetworkStream.GetSentMessages().OfType<s2c_message>(), Is.Empty);
        }

        [Test]
        public void OnClientDisconnected_IsRaisedWhenClientTimesOut()
        {
            var clientOneNetworkStream = new TestNetworkStream();
            ConnectionId disconnectedClientId = default;
            bool disconnectedRaised = false;

            server.OnClientDisconnected += connectionId =>
            {
                disconnectedRaised = true;
                disconnectedClientId = connectionId;
            };

            server.Update();
            testConnectionHandler.AddPending(clientOneNetworkStream);
            server.Update();

            SetTestTimeOffsetFromStartTime(options.KeepaliveTimeoutThreshold * 1.01);
            server.Update();

            Assert.That(disconnectedRaised, Is.True);
            Assert.That((ulong)disconnectedClientId, Is.EqualTo(1UL));
        }

        private void SetTestTimeOffsetFromStartTime(TimeSpan offset)
        {
            testTime = startTime + offset;
        }
    }

    internal class TestConnectionHandler : INewConnectionHandler
    {
        private List<INetworkStream> pendingConnections = new();

        public void AddPending(INetworkStream networkStream)
        {
            pendingConnections.Add(networkStream);
        }

        IReadOnlyList<INetworkStream> INewConnectionHandler.GetNewConnections()
        {
            var tmp = pendingConnections.ToList();
            pendingConnections.Clear();
            return tmp;
        }
    }

    internal class TestNetworkStream : INetworkStream
    {
        private List<IMessage> sent = new List<IMessage>();

        public void Dispose()
        {
        }

        private List<IMessage> pending = new List<IMessage>();

        public string RemoteAddress => "-1";

        public IReadOnlyList<IMessage> Receive()
        {
            var copy = pending.ToList();
            pending.Clear();
            return copy;
        }

        public void Send(IMessage message)
        {
            sent.Add(message);
        }

        public void AddPending(IMessage message)
        {
            pending.Add(message);
        }

        public IReadOnlyList<MessageData> GetLastReceivedMessageDatas()
        {
            return new List<MessageData>();
        }

        public MessageData GetLastSentMessageData()
        {
            return default;
        }

        public IReadOnlyList<IMessage> GetSentMessages()
        {
            return sent.ToList();
        }
    }

    internal sealed class PipeAwareCommandProcessor : IRconCommandProcessor
    {
        private readonly IRconCommandProcessor _commandProcessor;
        private readonly RconPipeManager _pipeManager;

        public PipeAwareCommandProcessor(IRconCommandProcessor commandProcessor, RconPipeManager pipeManager)
        {
            _commandProcessor = commandProcessor;
            _pipeManager = pipeManager;
        }

        public void OnRconCommand(ConnectionId connectionId, string command)
        {
            _commandProcessor.OnRconCommand(connectionId, command);
        }

        public RconPipeResponse AttachPipe(ConnectionId connectionId, string pipeName)
        {
            return _pipeManager.AttachPipe(connectionId, pipeName);
        }

        public RconPipeResponse DetachPipe(ConnectionId connectionId, string pipeName)
        {
            return _pipeManager.DetachPipe(connectionId, pipeName);
        }
    }

    internal sealed class TestRconPipeSource : IRconPipeSource
    {
        private readonly List<string> _pendingMessages = new List<string>();

        public void Enqueue(string message)
        {
            _pendingMessages.Add(message);
        }

        public void Start()
        {
        }

        public void Stop()
        {
            _pendingMessages.Clear();
        }

        public IReadOnlyList<string> DrainPendingMessages()
        {
            List<string> messages = new List<string>(_pendingMessages);
            _pendingMessages.Clear();
            return messages;
        }
    }
}
