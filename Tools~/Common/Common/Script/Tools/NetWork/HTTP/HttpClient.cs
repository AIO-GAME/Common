#region

using System.Net;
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
            lock (SendLock)
            {
                var data = request.Cache;
                int length = data.Count;
                int start = data.Offset;
                byte[] buffer = data.Arrays;
                // A direct socket write cannot pass already queued HTTP bytes.
                if (!IsConnected || length == 0 || BytesPending > 0 || BytesSending > 0) return 0;
                var pending = Track(request);
                int sent = 0;
                try
                {
                    return sent = HttpFraming.SendAll(buffer, start, length, Send, Disconnect);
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
            return SendRequestBody(System.Text.Encoding.UTF8.GetBytes(body ?? string.Empty));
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
            HttpFraming.ValidateSlice(buffer, offset, size);
            lock (SendLock)
            {
                if (!IsConnected || BytesPending > 0 || BytesSending > 0) return 0;
                return HttpFraming.SendAll(buffer, (int)offset, (int)size, Send, Disconnect);
            }
        }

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
            lock (SendLock)
            {
                var data = request.Cache;
                if (!IsConnected || data.Count == 0) return IsConnected;
                var pending = Track(request);
                bool accepted = false;
                try { return accepted = SendAsync(data.Arrays, data.Offset, data.Count); }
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
            return SendRequestBodyAsync(System.Text.Encoding.UTF8.GetBytes(body ?? string.Empty));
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

        private bool notifying;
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
        private bool peerClosed;

        internal override void OnReceiveEof(bool asynchronous)
        {
            peerClosed = true;
            try
            {
                if (asynchronous) DisconnectAsync();
                else Disconnect();
            }
            finally { peerClosed = false; }
        }

        /// <inheritdoc />
        protected override void OnReceived(byte[] buffer, int offset, int size)
        {
            int end = offset + size;
            while (offset < end)
            {
                if (Response.IsPendingHeader())
                {
                    bool head;
                    lock (pendingHeads) head = pendingHeads.First?.Value == true;
                    if (!Response.ReceiveHeader(buffer, ref offset, end, head, ReceiveLimits))
                    {
                        if (Response.IsErrorSet)
                        {
                            Notify("Invalid HTTP response!");
                            Disconnect();
                        }
                        return;
                    }
                    if (Response.Status == 101 || Response.Status >= 200)
                    {
                        lock (pendingHeads)
                            if (pendingHeads.Count > 0) pendingHeads.RemoveFirst();
                    }
                    OnReceivedResponseHeader(Response);
                    if (!IsConnected) return;
                }
                if (!Response.ReceiveBody(buffer, ref offset, end))
                {
                    if (Response.IsErrorSet)
                    {
                        Notify("Invalid or oversized HTTP response body.");
                        Disconnect();
                    }
                    return;
                }
                Notify(null);
                if (!IsConnected) return;
            }
        }

        private void Notify(string error)
        {
            notifying = true;
            try
            {
                if (error == null) OnReceivedResponse(Response);
                else OnReceivedResponseError(Response, error);
            }
            finally
            {
                Response.Clear();
                notifying = false;
            }
        }

        /// <inheritdoc />
        protected override void OnDisconnected()
        {
            lock (pendingHeads) pendingHeads.Clear();
            if (notifying || Response.Cache.Count == 0) return;
            if (peerClosed && Response.FinishAtEof())
            {
                Notify(null);
                return;
            }
            Response.MarkIncomplete();
            Notify("Incomplete HTTP response.");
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
