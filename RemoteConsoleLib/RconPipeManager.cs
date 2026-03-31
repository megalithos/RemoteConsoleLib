using System;
using System.Collections.Generic;

namespace RemoteConsoleLib
{
    internal sealed class RconPipeManager : IRconPipeDispatcher
    {
        private readonly Dictionary<string, PipeState> _pipeStateByName =
            new Dictionary<string, PipeState>(StringComparer.OrdinalIgnoreCase);

        public void RegisterPipeSource(string pipeName, IRconPipeSource pipeSource)
        {
            string normalizedPipeName = NormalizePipeName(pipeName, out string error);
            if (error != null)
                throw new ArgumentException(error, nameof(pipeName));

            if (pipeSource == null)
                throw new ArgumentNullException(nameof(pipeSource));

            if (_pipeStateByName.ContainsKey(normalizedPipeName))
                throw new InvalidOperationException($"Pipe '{normalizedPipeName}' is already registered.");

            _pipeStateByName.Add(normalizedPipeName, new PipeState(pipeSource));
        }

        public void UnregisterPipeSource(string pipeName)
        {
            string normalizedPipeName = NormalizePipeName(pipeName, out string error);
            if (error != null)
                throw new ArgumentException(error, nameof(pipeName));

            if (!_pipeStateByName.TryGetValue(normalizedPipeName, out PipeState pipeState))
                return;

            _pipeStateByName.Remove(normalizedPipeName);
            pipeState.Source.Stop();
        }

        public RconPipeResponse AttachPipe(ConnectionId connectionId, string pipeName)
        {
            string normalizedPipeName = NormalizePipeName(pipeName, out string error);
            if (error != null)
                return RconPipeResponse.Failure(error);

            if (!_pipeStateByName.TryGetValue(normalizedPipeName, out PipeState pipeState))
                return RconPipeResponse.Failure($"Unknown pipe '{normalizedPipeName}'");

            bool shouldStartPipeSource = pipeState.Subscribers.Count == 0;
            if (!pipeState.Subscribers.Contains(connectionId))
                pipeState.Subscribers.Add(connectionId);

            if (shouldStartPipeSource)
                pipeState.Source.Start();

            return RconPipeResponse.Success();
        }

        public RconPipeResponse DetachPipe(ConnectionId connectionId, string pipeName)
        {
            string normalizedPipeName = NormalizePipeName(pipeName, out string error);
            if (error != null)
                return RconPipeResponse.Failure(error);

            if (!_pipeStateByName.TryGetValue(normalizedPipeName, out PipeState pipeState))
                return RconPipeResponse.Failure($"Unknown pipe '{normalizedPipeName}'");

            if (pipeState.Subscribers.Remove(connectionId) &&
                pipeState.Subscribers.Count == 0)
            {
                pipeState.Source.Stop();
            }

            return RconPipeResponse.Success();
        }

        public void HandleClientDisconnected(ConnectionId connectionId)
        {
            foreach (PipeState pipeState in _pipeStateByName.Values)
            {
                if (pipeState.Subscribers.Remove(connectionId) &&
                    pipeState.Subscribers.Count == 0)
                {
                    pipeState.Source.Stop();
                }
            }
        }

        public void FlushMessages(Action<ConnectionId, string> sendMessage)
        {
            if (sendMessage == null)
                throw new ArgumentNullException(nameof(sendMessage));

            foreach (PipeState pipeState in _pipeStateByName.Values)
            {
                if (pipeState.Subscribers.Count == 0)
                    continue;

                IReadOnlyList<string> pendingMessages = pipeState.Source.DrainPendingMessages();
                if (pendingMessages == null || pendingMessages.Count == 0)
                    continue;

                // TODO: fix GC ToArray()?
                ConnectionId[] subscribers = pipeState.Subscribers.ToArray();
                foreach (string message in pendingMessages)
                {
                    foreach (ConnectionId connectionId in subscribers)
                    {
                        sendMessage(connectionId, message);
                    }
                }
            }
        }

        public void Shutdown()
        {
            foreach (PipeState pipeState in _pipeStateByName.Values)
            {
                pipeState.Source.Stop();
            }

            _pipeStateByName.Clear();
        }

        private static string NormalizePipeName(string pipeName, out string error)
        {
            if (pipeName == null)
            {
                error = "Pipe name cannot be null.";
                return null;
            }

            string normalizedPipeName = pipeName.Trim();
            if (normalizedPipeName.Length == 0)
            {
                error = "Pipe name cannot be empty.";
                return null;
            }

            error = null;
            return normalizedPipeName;
        }

        private sealed class PipeState
        {
            public PipeState(IRconPipeSource source)
            {
                Source = source;
                Subscribers = new List<ConnectionId>();
            }

            public IRconPipeSource Source { get; }

            public List<ConnectionId> Subscribers { get; }
        }
    }
}
