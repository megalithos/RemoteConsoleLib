using System;

namespace RemoteConsoleLib
{

    public struct CmdResult
    {
        public readonly string message;

        public CmdResult(string message)
        {
            this.message = message;
        }
    }

    public delegate CmdResult CommandHandler(string command);
}
