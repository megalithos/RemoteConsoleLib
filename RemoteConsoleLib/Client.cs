using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace RemoteConsoleLib
{
    internal class Client : IMessageProcessor
    {
        private volatile bool _isConnected;
        public bool IsConnected => _isConnected;
        private Connection connection;
        private ClientOptions clientOptions;
        private ISystemClock clock;
        private TimeSpan defaultTimeout = TimeSpan.FromSeconds(10);

        public event Action<string> OnServerMessage;
        public event Action OnDisconnected;

        public Client(ClientOptions clientOptions, ISystemClock clock)
        {
            this.clientOptions = clientOptions ?? throw new ArgumentNullException(nameof(clientOptions));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        private TaskCompletionSource<bool> _connectTcs;

        public async Task Connect(string ip, string port, CancellationToken cancellationToken, TimeSpan? timeout = null)
        {
            timeout ??= defaultTimeout;

            TcpClient client = new TcpClient();
            Globals.ConfigureTcpClient(client);

            (IPAddress address, ushort portValue) = AddressUtil.ValidateAndGetAddress(ip, port);

            Task connectTask = client.ConnectAsync(address, portValue);
            Task timeoutTask = Task.Delay(timeout.Value);
            Task cancelTask = Task.Delay(Timeout.Infinite, cancellationToken);

            var completed = await Task.WhenAny(connectTask, timeoutTask, cancelTask);

            if (completed == cancelTask)
                throw new OperationCanceledException(cancellationToken);

            if (completed == timeoutTask)
                throw new TimeoutException("Connect timed out.");

            if (completed == connectTask)
            {
                await connectTask;

                var welcomeTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                if (Interlocked.CompareExchange(ref _connectTcs, welcomeTcs, null) != null)
                    throw new InvalidOperationException("Connect already in progress");

                try
                {
                    SocketNetworkStream sns = new SocketNetworkStream(
                        new SocketWrap(client.Client),
                        (client.Client.RemoteEndPoint as IPEndPoint).ToStringBasedOnIPFormat());

                    this.connection = new Connection(sns, this);
                    this.connection.lastMessageRecvTime = clock.UtcNow;

                    Task welcomeTask = welcomeTcs.Task;
                    Task postConnectTimeoutTask = Task.Delay(timeout.Value);
                    Task postConnectCancelTask = Task.Delay(Timeout.Infinite, cancellationToken);

                    Task handshakeCompleted = await Task.WhenAny(welcomeTask, postConnectTimeoutTask, postConnectCancelTask);

                    if (handshakeCompleted == welcomeTask)
                    {
                        await welcomeTask;
                        return;
                    }

                    if (handshakeCompleted == postConnectCancelTask)
                    {
                        Disconnect();
                        throw new OperationCanceledException(cancellationToken);
                    }

                    Disconnect();
                    throw new TimeoutException("Connect timed out waiting for welcome message.");
                }
                finally
                {
                    Interlocked.CompareExchange(ref _connectTcs, null, welcomeTcs);
                }
            }
        }
        private TaskCompletionSource<bool> _authTcs;
        private TaskCompletionSource<bool> _commandTcs;
        private TaskCompletionSource<bool> _attachPipeTcs;
        private TaskCompletionSource<bool> _detachPipeTcs;
        private string command_result;
        private string attach_pipe_error;
        private string detach_pipe_error;
        public async Task Authenticate(string password, CancellationToken cancellationToken, TimeSpan? timeout)
        {
            if (!_isConnected)
                throw new InvalidOperationException("can not authenticate when not connected");

            if (!timeout.HasValue)
                timeout = defaultTimeout;

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            if (Interlocked.Exchange(ref _authTcs, tcs) != null)
            {
                throw new InvalidOperationException("Authentication already in progress");
            }

            try
            {
                connection.Send(new c2s_auth { password = password });

                var timeoutTask = Task.Delay(timeout.Value);
                var cancelTask = Task.Delay(Timeout.Infinite, cancellationToken);

                var completed = await Task.WhenAny(tcs.Task, timeoutTask, cancelTask);

                if (completed == cancelTask)
                    throw new OperationCanceledException(cancellationToken);

                if (completed == timeoutTask)
                    throw new TimeoutException("Authentication timed out.");

                bool success = await tcs.Task;

                if (!success)
                    throw new Exception("Authentication failed");
            }
            finally
            {
                Interlocked.Exchange(ref _authTcs, null);
            }

        }

        public async Task AttachPipe(string pipeName, CancellationToken cancellationToken, TimeSpan? timeout)
        {
            attach_pipe_error = null;

            if (!timeout.HasValue)
                timeout = defaultTimeout;

            if (!_isConnected)
                throw new InvalidOperationException("can not attach pipe when not connected");

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            if (Interlocked.Exchange(ref _attachPipeTcs, tcs) != null)
            {
                throw new InvalidOperationException("Pipe attach already in progress");
            }

            try
            {
                connection.Send(new c2s_attach_pipe { pipeName = pipeName });

                var timeoutTask = Task.Delay(timeout.Value);
                var cancelTask = Task.Delay(Timeout.Infinite, cancellationToken);

                var completed = await Task.WhenAny(tcs.Task, timeoutTask, cancelTask);

                if (completed == cancelTask)
                    throw new OperationCanceledException(cancellationToken);

                if (completed == timeoutTask)
                    throw new TimeoutException("Attach pipe timed out.");

                bool success = await tcs.Task;

                if (!success)
                    throw new Exception(attach_pipe_error ?? "Attach pipe failed");
            }
            finally
            {
                Interlocked.Exchange(ref _attachPipeTcs, null);
            }
        }

        public async Task DetachPipe(string pipeName, CancellationToken cancellationToken, TimeSpan? timeout)
        {
            detach_pipe_error = null;

            if (!timeout.HasValue)
                timeout = defaultTimeout;

            if (!_isConnected)
                throw new InvalidOperationException("can not detach pipe when not connected");

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            if (Interlocked.Exchange(ref _detachPipeTcs, tcs) != null)
            {
                throw new InvalidOperationException("Pipe detach already in progress");
            }

            try
            {
                connection.Send(new c2s_detach_pipe { pipeName = pipeName });

                var timeoutTask = Task.Delay(timeout.Value);
                var cancelTask = Task.Delay(Timeout.Infinite, cancellationToken);

                var completed = await Task.WhenAny(tcs.Task, timeoutTask, cancelTask);

                if (completed == cancelTask)
                    throw new OperationCanceledException(cancellationToken);

                if (completed == timeoutTask)
                    throw new TimeoutException("Detach pipe timed out.");

                bool success = await tcs.Task;

                if (!success)
                    throw new Exception(detach_pipe_error ?? "Detach pipe failed");
            }
            finally
            {
                Interlocked.Exchange(ref _detachPipeTcs, null);
            }
        }

        public async Task<string> ExecCommand(string command, CancellationToken cancellationToken, TimeSpan? timeout)
        {
            command_result = null;

            if (!timeout.HasValue)
                timeout = defaultTimeout;

            if (!_isConnected)
                throw new InvalidOperationException("can not exec command when not connected");

            if (!timeout.HasValue)
                timeout = defaultTimeout;

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            if (Interlocked.Exchange(ref _commandTcs, tcs) != null)
            {
                throw new InvalidOperationException("Command already in progress");
            }

            try
            {
                connection.Send(new c2s_command { command = command});

                var timeoutTask = Task.Delay(timeout.Value);
                var cancelTask = Task.Delay(Timeout.Infinite, cancellationToken);

                var completed = await Task.WhenAny(tcs.Task, timeoutTask, cancelTask);

                if (completed == cancelTask)
                    throw new OperationCanceledException(cancellationToken);

                if (completed == timeoutTask)
                    throw new TimeoutException("Command timed out.");

                bool success = await tcs.Task;
                return command_result;
            }
            finally
            {
                Interlocked.Exchange(ref _commandTcs, null);
            }

        }

        public void Update()
        {
            var activeConnection = this.connection;
            if (activeConnection == null)
                return;

            activeConnection.Update();

            if (!activeConnection.isConnected)
            {
                Disconnect();
                return;
            }

            if (_isConnected)
            {
                DisconnectIfStale();
            }
        }

        private void DisconnectIfStale()
        {
            if (connection == null)
                return;

            TimeSpan elapsedSinceLastMessage = clock.UtcNow - connection.lastMessageRecvTime;
            if (elapsedSinceLastMessage >= clientOptions.KeepaliveTimeoutThreshold)
            {
                Disconnect();
            }
        }

        private void Disconnect()
        {
            if (connection == null && !_isConnected)
                return;

            bool wasConnected = _isConnected;
            _isConnected = false;

            connection?.Dispose();
            connection = null;

            var pendingConnectTcs = Interlocked.Exchange(ref _connectTcs, null);
            pendingConnectTcs?.TrySetException(
                new InvalidOperationException("Disconnected before welcome message was received."));

            FailPendingRequest(ref _authTcs, "Disconnected before authentication completed.");
            FailPendingRequest(ref _commandTcs, "Disconnected before command completed.");
            FailPendingRequest(ref _attachPipeTcs, "Disconnected before attach pipe completed.");
            FailPendingRequest(ref _detachPipeTcs, "Disconnected before detach pipe completed.");

            if (wasConnected)
            {
                OnDisconnected?.Invoke();
            }
        }

        public int Process(IMessage message, Connection connection)
        {
            connection.lastMessageRecvTime = clock.UtcNow;
            if (message is s2c_auth_response authResp)
            {
                var tcs = _authTcs;
                if (tcs != null)
                {
                    if (authResp.ok)
                        tcs.TrySetResult(true);
                    else
                        tcs.TrySetResult(false);
                }

                return 0;
            }
            else if (message is s2c_welcome)
            {
                _isConnected = true;

                var tcs = Interlocked.Exchange(ref _connectTcs, null);
                tcs?.TrySetResult(true);

                return 0;
            }
            else if (message is s2c_message serverMessage)
            {
                OnServerMessage?.Invoke(serverMessage.message);
                return 0;
            }
            else if (message is s2c_ping pingMessage)
            {
                connection.Send(new c2s_pong());
                return 0;
            }
            else if (message is s2c_command_response commandResponseMessage)
            {
                var tcs = _commandTcs;
                if (tcs != null)
                {
                    tcs.TrySetResult(true);
                    command_result = commandResponseMessage.message;
                }

                return 0;
            }
            else if (message is s2c_attach_pipe_response attachPipeResponse)
            {
                var tcs = _attachPipeTcs;
                if (tcs != null)
                {
                    attach_pipe_error = attachPipeResponse.error;
                    tcs.TrySetResult(attachPipeResponse.ok);
                }

                return 0;
            }
            else if (message is s2c_detach_pipe_response detachPipeResponse)
            {
                var tcs = _detachPipeTcs;
                if (tcs != null)
                {
                    detach_pipe_error = detachPipeResponse.error;
                    tcs.TrySetResult(detachPipeResponse.ok);
                }

                return 0;
            }

            throw new NotImplementedException();
        }

        private static void FailPendingRequest(ref TaskCompletionSource<bool> tcs, string errorMessage)
        {
            var pendingTcs = Interlocked.Exchange(ref tcs, null);
            pendingTcs?.TrySetException(new InvalidOperationException(errorMessage));
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
