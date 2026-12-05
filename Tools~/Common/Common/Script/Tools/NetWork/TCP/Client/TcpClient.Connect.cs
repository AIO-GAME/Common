#region

using System;
using System.Net.Sockets;
using System.Threading;

#endregion

namespace AIO.Net
{
    public partial class TcpClient
    {
        // A reservation exists even while the overridable socket factory is running.
        private sealed class ConnectionAttempt : SocketAsyncEventArgs
        {
            internal Socket Owner;
            internal ReceiveOperation Receive;
            internal SocketAsyncEventArgs Send;
            internal volatile bool Closing;
            internal int NotificationThread;
        }

        private readonly object connectionLock = new object();
        private volatile ConnectionAttempt current;
        private volatile bool connecting;
        private volatile bool connected;

        /// <summary>Whether a connection attempt is in progress.</summary>
        public bool IsConnecting => connecting;

        /// <summary>Whether the client is connected.</summary>
        public bool IsConnected => connected;

        /// <summary>
        /// Create a new socket object
        /// </summary>
        /// <remarks>
        /// Method may be override if you need to prepare some specific socket object in your implementation.
        /// </remarks>
        /// <returns>Socket object</returns>
        protected virtual Socket CreateSocket()
        {
            return new Socket(Endpoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        }

        private ConnectionAttempt PrepareConnection()
        {
            ConnectionAttempt attempt;
            lock (connectionLock)
            {
                // Only the disconnect notification itself may retry before it returns.
                if (IsDisposed || (current != null && current.NotificationThread != Thread.CurrentThread.ManagedThreadId))
                    return null;
                attempt = new ConnectionAttempt { RemoteEndPoint = Endpoint };
                current = attempt;
                connecting = true;
            }

            Socket created = null;
            try
            {
                created = CreateSocket();
                lock (connectionLock)
                {
                    if (!CanConnect(attempt)) return null;
                    if (created.AddressFamily == AddressFamily.InterNetworkV6) created.DualMode = Option.DualMode;
                    attempt.Receive = new ReceiveOperation(created);
                    attempt.Send = new SocketAsyncEventArgs();
                    attempt.Receive.Completed += OnAsyncCompleted;
                    attempt.Send.Completed += OnAsyncCompleted;
                    attempt.Completed += OnAsyncCompleted;
                    _sendNetBufferMain = new NetBuffer();
                    _sendNetBufferFlush = new NetBuffer();
                    Socket = attempt.Owner = created;
                    created = null;
                    IsSocketDisposed = false;
                }
                OnConnecting();
                return attempt;
            }
            catch
            {
                CloseAttempt(attempt, false);
                throw;
            }
            finally { created?.Dispose(); }
        }

        // Read while holding connectionLock.
        private bool CanConnect(ConnectionAttempt attempt) =>
            current == attempt && !attempt.Closing && !IsDisposed && IsConnecting;

        private bool FinishConnect(ConnectionAttempt attempt)
        {
            lock (connectionLock)
            {
                if (!CanConnect(attempt)) return false;
                if (Option.KeepAlive)
                    attempt.Owner.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                if (Option.NoDelay)
                    attempt.Owner.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay, true);

                var buffer = TcpReceiveBuffer.Create(Option.ReceiveBufferSize, Option.ReceiveBufferLimit);
                attempt.Receive.SetBuffer(buffer, 0, buffer.Length);
                _sendNetBufferMain.Reserve(Option.SendBufferSize);
                _sendNetBufferFlush.Reserve(Option.SendBufferSize);
                BytesPending = BytesSending = BytesSent = BytesReceived = 0;
                connected = true;
                connecting = false;
                return true;
            }
        }

        private void NotifyConnected(ConnectionAttempt attempt)
        {
            if (current != attempt || attempt.Closing || !IsConnected) return;
            OnConnected();
            if (current == attempt && !attempt.Closing && IsConnected && _sendNetBufferMain.IsEmpty) OnEmpty();
        }

        /// <summary>
        /// Connect the client (synchronous)
        /// </summary>
        /// <remarks>
        /// Please note that synchronous connect will not receive data automatically!
        /// You should use Receive() or ReceiveAsync() method manually after successful connection.
        /// </remarks>
        /// <returns>'true' if the client was successfully connected, 'false' if the client failed to connect</returns>
        public virtual bool Connect()
        {
            var attempt = PrepareConnection();
            if (attempt == null) return false;
            try
            {
                lock (connectionLock)
                    if (!CanConnect(attempt)) return false;
                attempt.Owner.Connect(Endpoint);
                if (!FinishConnect(attempt)) return false;
            }
            catch (SocketException ex)
            {
                try
                {
                    if (current == attempt && !attempt.Closing) SendError(ex.SocketErrorCode);
                }
                finally { CloseAttempt(attempt, true); }
                return false;
            }
            catch (ObjectDisposedException) when (current != attempt || attempt.Closing) { return false; }
            catch
            {
                CloseAttempt(attempt, true);
                throw;
            }
            NotifyConnected(attempt);
            return true;
        }

        /// <summary>
        /// Disconnect the client (synchronous)
        /// </summary>
        /// <returns>'true' if the client was successfully disconnected, 'false' if the client is already disconnected</returns>
        public virtual bool Disconnect()
        {
            return CloseAttempt(current, true);
        }

        private bool CloseAttempt(ConnectionAttempt attempt, bool notifyDisconnecting, SocketError error = SocketError.Success)
        {
            lock (connectionLock)
            {
                if (attempt == null || attempt != current || attempt.Closing) return false;
                attempt.Closing = true;
            }

            try
            {
                try
                {
                    if (notifyDisconnecting) OnDisconnecting();
                }
                finally
                {
                    connected = false;
                    if (attempt.Owner != null)
                    {
                        try { attempt.Owner.Shutdown(SocketShutdown.Both); }
                        catch (SocketException) { }
                        catch (ObjectDisposedException) { }
                        attempt.Owner.Dispose();
                        Sending = false;
                        ClearBuffers();
                    }
                    attempt.Receive?.Dispose();
                    attempt.Send?.Dispose();
                    attempt.Dispose();
                    IsSocketDisposed = true;
                    connecting = false;
                }

                lock (connectionLock) attempt.NotificationThread = Thread.CurrentThread.ManagedThreadId;
                if (error != SocketError.Success) SendError(error);
                if (current == attempt) OnDisconnected();
            }
            finally
            {
                lock (connectionLock)
                    if (current == attempt) current = null;
            }
            return true;
        }

        /// <summary>
        /// Reconnect the client (synchronous)
        /// </summary>
        /// <returns>'true' if the client was successfully reconnected, 'false' if the client is already reconnected</returns>
        public virtual bool Reconnect()
        {
            return Disconnect() && Connect();
        }

        /// <summary>
        /// Connect the client (asynchronous)
        /// </summary>
        /// <returns>'true' if the client was successfully connected, 'false' if the client failed to connect</returns>
        public virtual bool ConnectAsync()
        {
            var attempt = PrepareConnection();
            if (attempt == null) return false;
            try
            {
                lock (connectionLock)
                {
                    if (!CanConnect(attempt)) return false;
                    if (attempt.Owner.ConnectAsync(attempt)) return true;
                }
            }
            catch
            {
                CloseAttempt(attempt, false);
                throw;
            }
            ProcessConnect(attempt);
            return true;
        }

        /// <summary>
        /// Disconnect the client (asynchronous)
        /// </summary>
        /// <returns>'true' if the client was successfully disconnected, 'false' if the client is already disconnected</returns>
        public virtual bool DisconnectAsync()
        {
            return Disconnect();
        }

        /// <summary>
        /// Reconnect the client (asynchronous)
        /// </summary>
        /// <returns>'true' if the client was successfully reconnected, 'false' if the client is already reconnected</returns>
        public virtual bool ReconnectAsync()
        {
            var previous = Socket;
            if (!DisconnectAsync())
                return false;

            while (IsConnected && Socket == previous)
                Thread.Yield();

            return Socket == previous && ConnectAsync();
        }

        /// <summary>
        /// This method is invoked when an asynchronous connect operation completes
        /// </summary>
        private void ProcessConnect(ConnectionAttempt attempt)
        {
            if (current != attempt || attempt.Closing) return;
            var error = attempt.SocketError;
            if (error != SocketError.Success)
            {
                CloseAttempt(attempt, false, error);
                return;
            }
            try
            {
                if (!FinishConnect(attempt)) return;
            }
            catch (SocketException ex)
            {
                CloseAttempt(attempt, false, ex.SocketErrorCode);
                return;
            }
            catch (ArgumentException)
            {
                CloseAttempt(attempt, false, SocketError.InvalidArgument);
                return;
            }
            catch
            {
                CloseAttempt(attempt, false);
                throw;
            }
            StartReceive(attempt.Receive);
            NotifyConnected(attempt);
        }
    }
}
