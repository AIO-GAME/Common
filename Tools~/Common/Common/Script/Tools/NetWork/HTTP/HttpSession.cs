namespace AIO.Net
{
    /// <summary>
    /// HTTP session is used to receive/send HTTP requests/responses from the connected HTTP client.
    /// </summary>
    /// <remarks>Thread-safe.</remarks>
    public class HttpSession : TcpSession
    {
        /// <inheritdoc />
        public HttpSession(HttpServer server) : base(server)
        {
            Cache    = server.Cache;
            Request  = new HttpRequest();
            Response = new HttpResponse();
        }

        /// <summary>
        /// Get the static content cache
        /// </summary>
        public FileCache Cache { get; }

        /// <summary>
        /// Get the HTTP request
        /// </summary>
        protected HttpRequest Request { get; }

        /// <summary>
        /// Get the HTTP response
        /// </summary>
        public HttpResponse Response { get; }

        private void OnReceivedRequestInternal(HttpRequest request)
        {
            // Try to get the cached response
            if (request.Method == "GET")
            {
                var index = request.Url.IndexOf('?');
                var response = Cache.GetRegisteredFile(index < 0 ? request.Url : request.Url.Substring(0, index));
                if (response.Item1)
                {
                    // Process the request with the cached response
                    OnReceivedCachedRequest(request, response.Item2);
                    return;
                }
            }

            // Process the request
            OnReceivedRequest(request);
        }

        #region Send response / Send response body

        /// <summary>
        /// Send the current HTTP response (synchronous)
        /// </summary>
        /// <returns>Size of sent data</returns>
        public long SendResponse()
        {
            return SendResponse(Response);
        }

        /// <summary>
        /// Send the HTTP response (synchronous)
        /// </summary>
        /// <param name="response">HTTP response</param>
        /// <returns>Size of sent data</returns>
        public long SendResponse(HttpResponse response)
        {
            var cache = response.Cache;
            var bytes = new byte[cache.Count];
            System.Array.Copy(cache.Arrays, cache.Offset, bytes, 0, bytes.Length);
            return SendResponseBody(bytes);
        }

        /// <summary>
        /// Send the HTTP response body (synchronous)
        /// </summary>
        /// <param name="body">HTTP response body</param>
        /// <returns>Size of sent data</returns>
        public long SendResponseBody(string body)
        {
            return SendResponseBody(System.Text.Encoding.UTF8.GetBytes(body ?? string.Empty));
        }

        /// <summary>
        /// Send the HTTP response body (synchronous)
        /// </summary>
        /// <param name="buffer">HTTP response body buffer</param>
        /// <returns>Size of sent data</returns>
        public long SendResponseBody(byte[] buffer)
        {
            return buffer == null ? 0 : SendResponseBody(buffer, 0, buffer.Length);
        }

        /// <summary>
        /// Send the HTTP response body (synchronous)
        /// </summary>
        /// <param name="buffer">HTTP response body buffer</param>
        /// <param name="offset">HTTP response body buffer offset</param>
        /// <param name="size">HTTP response body size</param>
        /// <returns>Size of sent data</returns>
        public long SendResponseBody(byte[] buffer, int offset, int size)
        {
            HttpFraming.ValidateSlice(buffer, offset, size);
            lock (SendLock)
            {
                if (!IsConnected || BytesPending > 0 || BytesSending > 0) return 0;
                return HttpFraming.SendAll(buffer, offset, size, SendSlice, Disconnect);
            }
        }

        private long SendSlice(byte[] buffer, int offset, int size)
        {
            if (offset == 0 && size == buffer.Length) return Send(buffer);
            return this.Send(buffer, offset, size);
        }

        /// <summary>
        /// Send the current HTTP response (asynchronous)
        /// </summary>
        /// <returns>'true' if the current HTTP response was successfully sent, 'false' if the session is not connected</returns>
        public bool SendResponseAsync()
        {
            return SendResponseAsync(Response);
        }

        /// <summary>
        /// Send the HTTP response (asynchronous)
        /// </summary>
        /// <param name="response">HTTP response</param>
        /// <returns>'true' if the current HTTP response was successfully sent, 'false' if the session is not connected</returns>
        public bool SendResponseAsync(HttpResponse response)
        {
            return this.SendAsync(response.Cache.Arrays, response.Cache.Offset, response.Cache.Count);
        }

        /// <summary>
        /// Send the HTTP response body (asynchronous)
        /// </summary>
        /// <param name="body">HTTP response body</param>
        /// <returns>'true' if the HTTP response body was successfully sent, 'false' if the session is not connected</returns>
        public bool SendResponseBodyAsync(string body)
        {
            return SendResponseBodyAsync(System.Text.Encoding.UTF8.GetBytes(body ?? string.Empty));
        }

        /// <summary>
        /// Send the HTTP response body (asynchronous)
        /// </summary>
        /// <param name="buffer">HTTP response body buffer</param>
        /// <returns>'true' if the HTTP response body was successfully sent, 'false' if the session is not connected</returns>
        public bool SendResponseBodyAsync(byte[] buffer)
        {
            return SendAsync(buffer);
        }

        /// <summary>
        /// Send the HTTP response body (asynchronous)
        /// </summary>
        /// <param name="buffer">HTTP response body buffer</param>
        /// <param name="offset">HTTP response body buffer offset</param>
        /// <param name="size">HTTP response body size</param>
        /// <returns>'true' if the HTTP response body was successfully sent, 'false' if the session is not connected</returns>
        public bool SendResponseBodyAsync(byte[] buffer, int offset, int size)
        {
            HttpFraming.ValidateSlice(buffer, offset, size);
            return this.SendAsync(buffer, offset, size);
        }

        #endregion

        #region Session handlers

        private bool notifying;

        internal override void OnReceiveEof() => Disconnect();

        /// <inheritdoc />
        protected override void OnReceived(byte[] buffer, int offset, int size)
        {
            int end = offset + size;
            while (offset < end)
            {
                if (Request.IsPendingHeader())
                {
                    if (!Request.ReceiveHeader(buffer, ref offset, end, ((HttpServer)Server).ReceiveLimits))
                    {
                        if (Request.IsErrorSet)
                        {
                            Notify("Invalid HTTP request!");
                            Disconnect();
                        }
                        return;
                    }
                    OnReceivedRequestHeader(Request);
                    if (!IsConnected) return;
                }
                if (!Request.ReceiveBody(buffer, ref offset, end))
                {
                    if (Request.IsErrorSet)
                    {
                        Notify("Invalid or oversized HTTP request body.");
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
                if (error == null) OnReceivedRequestInternal(Request);
                else OnReceivedRequestError(Request, error);
            }
            finally
            {
                Request.Clear();
                notifying = false;
            }
        }

        /// <inheritdoc />
        protected override void OnDisconnected()
        {
            if (notifying || Request.Cache.Count == 0) return;
            Request.MarkIncomplete();
            Notify("Incomplete HTTP request.");
        }

        /// <summary>
        /// Handle HTTP request header received notification
        /// </summary>
        /// <remarks>Notification is called when HTTP request header was received from the client.</remarks>
        /// <param name="request">HTTP request</param>
        protected virtual void OnReceivedRequestHeader(HttpRequest request) { }

        /// <summary>
        /// Handle HTTP request received notification
        /// </summary>
        /// <remarks>Notification is called when HTTP request was received from the client.</remarks>
        /// <param name="request">HTTP request</param>
        protected virtual void OnReceivedRequest(HttpRequest request) { }

        /// <summary>
        /// Handle HTTP cached request received notification
        /// </summary>
        /// <remarks>
        /// Notification is called when HTTP request was received
        /// from the client and the corresponding cached content
        /// was found.
        ///
        /// Default behavior is just send cached response content
        /// to the client.
        /// </remarks>
        /// <param name="request">HTTP request</param>
        /// <param name="content">Cached response content</param>
        protected virtual void OnReceivedCachedRequest(HttpRequest request, byte[] content)
        {
            SendAsync(content);
        }

        /// <summary>
        /// Handle HTTP request error notification
        /// </summary>
        /// <remarks>Notification is called when HTTP request error was received from the client.</remarks>
        /// <param name="request">HTTP request</param>
        /// <param name="error">HTTP request error</param>
        protected virtual void OnReceivedRequestError(HttpRequest request, string error) { }

        #endregion
    }
}
