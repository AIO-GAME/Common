#region

using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Collections.Generic;

#endregion

namespace AIO.Net
{
    /// <summary>
    /// HTTP client is used to communicate with HTTP Web server. It allows to send GET, POST, PUT, DELETE requests and receive HTTP result.
    /// </summary>
    /// <remarks>Thread-safe.</remarks>
    public class HttpClient : TcpClient
    {
        private volatile HttpReceiveLimits receiveLimits = HttpReceiveLimits.Default;

        /// <summary>Limits applied when the first byte of each incoming response is received.</summary>
        public HttpReceiveLimits ReceiveLimits
        {
            get => receiveLimits;
            set => receiveLimits = value ?? throw new System.ArgumentNullException(nameof(value));
        }

        /// <summary>
        /// Initialize HTTP client with a given IP address and port number
        /// </summary>
        /// <param name="address">IP address</param>
        /// <param name="port">Port number</param>
        public HttpClient(IPAddress address, int port) : base(address, port)
        {
            Request  = new HttpRequest();
            Response = new HttpResponse();
        }

        /// <summary>
        /// Initialize HTTP client with a given IP address and port number
        /// </summary>
        /// <param name="address">IP address</param>
        /// <param name="port">Port number</param>
        public HttpClient(string address, int port) : base(address, port)
        {
            Request  = new HttpRequest();
            Response = new HttpResponse();
        }

        /// <summary>
        /// Initialize HTTP client with a given DNS endpoint
        /// </summary>
        /// <param name="endpoint">DNS endpoint</param>
        public HttpClient(DnsEndPoint endpoint) : base(endpoint)
        {
            Request  = new HttpRequest();
            Response = new HttpResponse();
        }

        /// <summary>
        /// Initialize HTTP client with a given IP endpoint
        /// </summary>
        /// <param name="endpoint">IP endpoint</param>
        public HttpClient(IPEndPoint endpoint) : base(endpoint)
        {
            Request  = new HttpRequest();
            Response = new HttpResponse();
        }

        /// <summary>
        /// Get the HTTP request
        /// </summary>
        public HttpRequest Request { get; protected set; }

        /// <summary>
        /// Get the HTTP response
        /// </summary>
        protected HttpResponse Response { get; set; }

        #region Send request / Send request body

        /// <summary>
        /// Send the current HTTP request (synchronous)
        /// </summary>
        /// <returns>Size of sent data</returns>
        public long SendRequest()
        {
            return SendRequest(Request);
        }

        /// <summary>
        /// Send the HTTP request (synchronous)
        /// </summary>
        /// <param name="request">HTTP request</param>
        /// <returns>Size of sent data</returns>
        /// <remarks>Returns zero while an earlier asynchronous write is pending. Use SendRequestAsync
        /// to queue another request in that case.</remarks>
        public long SendRequest(HttpRequest request)
        {
            var owner = Socket;
            lock (SendLock)
            {
                var data = request.Cache;
                int length = data.Count;
                int start = data.Offset;
                byte[] buffer = data.Arrays;
                // A direct socket write cannot pass already queued HTTP bytes.
                if (!CanSendOn(owner) || length == 0 || BytesPending > 0 || BytesSending > 0) return 0;
                var pending = Track(request);
                int sent = 0;
                try
                {
                    return sent = SendAllOn(owner, buffer, start, length);
                }
                finally
                {
                    if (sent < length) Untrack(pending);
                }
            }
        }

        /// <summary>
        /// Send the HTTP request body (synchronous)
        /// </summary>
        /// <param name="body">HTTP request body</param>
        /// <returns>Size of sent data</returns>
        public long SendRequestBody(string body)
        {
            var owner = Socket;
            var bytes = System.Text.Encoding.UTF8.GetBytes(body ?? string.Empty);
            return SendRequestBodyOn(owner, bytes, 0, bytes.Length);
        }

        /// <summary>
        /// Send the HTTP request body (synchronous)
        /// </summary>
        /// <param name="buffer">HTTP request body buffer</param>
        /// <returns>Size of sent data</returns>
        public long SendRequestBody(byte[] buffer)
        {
            return buffer == null ? 0 : SendRequestBody(buffer, 0, buffer.Length);
        }

        /// <summary>
        /// Send the HTTP request body (synchronous)
        /// </summary>
        /// <param name="buffer">HTTP request body buffer</param>
        /// <param name="offset">HTTP request body buffer offset</param>
        /// <param name="size">HTTP request body size</param>
        /// <returns>Size of sent data</returns>
        public long SendRequestBody(byte[] buffer, long offset, long size)
        {
            return SendRequestBodyOn(Socket, buffer, offset, size);
        }

        private long SendRequestBodyOn(Socket owner, byte[] buffer, long offset, long size)
        {
            HttpFraming.ValidateSlice(buffer, offset, size);
            lock (SendLock)
            {
                if (!CanSendOn(owner) || BytesPending > 0 || BytesSending > 0) return 0;
                return SendAllOn(owner, buffer, (int)offset, (int)size);
            }
        }

        private int SendAllOn(Socket owner, byte[] buffer, int offset, int size) =>
            HttpFraming.SendAll(buffer, offset, size,
                (data, start, count) => CanSendOn(owner) ? Send(data, start, count) : 0,
                () => CanSendOn(owner) && Disconnect());

        /// <summary>
        /// Send the current HTTP request (asynchronous)
        /// </summary>
        /// <returns>'true' if the current HTTP request was successfully sent, 'false' if the session is not connected</returns>
        public bool SendRequestAsync()
        {
            return SendRequestAsync(Request);
        }

        /// <summary>
        /// Send the HTTP request (asynchronous)
        /// </summary>
        /// <param name="request">HTTP request</param>
        /// <returns>'true' if the current HTTP request was successfully sent, 'false' if the session is not connected</returns>
        public bool SendRequestAsync(HttpRequest request)
        {
            var owner = Socket;
            lock (SendLock)
            {
                var data = request.Cache;
                if (!CanSendOn(owner)) return false;
                if (data.Count == 0) return true;
                var pending = Track(request);
                bool accepted = false;
                try { return accepted = EnqueueOn(owner, data.Arrays, data.Offset, data.Count); }
                finally { if (!accepted) Untrack(pending); }
            }
        }

        /// <summary>
        /// Send the HTTP request body (asynchronous)
        /// </summary>
        /// <param name="body">HTTP request body</param>
        /// <returns>'true' if the HTTP request body was successfully sent, 'false' if the session is not connected</returns>
        public bool SendRequestBodyAsync(string body)
        {
            var owner = Socket;
            var data = System.Text.Encoding.UTF8.GetBytes(body ?? string.Empty);
            return EnqueueOn(owner, data, 0, data.Length);
        }

        /// <summary>
        /// Send the HTTP request body (asynchronous)
        /// </summary>
        /// <param name="buffer">HTTP request body buffer</param>
        /// <returns>'true' if the HTTP request body was successfully sent, 'false' if the session is not connected</returns>
        public bool SendRequestBodyAsync(byte[] buffer)
        {
            return SendAsync(buffer);
        }

        /// <summary>
        /// Send the HTTP request body (asynchronous)
        /// </summary>
        /// <param name="buffer">HTTP request body buffer</param>
        /// <param name="offset">HTTP request body buffer offset</param>
        /// <param name="size">HTTP request body size</param>
        /// <returns>'true' if the HTTP request body was successfully sent, 'false' if the session is not connected</returns>
        public bool SendRequestBodyAsync(byte[] buffer, int offset, int size)
        {
            HttpFraming.ValidateSlice(buffer, offset, size);
            return SendAsync(buffer, offset, size);
        }

        #endregion

        #region Session handlers

        private Socket responseSocket;
        private HttpResponse notifying;
        private readonly LinkedList<bool> pendingHeads = new LinkedList<bool>();

        private LinkedListNode<bool> Track(HttpRequest request)
        {
            lock (pendingHeads) return pendingHeads.AddLast(request.Method == "HEAD");
        }

        private void Untrack(LinkedListNode<bool> node)
        {
            lock (pendingHeads)
                if (node.List != null) pendingHeads.Remove(node);
        }
        private Socket closedByPeer;

        internal override void OnReceiveEof(bool asynchronous)
        {
            var socket = Socket;
            closedByPeer = socket;
            try
            {
                if (asynchronous) DisconnectAsync();
                else Disconnect();
            }
            finally { Interlocked.CompareExchange(ref closedByPeer, null, socket); }
        }

        /// <inheritdoc />
        protected override void OnReceived(byte[] buffer, int offset, int size)
        {
            var socket = Socket;
            if (responseSocket != socket)
            {
                // A new connection can deliver its first response inside a previous callback.
                if (notifying == Response || Response.Cache.Count != 0) Response = new HttpResponse();
                responseSocket = socket;
            }
            var response = Response;
            int end = offset + size;
            while (offset < end)
            {
                if (response.IsPendingHeader())
                {
                    bool head;
                    lock (pendingHeads) head = pendingHeads.First?.Value == true;
                    if (!response.ReceiveHeader(buffer, ref offset, end, head, ReceiveLimits))
                    {
                        if (response.IsErrorSet)
                        {
                            Notify(response, "Invalid HTTP response!");
                            if (Socket == socket) Disconnect();
                        }
                        return;
                    }
                    if (response.Status == 101 || response.Status >= 200)
                    {
                        lock (pendingHeads)
                            if (pendingHeads.Count > 0) pendingHeads.RemoveFirst();
                    }
                    OnReceivedResponseHeader(response);
                    if (!IsConnected || Socket != socket) return;
                }
                if (!response.ReceiveBody(buffer, ref offset, end))
                {
                    if (response.IsErrorSet)
                    {
                        Notify(response, "Invalid or oversized HTTP response body.");
                        if (Socket == socket) Disconnect();
                    }
                    return;
                }
                Notify(response, null);
                if (!IsConnected || Socket != socket) return;
            }
        }

        private void Notify(HttpResponse response, string error)
        {
            notifying = response;
            try
            {
                if (error == null) OnReceivedResponse(response);
                else OnReceivedResponseError(response, error);
            }
            finally
            {
                response.Clear();
                Interlocked.CompareExchange(ref notifying, null, response);
            }
        }

        /// <inheritdoc />
        protected override void OnDisconnected()
        {
            lock (pendingHeads) pendingHeads.Clear();
            var response = Response;
            if (response == notifying || responseSocket != Socket || response.Cache.Count == 0) return;
            if (closedByPeer == Socket && response.FinishAtEof())
            {
                Notify(response, null);
                return;
            }
            response.MarkIncomplete();
            Notify(response, "Incomplete HTTP response.");
        }

        /// <summary>
        /// Handle HTTP response header received notification
        /// </summary>
        /// <remarks>Notification is called when HTTP response header was received from the server.</remarks>
        /// <param name="response">HTTP request</param>
        protected virtual void OnReceivedResponseHeader(HttpResponse response) { }

        /// <summary>
        /// Handle HTTP response received notification
        /// </summary>
        /// <remarks>Notification is called when HTTP response was received from the server.</remarks>
        /// <param name="response">HTTP response</param>
        protected virtual void OnReceivedResponse(HttpResponse response) { }

        /// <summary>
        /// Handle HTTP response error notification
        /// </summary>
        /// <remarks>Notification is called when HTTP response error was received from the server.</remarks>
        /// <param name="response">HTTP response</param>
        /// <param name="error">HTTP response error</param>
        protected virtual void OnReceivedResponseError(HttpResponse response, string error) { }

        #endregion
    }
}
