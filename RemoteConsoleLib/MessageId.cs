namespace RemoteConsoleLib
{
    public enum MessageId
    {
        None = 0,

        s2c_ping = 1,
        s2c_message = 2,
        s2c_auth_response = 3,
        s2c_command_response = 4,
        s2c_welcome = 5,

        c2s_pong = 6,
        c2s_auth = 7,
        c2s_command = 8,

        s2c_attach_pipe_response = 9,
        s2c_detach_pipe_response = 10,
        c2s_attach_pipe = 11,
        c2s_detach_pipe = 12
    }
}
