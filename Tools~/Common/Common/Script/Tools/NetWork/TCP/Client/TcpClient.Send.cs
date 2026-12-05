#region

using System;
using System.Net.Sockets;
using System.Threading;

#endregion

namespace AIO.Net
{
    public partial class TcpClient
    {
        private protected readonly object     SendLock = new object();
        private          NetBuffer            _sendNetBufferFlush;
        private          NetBuffer            _sendNetBufferMain;
        private          long                 SendBufferFlushOffset;
        private          SocketAsyncEventArgs SendEventArg => current?.Send;
        private          bool                 Sending;


        /// <summary>
        /// Try to send pending data
        /// </summary>
        private void TrySend(SocketAsyncEventArgs operation)
        {
            if (!IsConnected) return;

            var socket = Socket;
            var empty = false;
            var process = true;

            while (process)
            {
                process = false;

                lock (SendLock)
                {
                    if (!IsConnected || operation != SendEventArg) return;
                    // Is previous socket send in progress?
                    if (_sendNetBufferFlush.IsEmpty)
                    {
                        // Swap flush and main buffers
                        _sendNetBufferFlush   = Interlocked.Exchange(ref _sendNetBufferMain, _sendNetBufferFlush);
                        SendBufferFlushOffset = 0;

                        // Update statistic
                        BytesPending =  0;
                        BytesSending += _sendNetBufferFlush.Count;

                        // Check if the flush buffer is empty
                        if (_sendNetBufferFlush.IsEmpty)
                        {
                            // Need to call empty send buffer handler
                            empty = true;

                            // End sending process
                            Sending = false;
                        }
                    }
                }

                // Call the empty send buffer handler
                if (empty)
                {
                    OnEmpty();
                    return;
                }

                try
                {
                    // Async write with the write handler
                    operation.SetBuffer(_sendNetBufferFlush.Arrays, (int)SendBufferFlushOffset,
                                           (int)(_sendNetBufferFlush.Count - SendBufferFlushOffset));
                    if (!socket.SendAsync(operation))
                        process = ProcessSend(operation);
                }
                catch (ObjectDisposedException) { }
            }
        }

        /// <summary>
        /// This method is invoked when an asynchronous send operation completes
        /// </summary>
        private bool ProcessSend(SocketAsyncEventArgs e)
        {
            if (!IsConnected || e != SendEventArg) return false;

            var size = e.BytesTransferred;

            // Send some data to the server
            if (size > 0)
            {
                // Update statistic
                BytesSending -= size;
                BytesSent    += size;

                // Increase the flush buffer offset
                SendBufferFlushOffset += size;

                // Successfully send the whole flush buffer
                if (SendBufferFlushOffset == _sendNetBufferFlush.Count)
                {
                    // Clear the flush buffer
                    _sendNetBufferFlush.Clear();
                    SendBufferFlushOffset = 0;
                }

                // Call the buffer sent handler
                OnSent(size, BytesPending + BytesSending);
                if (!IsConnected || e != SendEventArg) return false;
            }

            // Try to send again if the client is valid
            if (e.SocketError == SocketError.Success)
            {
                return true;
            }

            SendError(e.SocketError);
            if (e == SendEventArg) DisconnectAsync();
            return false;
        }

        #region Send Synchronous

        /// <summary>
        /// Send data to the server (synchronous)
        /// </summary>
        /// <param name="buffer">Buffer to send</param>
        /// <param name="offset">Buffer offset</param>
        /// <param name="size">Buffer size</param>
        /// <returns>Size of sent data</returns>
        public virtual long Send(byte[] buffer, int offset, int size)
        {
            if (!IsConnected)
                return 0;

            if (buffer is null || size == 0)
                return 0;

            // Sent data to the server
            var socket = Socket;
            long sent = socket.Send(buffer, offset, size, SocketFlags.None, out var ec);
            if (socket != Socket) return sent;
            if (sent > 0)
            {
                // Update statistic
                BytesSent += sent;

                // Call the buffer sent handler
                OnSent(sent, BytesPending + BytesSending);
            }

            // Check for socket error
            if (socket == Socket && ec != SocketError.Success)
            {
                SendError(ec);
                if (socket == Socket) Disconnect();
            }

            return sent;
        }

        /// <summary>
        /// Send data to the server (synchronous)
        /// </summary>
        /// <param name="buffer">Buffer to send</param>
        /// <returns>Size of sent data</returns>
        public long Send(byte[] buffer)
        {
            return buffer == null ? 0 : Send(buffer, 0, buffer.Length);
        }

        /// <summary>
        /// Send text to the server (synchronous)
        /// </summary>
        /// <param name="text">Text to send as a span of characters</param>
        /// <returns>Size of sent text</returns>
        public long Send(string text)
        {
            var data = new BufferByte();
            data.WriteString(text);
            return Send(data.ToArray());
        }

        /// <summary>
        /// Send text to the server (synchronous)
        /// </summary>
        /// <param name="buffer">Buffer to send</param>
        /// <returns>Size of sent text</returns>
        public long Send(BufferByte buffer)
        {
            return Send(buffer.ToArray());
        }

        #endregion

        #region Send Asynchronous

        /// <summary>
        /// Send data to the server (asynchronous)
        /// </summary>
        /// <param name="buffer">Buffer to send</param>
        /// <returns>'true' if the data was successfully sent, 'false' if the client is not connected</returns>
        public bool SendAsync(byte[] buffer)
        {
            return SendAsync(buffer, 0, buffer?.Length ?? 0);
        }

        /// <summary>
        /// Send data to the server (asynchronous)
        /// </summary>
        /// <param name="buffer">Buffer to send</param>
        /// <param name="offset">Buffer offset</param>
        /// <param name="size">Buffer size</param>
        /// <returns>'true' if the data was successfully sent, 'false' if the client is not connected</returns>
        public bool SendAsync(byte[] buffer, int offset, int size) =>
            EnqueueOn(Socket, buffer, offset, size);

        private protected bool CanSendOn(Socket owner)
        {
            var attempt = current;
            return owner != null && attempt != null && attempt.Owner == owner && !attempt.Closing && IsConnected;
        }

        private protected bool EnqueueOn(Socket owner, byte[] buffer, int offset, int size)
        {
            if (!CanSendOn(owner)) return false;
            if (buffer is null || size == 0) return true;

            lock (SendLock)
            {
                if (!CanSendOn(owner)) return false;
                if ((uint)offset > (uint)buffer.Length || (uint)size > (uint)(buffer.Length - offset))
                    throw new ArgumentOutOfRangeException();
                // Check the send buffer limit
                if (!_sendNetBufferMain.CanAppend(size, Option.SendBufferLimit))
                {
                    SendError(SocketError.NoBufferSpaceAvailable);
                    return false;
                }

                // Fill the main send buffer
                _sendNetBufferMain.Write(buffer, offset, size);

                // Update statistic
                BytesPending = _sendNetBufferMain.Count;

                // Avoid multiple send handlers
                if (Sending) return true;

                Sending = true;

                // Try to send the main buffer
                TrySend(SendEventArg);
            }

            return true;
        }

        /// <summary>
        /// Send text to the server (asynchronous)
        /// </summary>
        /// <param name="text">Text to send as a span of characters</param>
        /// <returns>'true' if the text was successfully sent, 'false' if the client is not connected</returns>
        public bool SendAsync(string text)
        {
            var owner = Socket;
            var buffer = new BufferByte();
            buffer.WriteString(text);
            var data = buffer.ToArray();
            return EnqueueOn(owner, data, 0, data.Length);
        }

        /// <summary>
        /// Send text to the server (asynchronous)
        /// </summary>
        /// <param name="buffer">Buffer to send</param>
        /// <returns>'true' if the text was successfully sent, 'false' if the client is not connected</returns>
        public bool SendAsync(BufferByte buffer)
        {
            var owner = Socket;
            var data = buffer.ToArray();
            return EnqueueOn(owner, data, 0, data.Length);
        }

        #endregion
    }
}
