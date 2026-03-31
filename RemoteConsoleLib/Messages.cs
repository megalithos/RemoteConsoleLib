namespace RemoteConsoleLib
{
    internal abstract class Message : IMessage
    {
    }

    [MessageId(MessageId.s2c_ping)]
    internal class s2c_ping : Message
    {
    }

    [MessageId(MessageId.c2s_pong)]
    internal class c2s_pong : Message
    {
    }

    [MessageId(MessageId.c2s_command)]
    internal class c2s_command : Message
    {
        public string command { get; set; }
    }

    [MessageId(MessageId.c2s_attach_pipe)]
    internal class c2s_attach_pipe : Message
    {
        public string pipeName { get; set; }
    }

    [MessageId(MessageId.c2s_detach_pipe)]
    internal class c2s_detach_pipe : Message
    {
        public string pipeName { get; set; }
    }

    [MessageId(MessageId.s2c_command_response)]
    internal class s2c_command_response : Message
    {
        public string message { get; set; }
    }

    [MessageId(MessageId.s2c_attach_pipe_response)]
    internal class s2c_attach_pipe_response : Message
    {
        public bool ok { get; set; }
        public string error { get; set; }
    }

    [MessageId(MessageId.s2c_detach_pipe_response)]
    internal class s2c_detach_pipe_response : Message
    {
        public bool ok { get; set; }
        public string error { get; set; }
    }

    [MessageId(MessageId.c2s_auth)]
    internal class c2s_auth : Message
    {
        public string password { get; set; }
    }

    [MessageId(MessageId.s2c_auth_response)]
    internal class s2c_auth_response : Message
    {
        public bool ok { get; set; }
    }

    [MessageId(MessageId.s2c_message)]
    internal class s2c_message : Message
    {
        public string message { get; set; }
    }

    [MessageId(MessageId.s2c_welcome)]
    internal class s2c_welcome : Message
    {
        public string message { get; set; }
    }
}
