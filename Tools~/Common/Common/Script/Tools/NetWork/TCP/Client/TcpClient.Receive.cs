#region

using System;
using System.Net.Sockets;
using System.Threading;

#endregion

namespace AIO.Net
{
    public partial class TcpClient
    {
        private sealed class ReceiveOperation : SocketAsyncEventArgs
        {
            internal readonly Socket Owner;
            internal int Started;

            internal ReceiveOperation(Socket owner) { Owner = owner; }
        }

        private ReceiveOperation ReceiveEventArg => current?.Receive;

        internal virtual void OnReceiveEof(bool asynchronous)
        {
            if (asynchronous) DisconnectAsync();
        }

        /// <summary>
        /// Receive data from the server (synchronous)
        /// </summary>
        /// <param name="buffer">Buffer to receive</param>
        /// <returns>Size of received data</returns>
        public int Receive(byte[] buffer)
        {
            return Receive(buffer, 0, buffer.Length);
        }

        /// <summary>
        /// Receive data from the server (synchronous)
        /// </summary>
        /// <param name="buffer">Buffer to receive</param>
        /// <param name="offset">Buffer offset</param>
        /// <param name="size">Buffer size</param>
        /// <returns>Size of received data</returns>
        public virtual int Receive(byte[] buffer, int offset, int size)
        {
            if (!IsConnected)
                return 0;

            if (buffer is null || buffer.Length == 0 || size == 0)
                return 0;

            // Receive data from the server
            var socket = Socket;
            var received = socket.Receive(buffer, offset, size, SocketFlags.None, out var ec);
            if (socket != Socket) return received;
            if (received > 0)
            {
                // Update statistic
                BytesReceived += received;
                OnReceived(buffer, offset, received);
            }

            // Check for socket error
            if (socket != Socket) return received;
            if (ec != SocketError.Success)
            {
                SendError(ec);
                if (socket == Socket) Disconnect();
            }

            else if (received == 0)
                OnReceiveEof(false);

            return received;
        }

        /// <summary>
        /// Receive data from the server (asynchronous)
        /// </summary>
        public virtual void ReceiveAsync()
        {
            // Try to receive data from the server
            StartReceive(ReceiveEventArg);
        }

        /// <summary>
        /// Try to receive new data
        /// </summary>
        private void StartReceive(ReceiveOperation operation)
        {
            if (!IsConnected || operation == null || Interlocked.Exchange(ref operation.Started, 1) != 0) return;
            ContinueReceive(operation);
        }

        private void ContinueReceive(ReceiveOperation operation)
        {
            try
            {
                while (IsConnected && operation == ReceiveEventArg)
                {
                    if (operation.Owner.ReceiveAsync(operation) || !ProcessReceive(operation)) return;
                }
            }
            catch (ObjectDisposedException) { }
        }

        /// <summary>
        /// This method is invoked when an asynchronous receive operation completes
        /// </summary>
        private bool ProcessReceive(ReceiveOperation e)
        {
            if (!IsConnected || e != ReceiveEventArg) return false;

            var size = e.BytesTransferred;
            if (size > 0) // Received some data from the server
            {
                // Update statistic
                BytesReceived += size;

                // Call the buffer received handler
                OnReceived(e.Buffer, e.Offset, size);
                if (!IsConnected || e != ReceiveEventArg) return false;
                var next = TcpReceiveBuffer.AfterRead(e.Buffer, size, Option.ReceiveBufferLimit);
                if (next != e.Buffer) e.SetBuffer(next, 0, next.Length);
            }

            // Try to receive again if the client is valid
            if (e.SocketError == SocketError.Success)
            {
                // If zero is returned from a read operation, the remote end has closed the connection
                if (size > 0) return true;
                OnReceiveEof(true);
            }
            else
            {
                SendError(e.SocketError);
                if (e == ReceiveEventArg) DisconnectAsync();
            }

            return false;
        }
    }
}
