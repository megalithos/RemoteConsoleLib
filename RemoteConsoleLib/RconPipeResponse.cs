namespace RemoteConsoleLib
{
    public readonly struct RconPipeResponse
    {
        public readonly bool ok;
        public readonly string error;

        public RconPipeResponse(bool ok, string error)
        {
            this.ok = ok;
            this.error = error;
        }

        public static RconPipeResponse Success()
        {
            return new RconPipeResponse(true, null);
        }

        public static RconPipeResponse Failure(string error)
        {
            return new RconPipeResponse(false, error);
        }
    }
}
