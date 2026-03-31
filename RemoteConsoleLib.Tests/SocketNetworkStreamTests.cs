using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace RemoteConsoleLib.Tests
{
    internal class SocketNetworkStreamTests
    {
        [Test]
        public void Send_Receive_Works_WithTwoMessages()
        {
            TestSocket socket_one = new TestSocket();
            SocketNetworkStream sns_one = new SocketNetworkStream(socket_one);

            TestSocket socket_two = new TestSocket();
            SocketNetworkStream sns_two = new SocketNetworkStream(socket_two);

            socket_one.OnSend += (byte[] buffer) =>
            {
                socket_two.QueueData(buffer);
            };

            const string password = "testpwd";
            const string test_command = "command a bb cc";
            sns_one.Send(new c2s_auth { password = password });
            sns_one.Send(new c2s_command { command = test_command });

            var list = sns_two.Receive();
            Assert.True(list != null && list.Count == 2, "list != null && list.Count == 2");
            Assert.True(list[0] is c2s_auth authMessage && authMessage.password == password);
            Assert.True(list[1] is c2s_command commandMessage && commandMessage.command == test_command);
        }

        [Test]
        public void Send_Receive_Works_WhenSocketSendOnlyWritesPartOfBuffer()
        {
            TestSocket socket_one = new TestSocket
            {
                MaxSendBytesPerCall = 3,
            };
            SocketNetworkStream sns_one = new SocketNetworkStream(socket_one);

            TestSocket socket_two = new TestSocket();
            SocketNetworkStream sns_two = new SocketNetworkStream(socket_two);

            socket_one.OnSend += buffer =>
            {
                socket_two.QueueData(buffer);
            };

            const string test_command = "command a bb cc";
            sns_one.Send(new c2s_command { command = test_command });

            var list = sns_two.Receive();
            Assert.That(list, Is.Not.Null);
            Assert.That(list.Count, Is.EqualTo(1));
            Assert.That(list[0] is c2s_command commandMessage && commandMessage.command == test_command);
        }

        [Test]
        public void Send_Receive_Works_WhenReceivingOnlySmallChunksOfData()
        {
            TestSocket socket_one = new TestSocket();
            SocketNetworkStream sns_one = new SocketNetworkStream(socket_one);

            TestSocket socket_two = new TestSocket();
            SocketNetworkStream sns_two = new SocketNetworkStream(socket_two);

            List<byte> sentData = new();
            socket_one.OnSend += (byte[] buffer) =>
            {
                sentData.AddRange(buffer);
            };

            const string password = "testpwd";
            const string test_command = "command a bb cc";
            sns_one.Send(new c2s_auth { password = password });
            sns_one.Send(new c2s_command { command = test_command });

            // no data yet
            IReadOnlyList<IMessage> list = sns_two.Receive();

            Assert.That(list == null || list.Count == 0);

            int sent = 0;

            List<IMessage> receivedMessages = new();

            // read one byte at a time
            for (int i = 0; i < sentData.Count; i++)
            {
                List<byte> slice = sentData.Slice(i, 1);
                socket_two.QueueData(CollectionsMarshal.AsSpan(slice));
                list = sns_two.Receive();
                if (list != null)
                {
                    foreach (var elem in list)
                    {
                        receivedMessages.Add(elem);
                    }
                }
            }

            Assert.True(receivedMessages != null && receivedMessages.Count == 2);
            Assert.True(receivedMessages[0] is c2s_auth authMessage && authMessage.password == password);
            Assert.True(receivedMessages[1] is c2s_command commandMessage && commandMessage.command == test_command);
        }

        // Deterministic "fuzz": randomized messages and chunk boundaries driven by a fixed seed.
        // Verifies that messages round-trip through SocketNetworkStream when bytes arrive in arbitrary chunks.
        [TestCase(0xC0FFEE)]
        [TestCase(123456789)]
        [TestCase(42)]
        public void Deterministic_Fuzz_SendReceive(int seed)
        {
            var rng = new Random(seed);

            // Arrange sockets and streams
            var socketSender = new TestSocket();
            var snsSender = new SocketNetworkStream(socketSender);

            var socketReceiver = new TestSocket();
            var snsReceiver = new SocketNetworkStream(socketReceiver);

            // Capture all bytes "on the wire"
            var wire = new List<byte>();
            socketSender.OnSend += buf => wire.AddRange(buf);

            // Generate a randomized sequence of messages (deterministic given seed).
            // Keep payloads modest to avoid hitting any max payload caps in Globals.
            int messageCount = rng.Next(50, 200); // number of messages to send
            var expected = new List<IMessage>(messageCount);

            for (int i = 0; i < messageCount; i++)
            {
                // Choose message type
                bool makeAuth = rng.NextDouble() < 0.4; // 40% auth, 60% command
                if (makeAuth)
                {
                    string pwd = RandomAscii(rng, rng.Next(0, 64)); // allow empty passwords too
                    var msg = new c2s_auth { password = pwd };
                    expected.Add(msg);
                    snsSender.Send(msg);
                }
                else
                {
                    // Occasionally generate a longer command
                    int maxLen = rng.NextDouble() < 0.15 ? 512 : 128;
                    string cmd = RandomAscii(rng, rng.Next(0, maxLen));
                    var msg = new c2s_command { command = cmd };
                    expected.Add(msg);
                    snsSender.Send(msg);
                }
            }

            // Act: deliver the bytes to the receiver in randomized chunk sizes and
            // pull messages as they become available.
            var received = new List<IMessage>(expected.Count);
            int pos = 0;
            while (pos < wire.Count)
            {
                // Weighted chunk sizes to mimic varied network fragmentation
                int chunkSize;
                double r = rng.NextDouble();
                if (r < 0.55) chunkSize = rng.Next(1, 5);         // very small
                else if (r < 0.90) chunkSize = rng.Next(5, 65);    // small/medium
                else chunkSize = rng.Next(65, 257);                // larger

                int take = Math.Min(chunkSize, wire.Count - pos);
                var chunk = new byte[take];
                wire.CopyTo(pos, chunk, 0, take);
                pos += take;

                socketReceiver.QueueData(chunk);

                var batch = snsReceiver.Receive();
                if (batch != null && batch.Count > 0)
                    received.AddRange(batch);
            }

            // Final drain to ensure nothing is stuck (should be no-op, but harmless)
            var finalBatch = snsReceiver.Receive();
            if (finalBatch != null && finalBatch.Count > 0)
                received.AddRange(finalBatch);

            // Assert: same number and same content, in order
            Assert.That(received.Count, Is.EqualTo(expected.Count),
                $"Seed {seed}: message count mismatch. Expected {expected.Count}, got {received.Count}.");

            for (int i = 0; i < expected.Count; i++)
            {
                var e = expected[i];
                var a = received[i];

                Assert.That(a.GetType(), Is.EqualTo(e.GetType()),
                    $"Seed {seed}: message {i} type mismatch. Expected {e.GetType().Name}, got {a.GetType().Name}.");

                switch (e)
                {
                    case c2s_auth ea:
                        var aa = (c2s_auth)a;
                        Assert.That(aa.password, Is.EqualTo(ea.password),
                            $"Seed {seed}: message {i} (c2s_auth) payload mismatch.");
                        break;

                    case c2s_command ec:
                        var ac = (c2s_command)a;
                        Assert.That(ac.command, Is.EqualTo(ec.command),
                            $"Seed {seed}: message {i} (c2s_command) payload mismatch.");
                        break;

                    default:
                        Assert.Fail($"Seed {seed}: unexpected message type {e.GetType().Name} in expected set.");
                        break;
                }
            }
        }

        private static string RandomAscii(Random rng, int length)
        {
            // Use a readable subset: letters, digits, space, and a few punctuation characters.
            const string alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 _-./:";
            var chars = new char[length];
            for (int i = 0; i < length; i++)
                chars[i] = alphabet[rng.Next(alphabet.Length)];
            return new string(chars);
        }

    }

    internal class TestSocket : ISocket
    {
        private readonly List<byte> queuedData = new();
        public event Action<byte[]> OnSend;
        public int? MaxSendBytesPerCall { get; init; }

        public int Available => queuedData.Count;

        public int Receive(byte[] buffer, SocketFlags flags)
        {
            if (flags != SocketFlags.Peek)
                throw new ArgumentException("only peek is supported");

            int count = Math.Min(buffer.Length, queuedData.Count);

            for (int i = 0; i < count; i++)
                buffer[i] = queuedData[i];

            return count;
        }

        public int Receive(byte[] buffer)
        {
            int count = Math.Min(buffer.Length, queuedData.Count);

            for (int i = 0; i < count; i++)
                buffer[i] = queuedData[i];

            if (count > 0)
                queuedData.RemoveRange(0, count);

            return count;
        }

        public void QueueData(Span<byte> data)
        {
            foreach (byte b in data)
                queuedData.Add(b);
        }

        public int Send(byte[] buffer, int offset, int size, SocketFlags socketFlags)
        {
            if (socketFlags != SocketFlags.None)
                throw new NotImplementedException();

            int bytesToSend = MaxSendBytesPerCall.HasValue ? Math.Min(MaxSendBytesPerCall.Value, size) : size;
            byte[] buf = new byte[bytesToSend];
            Array.Copy(buffer, offset, buf, 0, bytesToSend);
            OnSend?.Invoke(buf);
            return bytesToSend;
        }

        public void Close()
        {
        }

        public int Receive(byte[] buffer, int offset, int size, SocketFlags flags)
        {
            int count = Math.Min(size, queuedData.Count);

            for (int i = 0; i < count; i++)
                buffer[i + offset] = queuedData[i];

            if (count > 0)
                queuedData.RemoveRange(0, count);

            return count;
        }
    }
}
