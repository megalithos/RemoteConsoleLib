using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using Newtonsoft.Json;

namespace RemoteConsoleLib
{
    internal class SocketNetworkStream : INetworkStream
    {
        private ISocket socket;
        private string remoteAddress;
        public SocketNetworkStream(ISocket socket, string remoteAddress = "")
        {
            this.socket = socket;
            outMessages = new List<IMessage>();
            this.remoteAddress = remoteAddress;
        }

        public void Dispose()
        {
            socket?.Close();
            socket = null;
        }

        private List<IMessage> outMessages;

        public string RemoteAddress => remoteAddress;

        public IReadOnlyList<IMessage> Receive()
        {
            outMessages.Clear();

            int counter = 0;
            while (TryReadOne(out IMessage message))
            {
                if (counter++ > 10_000)
                    throw new Exception($"long running while loop {nameof(SocketNetworkStream)}::{nameof(Receive)}");

                outMessages.Add(message);
            }

            return outMessages;
        }

        // payload:
        // [length (4 LE)][id (1)][...payload-utf8-string...]
        // - length includes only length of the payload-utf8-string
        private bool TryReadOne(out IMessage msg)
        {
            msg = null!;

            if (socket.Available < Globals.messageHeaderLengthBytes)
                return false;

            byte[] headerBytes = new byte[Globals.messageHeaderLengthBytes];
            int p = socket.Receive(headerBytes, SocketFlags.Peek);
            if (p < Globals.messageHeaderLengthBytes)
                return false;

            int length = headerBytes[0] | (headerBytes[1] << 8) | (headerBytes[2] << 16) | (headerBytes[3] << 24);

            int payloadLengthBytes = length;
            if (payloadLengthBytes < 0 || payloadLengthBytes > 1_000_000)
                throw new InvalidOperationException("bad len");

            if (socket.Available < Globals.messageHeaderLengthBytes + payloadLengthBytes)
                return false;

            MessageId messageId = (MessageId)headerBytes[4];
            ReadExact(headerBytes); // advance read ptr for the header

            if (payloadLengthBytes == 0)
            {
                var t0 = MessageIdTypeMapper.GetType(messageId);
                msg = (IMessage)Activator.CreateInstance(t0);
                return true;
            }

            byte[] payload = new byte[payloadLengthBytes];
            ReadExact(payload);

            var t = MessageIdTypeMapper.GetType(messageId);

            string json = Globals.encoding.GetString(payload);

            msg = JsonConvert.DeserializeObject(json, t) as IMessage;
            if (msg == null)
                throw new Exception("failed to deserialize message");

            return true;
        }

        private void ReadExact(byte[] buf)
        {
            int got = 0;
            while (got < buf.Length)
            {
                int n = socket.Receive(buf, got, buf.Length - got, SocketFlags.None);
                if (n == 0) throw new IOException("closed");
                got += n;
            }
        }

        private readonly object _sendLock = new object();
        public void Send(IMessage message)
        {
            byte id = (byte)MessageIdTypeMapper.GetMessageId(message.GetType());
            string json = JsonConvert.SerializeObject(message);
            int byteCount = Globals.encoding.GetByteCount(json);
            int fullMessageSize = byteCount + Globals.messageHeaderLengthBytes;

            if (fullMessageSize > Globals.maxPayloadSizeBytes)
                throw new InvalidOperationException($"too much data, max payload size is {Globals.maxPayloadSizeBytes} bytes");

            byte[] array = new byte[fullMessageSize];

            array[0] = (byte)(byteCount & 0xFF);
            array[1] = (byte)((byteCount >> 8) & 0xFF);
            array[2] = (byte)((byteCount >> 16) & 0xFF);
            array[3] = (byte)((byteCount >> 24) & 0xFF);

            array[4] = id;

            int written = Globals.encoding.GetBytes(json, 0, json.Length, array, 5);
            if (written != byteCount)
                throw new Exception("ASSERT FAILED: written == byteCount");

            lock (_sendLock)
            {
                int sent = 0;
                while (sent < array.Length)
                {
                    int writtenNow = socket.Send(array, sent, array.Length - sent, SocketFlags.None);
                    if (writtenNow == 0)
                        throw new IOException("closed");

                    sent += writtenNow;
                }
            }
        }
    }
}
