#region

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

#endregion

namespace AIO.Net
{
    /// <summary>
    /// HTTP request is used to create or process parameters of HTTP protocol request(method, URL, headers, etc).
    /// </summary>
    /// <remarks>Not thread-safe.</remarks>
    public class HttpRequest
    {
        // HTTP request cookies
        private readonly List<(string, string)> _cookies = new List<(string, string)>();

        // HTTP request method

        // HTTP request URL

        // HTTP request protocol

        // HTTP request headers
        private readonly List<(string, string)> _headers = new List<(string, string)>();

        // HTTP request body
        private int  _bodyIndex;
        private int  _bodyLength;
        private HttpChunkReader chunks;
        private HttpReceiveLimits receiveLimits;
        private int  _bodySize;

        /// <summary>
        /// Initialize an empty HTTP request
        /// </summary>
        public HttpRequest()
        {
            Clear();
        }

        /// <summary>
        /// Initialize a new HTTP request with a given method, URL and protocol
        /// </summary>
        /// <param name="method">HTTP method</param>
        /// <param name="url">Requested URL</param>
        /// <param name="protocol">Protocol version (default is "HTTP/1.1")</param>
        public HttpRequest(string method, string url, string protocol = "HTTP/1.1")
        {
            SetBegin(method, url, protocol);
        }

        /// <summary>
        /// Is the HTTP request empty?
        /// </summary>
        public bool IsEmpty => Cache.Count > 0;

        /// <summary>
        /// Is the HTTP request error flag set?
        /// </summary>
        public bool IsErrorSet { get; private set; }

        /// <summary>
        /// Get the HTTP request method
        /// </summary>
        public string Method { get; private set; }

        /// <summary>
        /// Get the HTTP request URL
        /// </summary>
        public string Url { get; private set; }

        /// <summary>
        /// Get the HTTP request protocol version
        /// </summary>
        public string Protocol { get; private set; }

        /// <summary>
        /// Get the HTTP request headers count
        /// </summary>
        public long Headers => _headers.Count;

        /// <summary>
        /// Get the HTTP request cookies count
        /// </summary>
        public long Cookies => _cookies.Count;

        /// <summary>
        /// Get the HTTP request body as string
        /// </summary>
        public string Body => chunks == null ? Cache.ExtractString(_bodyIndex, _bodySize) : Encoding.UTF8.GetString(BodyBytes);

        /// <summary>
        /// Get the HTTP request body as byte array
        /// </summary>
        public byte[] BodyBytes
        {
            get
            {
                if (chunks != null) return chunks.GetBody(Cache, _bodyIndex);
                var bodyBytes = new byte[_bodySize];
                Array.Copy(Cache.Arrays, _bodyIndex, bodyBytes, 0, _bodySize);
                return bodyBytes;
            }
        }

        /// <summary>
        /// Get the HTTP request body length
        /// </summary>
        public long BodyLength => _bodyLength;

        /// <summary>
        /// Get the HTTP request cache content
        /// </summary>
        internal NetBuffer Cache { get; } = new NetBuffer();

        /// <summary>
        /// Get the HTTP request header by index
        /// </summary>
        public (string, string) Header(int i)
        {
            Debug.Assert(i < _headers.Count, "Index out of bounds!");
            return i >= _headers.Count ? ("", "") : _headers[i];
        }

        /// <summary>
        /// Get the HTTP request cookie by index
        /// </summary>
        public (string, string) Cookie(int i)
        {
            Debug.Assert(i < _cookies.Count, "Index out of bounds!");
            return i >= _cookies.Count ? ("", "") : _cookies[i];
        }

        /// <summary>
        /// Get string from the current HTTP request
        /// </summary>
        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Request method: {Method}");
            sb.AppendLine($"Request URL: {Url}");
            sb.AppendLine($"Request protocol: {Protocol}");
            sb.AppendLine($"Request headers: {Headers}");
            for (var i = 0; i < Headers; i++)
            {
                var header = Header(i);
                sb.AppendLine($"{header.Item1} : {header.Item2}");
            }

            sb.AppendLine($"Request body: {BodyLength}");
            sb.AppendLine(Body);
            return sb.ToString();
        }

        /// <summary>
        /// Clear the HTTP request cache
        /// </summary>
        public HttpRequest Clear()
        {
            IsErrorSet = false;
            Method     = "";
            Url        = "";
            Protocol   = "";
            _headers.Clear();
            _cookies.Clear();
            _bodyIndex          = 0;
            _bodySize           = 0;
            _bodyLength         = 0;
            chunks = null;

            Cache.Clear(receiveLimits?.MaxRetainedBufferBytes ?? int.MaxValue);
            receiveLimits = null;
            return this;
        }

        /// <summary>
        /// Set the HTTP request begin with a given method, URL and protocol
        /// </summary>
        /// <param name="method">HTTP method</param>
        /// <param name="url">Requested URL</param>
        /// <param name="protocol">Protocol version (default is "HTTP/1.1")</param>
        public HttpRequest SetBegin(string method, string url, string protocol = "HTTP/1.1")
        {
            // Clear the HTTP request cache
            Clear();

            // Append the HTTP request method
            Cache.Write(method);
            Method = method;

            Cache.Write(" ");

            // Append the HTTP request URL
            Cache.Write(url);
            Url = url;

            Cache.Write(" ");

            // Append the HTTP request protocol version
            Cache.Write(protocol);
            Protocol = protocol;

            Cache.Write("\r\n");
            return this;
        }

        /// <summary>
        /// Set the HTTP request header
        /// </summary>
        /// <param name="key">Header key</param>
        /// <param name="value">Header value</param>
        public HttpRequest SetHeader(string key, string value)
        {
            // Append the HTTP request header's key
            Cache.Write(key);

            Cache.Write(": ");

            // Append the HTTP request header's value
            Cache.Write(value);

            Cache.Write("\r\n");

            // Add the header to the corresponding collection
            _headers.Add((key, value));
            return this;
        }

        /// <summary>
        /// Set the HTTP request cookie
        /// </summary>
        /// <param name="name">Cookie name</param>
        /// <param name="value">Cookie value</param>
        public HttpRequest SetCookie(string name, string value)
        {
            var key = "Cookie";
            var cookie = name + "=" + value;

            // Append the HTTP request header's key
            Cache.Write(key);

            Cache.Write(": ");

            // Append Cookie
            Cache.Write(cookie);

            Cache.Write("\r\n");

            // Add the header to the corresponding collection
            _headers.Add((key, cookie));
            // Add the cookie to the corresponding collection
            _cookies.Add((name, value));
            return this;
        }

        /// <summary>
        /// Add the HTTP request cookie
        /// </summary>
        /// <param name="name">Cookie name</param>
        /// <param name="value">Cookie value</param>
        public HttpRequest AddCookie(string name, string value)
        {
            // Append Cookie
            Cache.Write("; ");
            Cache.Write(name);
            Cache.Write("=");
            Cache.Write(value);

            // Add the cookie to the corresponding collection
            _cookies.Add((name, value));
            return this;
        }

        /// <summary>
        /// Set the HTTP request body
        /// </summary>
        /// <param name="body">Body string content as a span of characters</param>
        public HttpRequest SetBody(ICollection<char> body)
        {
            var length = body is null ? 0 : Encoding.UTF8.GetByteCount(body.ToArray());

            // Append content length header
            SetHeader("Content-Length", length.ToString());

            Cache.Write("\r\n");

            var index = Cache.Count;

            // Append the HTTP request body
            Cache.Write(body);
            _bodyIndex          = index;
            _bodySize           = length;
            _bodyLength         = length;
            return this;
        }

        /// <summary>
        /// Set the HTTP request body
        /// </summary>
        /// <remarks>Body string content as a span of characters</remarks>
        public HttpRequest SetBody()
        {
            var length = 0;

            // Append content length header
            SetHeader("Content-Length", length.ToString());

            Cache.Write("\r\n");

            var index = Cache.Count;

            // Append the HTTP request body
            _bodyIndex          = index;
            _bodySize           = length;
            _bodyLength         = length;
            return this;
        }

        /// <summary>
        /// Set the HTTP request body
        /// </summary>
        /// <param name="body">Body binary content as a span of bytes</param>
        public HttpRequest SetBody(ICollection<byte> body)
        {
            // Append content length header
            SetHeader("Content-Length", body.Count.ToString());

            Cache.Write("\r\n");

            var index = Cache.Count;

            // Append the HTTP request body
            Cache.Write(body);
            _bodyIndex          = index;
            _bodySize           = body.Count;
            _bodyLength         = body.Count;
            return this;
        }

        /// <summary>
        /// Set the HTTP request body length
        /// </summary>
        /// <param name="length">Body length</param>
        public HttpRequest SetBodyLength(int length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            // Append content length header
            SetHeader("Content-Length", length.ToString());

            Cache.Write("\r\n");

            var index = Cache.Count;

            // Clear the HTTP request body
            _bodyIndex          = index;
            _bodySize           = 0;
            _bodyLength         = length;
            return this;
        }

        /// <summary>
        /// Make HEAD request
        /// </summary>
        /// <param name="url">URL to request</param>
        public HttpRequest MakeHeadRequest(string url)
        {
            Clear();
            SetBegin("HEAD", url);
            SetBody();
            return this;
        }

        /// <summary>
        /// Make GET request
        /// </summary>
        /// <param name="url">URL to request</param>
        public HttpRequest MakeGetRequest(string url)
        {
            Clear();
            SetBegin("GET", url);
            SetBody();
            return this;
        }

        /// <summary>
        /// Make POST request
        /// </summary>
        /// <param name="url">URL to request</param>
        /// <param name="content">String content</param>
        /// <param name="contentType">Content type (default is "text/plain; charset=UTF-8")</param>
        public HttpRequest
            MakePostRequest(string url, string content, string contentType = "text/plain; charset=UTF-8")
        {
            return MakePostRequest(url, content.ToCharArray(), contentType);
        }

        /// <summary>
        /// Make POST request
        /// </summary>
        /// <param name="url">URL to request</param>
        /// <param name="content">String content as a span of characters</param>
        /// <param name="contentType">Content type (default is "text/plain; charset=UTF-8")</param>
        public HttpRequest MakePostRequest(string url, ICollection<char> content,
                                           string contentType = "text/plain; charset=UTF-8")
        {
            Clear();
            SetBegin("POST", url);
            if (!string.IsNullOrEmpty(contentType))
                SetHeader("Content-Type", contentType);
            SetBody(content);
            return this;
        }

        /// <summary>
        /// Make POST request
        /// </summary>
        /// <param name="url">URL to request</param>
        /// <param name="content">Binary content as a span of bytes</param>
        /// <param name="contentType">Content type (default is "")</param>
        public HttpRequest MakePostRequest(string url, ICollection<byte> content, string contentType = "")
        {
            Clear();
            SetBegin("POST", url);
            if (!string.IsNullOrEmpty(contentType))
                SetHeader("Content-Type", contentType);
            SetBody(content);
            return this;
        }

        /// <summary>
        /// Make PUT request
        /// </summary>
        /// <param name="url">URL to request</param>
        /// <param name="content">String content</param>
        /// <param name="contentType">Content type (default is "text/plain; charset=UTF-8")</param>
        public HttpRequest
            MakePutRequest(string url, string content, string contentType = "text/plain; charset=UTF-8")
        {
            return MakePutRequest(url, content.ToCharArray(), contentType);
        }

        /// <summary>
        /// Make PUT request
        /// </summary>
        /// <param name="url">URL to request</param>
        /// <param name="content">String content as a span of characters</param>
        /// <param name="contentType">Content type (default is "text/plain; charset=UTF-8")</param>
        public HttpRequest MakePutRequest(string url, ICollection<char> content,
                                          string contentType = "text/plain; charset=UTF-8")
        {
            Clear();
            SetBegin("PUT", url);
            if (!string.IsNullOrEmpty(contentType))
                SetHeader("Content-Type", contentType);
            SetBody(content);
            return this;
        }

        /// <summary>
        /// Make PUT request
        /// </summary>
        /// <param name="url">URL to request</param>
        /// <param name="content">Binary content as a span of bytes</param>
        /// <param name="contentType">Content type (default is "")</param>
        public HttpRequest MakePutRequest(string url, ICollection<byte> content, string contentType = "")
        {
            Clear();
            SetBegin("PUT", url);
            if (!string.IsNullOrEmpty(contentType))
                SetHeader("Content-Type", contentType);
            SetBody(content);
            return this;
        }

        /// <summary>
        /// Make DELETE request
        /// </summary>
        /// <param name="url">URL to request</param>
        public HttpRequest MakeDeleteRequest(string url)
        {
            Clear();
            SetBegin("DELETE", url);
            SetBody();
            return this;
        }

        /// <summary>
        /// Make OPTIONS request
        /// </summary>
        /// <param name="url">URL to request</param>
        public HttpRequest MakeOptionsRequest(string url)
        {
            Clear();
            SetBegin("OPTIONS", url);
            SetBody();
            return this;
        }

        /// <summary>
        /// Make TRACE request
        /// </summary>
        /// <param name="url">URL to request</param>
        public HttpRequest MakeTraceRequest(string url)
        {
            Clear();
            SetBegin("TRACE", url);
            SetBody();
            return this;
        }

        // Is pending parts of HTTP request
        internal bool IsPendingHeader()
        {
            return !IsErrorSet && _bodyIndex == 0;
        }

        internal bool ReceiveHeader(byte[] buffer, ref int offset, int end, HttpReceiveLimits limits)
        {
            if (Cache.Count == 0) receiveLimits = limits;
            if (!HttpFraming.ReadHeader(Cache, buffer, ref offset, end, receiveLimits.MaxHeaderBytes))
            {
                IsErrorSet = Cache.Count == receiveLimits.MaxHeaderBytes;
                return false;
            }
            int i = Cache.Count - 4;
            long? declaredLength = null;
            var index = 0;

            // Set the error flag for a while...
            IsErrorSet = true;

            // Parse method
            var methodIndex = index;
            var methodSize = 0;
            while (Cache[index] != ' ')
            {
                methodSize++;
                index++;
                if (index >= Cache.Count)
                    return false;
            }

            index++;
            if (index >= Cache.Count)
                return false;
            Method = Cache.ExtractString(methodIndex, methodSize);

            // Parse URL
            var urlIndex = index;
            var urlSize = 0;
            while (Cache[index] != ' ')
            {
                urlSize++;
                index++;
                if (index >= Cache.Count)
                    return false;
            }

            index++;
            if (index >= Cache.Count)
                return false;
            Url = Cache.ExtractString(urlIndex, urlSize);

            // Parse protocol version
            var protocolIndex = index;
            var protocolSize = 0;
            while (Cache[index] != '\r')
            {
                protocolSize++;
                index++;
                if (index >= Cache.Count)
                    return false;
            }

            index++;
            if (index >= Cache.Count || Cache[index] != '\n')
                return false;
            index++;
            if (index >= Cache.Count)
                return false;
            Protocol = Cache.ExtractString(protocolIndex, protocolSize);

            // Parse headers
            while (index < Cache.Count && index < i)
            {
                if (!HttpFraming.ReadField(Cache, ref index, out var headerName, out var headerValueIndex, out var headerValueSize))
                    return false;
                var headerValue = Cache.ExtractString(headerValueIndex, headerValueSize);
                _headers.Add((headerName, headerValue));

                if (headerName.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) &&
                    !HttpFraming.ReadLength(headerValue, ref declaredLength))
                    return false;
                if (headerName.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
                {
                    if (chunks != null || !headerValue.TrimEnd(' ', '\t').Equals("chunked", StringComparison.OrdinalIgnoreCase))
                        return false;
                    chunks = new HttpChunkReader(receiveLimits.MaxBodyBytes);
                }

                // Try to find Cookies
                if (string.Compare(headerName, "Cookie", StringComparison.OrdinalIgnoreCase) == 0)
                {
                    var name = true;
                    var token = false;
                    var current = headerValueIndex;
                    var nameIndex = index;
                    var nameSize = 0;
                    var cookieIndex = index;
                    var cookieSize = 0;
                    for (var j = headerValueIndex; j < headerValueIndex + headerValueSize; j++)
                    {
                        if (Cache[j] == ' ')
                        {
                            if (token)
                            {
                                if (name)
                                {
                                    nameIndex = current;
                                    nameSize  = j - current;
                                }
                                else
                                {
                                    cookieIndex = current;
                                    cookieSize  = j - current;
                                }
                            }

                            token = false;
                            continue;
                        }

                        if (Cache[j] == '=')
                        {
                            if (token)
                            {
                                if (name)
                                {
                                    nameIndex = current;
                                    nameSize  = j - current;
                                }
                                else
                                {
                                    cookieIndex = current;
                                    cookieSize  = j - current;
                                }
                            }

                            token = false;
                            name  = false;
                            continue;
                        }

                        if (Cache[j] == ';')
                        {
                            if (token)
                            {
                                if (name)
                                {
                                    nameIndex = current;
                                    nameSize  = j - current;
                                }
                                else
                                {
                                    cookieIndex = current;
                                    cookieSize  = j - current;
                                }

                                // Validate the cookie
                                if (nameSize > 0 && cookieSize > 0)
                                {
                                    // Add the cookie to the corresponding collection
                                    _cookies.Add((Cache.ExtractString(nameIndex, nameSize),
                                                  Cache.ExtractString(cookieIndex, cookieSize)));

                                    // Resset the current cookie values
                                    nameIndex   = j;
                                    nameSize    = 0;
                                    cookieIndex = j;
                                    cookieSize  = 0;
                                }
                            }

                            token = false;
                            name  = true;
                            continue;
                        }

                        if (!token)
                        {
                            current = j;
                            token   = true;
                        }
                    }

                    // Process the last cookie
                    if (token)
                    {
                        if (name)
                        {
                            nameIndex = current;
                            nameSize  = headerValueIndex + headerValueSize - current;
                        }
                        else
                        {
                            cookieIndex = current;
                            cookieSize  = headerValueIndex + headerValueSize - current;
                        }

                        // Validate the cookie
                        if (nameSize > 0 && cookieSize > 0)
                            // Add the cookie to the corresponding collection
                            _cookies.Add((Cache.ExtractString(nameIndex, nameSize),
                                          Cache.ExtractString(cookieIndex, cookieSize)));
                    }
                }
            }

            // Reset the error flag
            if (declaredLength > receiveLimits.MaxBodyBytes) return false;
            if (chunks != null && declaredLength.HasValue) return false;
            _bodyLength = (int)declaredLength.GetValueOrDefault();
            IsErrorSet = false;

            _bodyIndex = Cache.Count;
            return true;
        }

        internal bool ReceiveBody(byte[] buffer, ref int offset, int end)
        {
            if (chunks != null)
            {
                bool complete = chunks.Read(Cache, buffer, ref offset, end);
                IsErrorSet = chunks.Invalid;
                _bodySize = _bodyLength = chunks.Count;
                return complete;
            }
            int count = Math.Min(end - offset, _bodyLength - _bodySize);
            Cache.Write(buffer, offset, count);
            offset += count;
            _bodySize += count;
            return _bodySize == _bodyLength;
        }

        internal void MarkIncomplete() => IsErrorSet = true;
    }
}
