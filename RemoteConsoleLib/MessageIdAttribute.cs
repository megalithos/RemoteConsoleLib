using System;
using System.Collections.Generic;
using System.Text;

namespace RemoteConsoleLib
{
    internal class MessageIdAttribute : Attribute
    {
        public readonly MessageId messageId;

        public MessageIdAttribute(MessageId messageId)
        {
            this.messageId = messageId;
        }
    }
}
