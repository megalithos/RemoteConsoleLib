using System.Text;

namespace RemoteConsoleLib
{
    public struct MessageData
    {
        public readonly int messageLength;
        public readonly int payloadLength;
        public readonly MessageId messageId;
        public readonly string payload;

        public MessageData(int messageLength, int payloadLength, MessageId messageId, string payload)
        {
            this.payloadLength = payloadLength;
            this.messageId = messageId;
            this.payload = payload;
            this.messageLength = messageLength;
        }

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(nameof(MessageData) + $" (len = {messageLength}):");
            sb.AppendLine($"  {nameof(payloadLength)}: {payloadLength}");
            sb.AppendLine($"  {nameof(messageId)}: {messageId} ({(int)messageId})");
            sb.AppendLine($"  {nameof(payload)}: '{payload}'");
            return sb.ToString();
        }
    }
}
