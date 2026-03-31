using System;
using System.Threading;
using System.Threading.Tasks;

namespace RemoteConsoleLib
{
    public class RconClient
    {
        public event Action OnDisconnected;

        private readonly Client client;
        public event Action<string> OnServerMessage;
        private volatile bool _running = false;
        public bool IsConnected => client.IsConnected;

        public RconClient(ClientOptions clientOptions)
        {
            client = new Client(clientOptions, new SystemClock());
            client.OnServerMessage += (m) => OnServerMessage?.Invoke(m);
            client.OnDisconnected += () => OnDisconnected?.Invoke();
        }

        public async Task Connect(string ip, string port, CancellationToken token, TimeSpan? timeout = null)
        {
            await client.Connect(ip, port, token, timeout);
        }

        public async Task Authenticate(string password, CancellationToken token, TimeSpan? timeout = null)
        {
            await client.Authenticate(password, token, timeout);
        }

        public async Task<string> ExecCommand(string command, CancellationToken token, TimeSpan? timeout = null)
        {
            return await client.ExecCommand(command, token, timeout);
        }

        public async Task AttachPipe(string pipeName, CancellationToken token, TimeSpan? timeout = null)
        {
            await client.AttachPipe(pipeName, token, timeout);
        }

        public async Task DetachPipe(string pipeName, CancellationToken token, TimeSpan? timeout = null)
        {
            await client.DetachPipe(pipeName, token, timeout);
        }

        public void Start()
        {
            _running = true;
            MainTask();
        }

        public void Stop()
        {
            if (_running)
            {
                _running = false;
                client.Dispose();
            }
        }

        private async Task MainTask()
        {
            while (_running)
            {
                try
                {
                    client.Update();
                }
                catch (Exception e)
                {
                    Stop();
                }
                await Task.Delay(10);
            }
        }
    }
}
