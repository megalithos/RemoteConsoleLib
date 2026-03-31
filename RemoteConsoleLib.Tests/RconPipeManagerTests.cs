using System.Collections.Generic;

namespace RemoteConsoleLib.Tests
{
    [TestFixture]
    public class RconPipeManagerTests
    {
        [Test]
        public void AttachPipe_UnknownPipe_ReturnsFailure()
        {
            RconPipeManager pipeManager = new RconPipeManager();

            RconPipeResponse response = pipeManager.AttachPipe(1UL, "logs");

            Assert.That(response.ok, Is.False);
            Assert.That(response.error, Is.EqualTo("Unknown pipe 'logs'"));
        }

        [Test]
        public void FirstAttach_StartsPipe_AndFlushSendsQueuedMessagesToAttachedClient()
        {
            RconPipeManager pipeManager = new RconPipeManager();
            TestRconPipeSource pipeSource = new TestRconPipeSource();
            List<(ConnectionId connectionId, string message)> sentMessages = new List<(ConnectionId connectionId, string message)>();

            pipeManager.RegisterPipeSource("logs", pipeSource);

            RconPipeResponse response = pipeManager.AttachPipe(1UL, "logs");
            pipeSource.Enqueue("[INFO] hello");

            pipeManager.FlushMessages((connectionId, message) => sentMessages.Add((connectionId, message)));

            Assert.That(response.ok, Is.True);
            Assert.That(pipeSource.StartCount, Is.EqualTo(1));
            Assert.That(sentMessages.Count, Is.EqualTo(1));
            Assert.That((ulong)sentMessages[0].connectionId, Is.EqualTo(1UL));
            Assert.That(sentMessages[0].message, Is.EqualTo("[INFO] hello"));
        }

        [Test]
        public void MultipleAttachedClientsReceiveSameMessages_AndLastDetachStopsPipe()
        {
            RconPipeManager pipeManager = new RconPipeManager();
            TestRconPipeSource pipeSource = new TestRconPipeSource();
            List<(ConnectionId connectionId, string message)> sentMessages = new List<(ConnectionId connectionId, string message)>();

            pipeManager.RegisterPipeSource("logs", pipeSource);

            pipeManager.AttachPipe(1UL, "logs");
            pipeManager.AttachPipe(2UL, "logs");

            pipeSource.Enqueue("[WARN] first");
            pipeManager.FlushMessages((connectionId, message) => sentMessages.Add((connectionId, message)));

            pipeManager.DetachPipe(1UL, "logs");
            pipeManager.DetachPipe(2UL, "logs");

            Assert.That(pipeSource.StartCount, Is.EqualTo(1));
            Assert.That(pipeSource.StopCount, Is.EqualTo(1));
            Assert.That(sentMessages.Count, Is.EqualTo(2));
            Assert.That((ulong)sentMessages[0].connectionId, Is.EqualTo(1UL));
            Assert.That((ulong)sentMessages[1].connectionId, Is.EqualTo(2UL));
        }

        [Test]
        public void HandleClientDisconnected_RemovesClientAndStopsPipeWhenLastSubscriberDisconnects()
        {
            RconPipeManager pipeManager = new RconPipeManager();
            TestRconPipeSource pipeSource = new TestRconPipeSource();
            List<(ConnectionId connectionId, string message)> sentMessages = new List<(ConnectionId connectionId, string message)>();

            pipeManager.RegisterPipeSource("logs", pipeSource);

            pipeManager.AttachPipe(1UL, "logs");
            pipeManager.HandleClientDisconnected(1UL);

            pipeSource.Enqueue("[ERROR] should not send");
            pipeManager.FlushMessages((connectionId, message) => sentMessages.Add((connectionId, message)));

            Assert.That(pipeSource.StartCount, Is.EqualTo(1));
            Assert.That(pipeSource.StopCount, Is.EqualTo(1));
            Assert.That(sentMessages, Is.Empty);
        }

        private sealed class TestRconPipeSource : IRconPipeSource
        {
            private readonly List<string> _pendingMessages = new List<string>();

            public int StartCount { get; private set; }
            public int StopCount { get; private set; }

            public void Enqueue(string message)
            {
                _pendingMessages.Add(message);
            }

            public void Start()
            {
                StartCount++;
            }

            public void Stop()
            {
                StopCount++;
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
}
