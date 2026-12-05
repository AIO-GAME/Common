using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using AIO.Net;
using NUnit.Framework;

namespace ALL.Test
{
    public class HttpFramingTests
    {
        private sealed class Server : HttpServer
        {
            internal readonly ConcurrentQueue<string> Requests = new ConcurrentQueue<string>();
            internal readonly ConcurrentQueue<bool> Errors = new ConcurrentQueue<bool>();
            internal int ReceiveLimit;
            internal int FirstReadCapacity;
            internal int LastReadCapacity;
            internal int MaxWrite = int.MaxValue;
            internal volatile HttpSession LastConnectedSession;
            internal Server() : base(IPAddress.Loopback, 0) { }
            protected override TcpSession CreateSession() => new Session(this);

            private sealed class Session : HttpSession
            {
                private readonly Server server;
                internal Session(Server server) : base(server)
                {
                    this.server = server;
                    OptionReceiveBufferLimit = server.ReceiveLimit;
                }

                protected override void OnReceived(byte[] buffer, int offset, int size)
                {
                    Interlocked.CompareExchange(ref server.FirstReadCapacity, buffer.Length, 0);
                    Volatile.Write(ref server.LastReadCapacity, buffer.Length);
                    base.OnReceived(buffer, offset, size);
                }

                protected override void OnConnected()
                {
                    base.OnConnected();
                    server.LastConnectedSession = this;
                }

                public override int Send(byte[] buffer)
                {
                    if (buffer.Length <= server.MaxWrite) return base.Send(buffer);
                    var part = new byte[server.MaxWrite];
                    Array.Copy(buffer, part, part.Length);
                    return base.Send(part);
                }

                protected override void OnReceivedRequest(HttpRequest request)
                {
                    server.Requests.Enqueue(request.Url + request.Body);
                    Response.SetBegin(200);
                    if (request.Url.StartsWith("/parts/", StringComparison.Ordinal))
                    {
                        const string body = "A中😀";
                        Response.SetBodyLength(Encoding.UTF8.GetByteCount(body));
                        if (request.Url == "/parts/async")
                        {
                            SendResponseAsync();
                            SendResponseBodyAsync("");
                            SendResponseBodyAsync(body);
                        }
                        else
                        {
                            SendResponse();
                            SendResponseBody((string)null);
                            SendResponseBody(body);
                        }
                        return;
                    }
                    if (request.Url == "/chars") Response.SetBody(new List<char>("中😀A"));
                    else if (request.Url == "/text") Response.SetBody("A😀中");
                    else Response.SetBody("");
                    SendResponseAsync();
                }

                protected override void OnReceivedRequestError(HttpRequest request, string error) =>
                    server.Errors.Enqueue(request.IsErrorSet);
            }
        }

        [TestCase(false, 32)]
        [TestCase(true, 32)]
        [TestCase(false, 256)]
        [TestCase(true, 256)]
        public void PipelinedMessagesContinueAtTcpReceiveLimit(bool asyncConnect, int initialSize)
        {
            const int limit = 47, messages = 20;
            using (var server = new Server { ReceiveLimit = limit })
            {
                server.Option.ReceiveBufferSize = initialSize;
                Assert.IsTrue(server.Start());
                using (var client = new Client((IPEndPoint)server.Endpoint))
                {
                    client.Option.ReceiveBufferLimit = limit;
                    client.Option.ReceiveBufferSize = initialSize;
                    client.Option.SendBufferSize = 512;
                    Assert.IsTrue(asyncConnect ? client.ConnectAsync() : client.Connect());
                    Assert.IsTrue(SpinWait.SpinUntil(() => client.IsConnected, 3000));
                    if (!asyncConnect) client.ReceiveAsync();

                    var pipeline = new StringBuilder();
                    var expected = new List<string>();
                    for (int i = 0; i < messages; i++)
                    {
                        bool text = i % 2 == 0;
                        pipeline.Append("GET ").Append(text ? "/text" : "/chars").Append(" HTTP/1.1\r\nX-Pad: ")
                            .Append('a', 128).Append("\r\n\r\n");
                        expected.Add(text ? "A😀中" : "中😀A");
                    }
                    var bytes = Encoding.ASCII.GetBytes(pipeline.ToString());
                    Assert.AreEqual(bytes.Length, client.SendRequestBody(bytes, 0, bytes.Length));
                    Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref client.Completed) == messages, 5000));
                    CollectionAssert.AreEqual(expected, client.Bodies);
                    Assert.AreEqual(messages, server.Requests.Count);
                    Assert.AreEqual(Math.Min(initialSize, limit), client.FirstReadCapacity);
                    Assert.AreEqual(Math.Min(initialSize, limit), server.FirstReadCapacity);
                    Assert.AreEqual(limit, client.LastReadCapacity);
                    Assert.AreEqual(limit, server.LastReadCapacity);
                    Assert.IsTrue(SpinWait.SpinUntil(() => server.LastConnectedSession != null, 3000));
                    Assert.IsTrue(client.IsConnected && server.LastConnectedSession.IsConnected);
                }
            }
        }

        [Test]
        public void QueuedSlicesKeepTheirOrderAndAllowImmediateSourceReuse()
        {
            using (var server = new Server())
            using (var peer = new System.Net.Sockets.TcpClient())
            {
                Assert.IsTrue(server.Start());
                peer.Connect((IPEndPoint)server.Endpoint);
                peer.ReceiveTimeout = 3000;
                Assert.IsTrue(SpinWait.SpinUntil(() => server.LastConnectedSession != null, 3000));
                var session = server.LastConnectedSession;
                const int size = 4096, chunks = 16;
                var source = new byte[size + 2];
                var expected = new byte[size * chunks];
                for (int chunk = 0; chunk < chunks; chunk++)
                {
                    for (int i = 1; i <= size; i++) source[i] = (byte)(i + chunk);
                    Array.Copy(source, 1, expected, chunk * size, size);
                    Assert.IsTrue(session.SendResponseBodyAsync(source, 1, size));
                    Array.Clear(source, 0, source.Length);
                }

                var received = new byte[expected.Length];
                var stream = peer.GetStream();
                int offset = 0;
                while (offset < received.Length)
                {
                    int read = stream.Read(received, offset, received.Length - offset);
                    Assert.Greater(read, 0);
                    offset += read;
                }
                CollectionAssert.AreEqual(expected, received);
            }
        }

        [Test]
        public void IdleServersCanBeStoppedAndDisposed()
        {
            using (var tcp = new TcpServer(IPAddress.Loopback, 0))
            using (var udp = new AIO.Net.UdpServer(IPAddress.Loopback, 0))
            {
                Assert.IsFalse(tcp.Stop());
                Assert.IsFalse(udp.Stop());
                tcp.Dispose();
                udp.Dispose();
                Assert.IsTrue(tcp.IsDisposed && udp.IsDisposed);
            }
        }

        private sealed class InterfaceSender : TcpSession, INetSession
        {
            internal byte[] ReceivedSlice;
            internal InterfaceSender(TcpServer server) : base(server) { }
            bool INetSession.SendAsync(byte[] bytes)
            {
                ReceivedSlice = bytes;
                return true;
            }
        }

        [Test]
        public void AsyncSlicesPreserveCustomInterfaceDispatchAndBufferOwnership()
        {
            using (var server = new Server())
            using (var sender = new InterfaceSender(server))
            {
                INetSession session = sender;
                var buffer = new byte[] { 1, 2, 3, 4 };
                Assert.IsTrue(session.SendAsync(buffer, 1, 2));
                buffer[1] = 0;
                CollectionAssert.AreEqual(new byte[] { 2, 3 }, sender.ReceivedSlice);
            }
        }

        [Test]
        public void InvalidBodyRangesLeaveTheConnectionAndBuildersUsable()
        {
            using (var server = new Server())
            {
                Assert.IsTrue(server.Start());
                using (var client = new Client((IPEndPoint)server.Endpoint))
                {
                    Assert.IsTrue(client.Connect());
                    Assert.IsTrue(SpinWait.SpinUntil(() => server.LastConnectedSession != null, 3000));
                    var session = server.LastConnectedSession;
                    var bytes = new byte[] { 1, 2 };
                    Assert.Throws<ArgumentOutOfRangeException>(() => client.SendRequestBody(bytes, 1L << 32, 1));
                    Assert.Throws<ArgumentOutOfRangeException>(() => client.SendRequestBody(bytes, 0, 1L << 32));
                    Assert.Throws<ArgumentOutOfRangeException>(() => client.SendRequestBody(bytes, 1, long.MaxValue));
                    Assert.Throws<ArgumentOutOfRangeException>(() => client.SendRequestBodyAsync(bytes, 3, 0));
                    Assert.Throws<ArgumentOutOfRangeException>(() => session.SendResponseBody(bytes, -1, 1));
                    Assert.Throws<ArgumentOutOfRangeException>(() => session.SendResponseBodyAsync(bytes, 1, int.MaxValue));
                    Assert.AreEqual(0, client.SendRequestBody(bytes, bytes.Length, 0));
                    Assert.IsTrue(session.SendResponseBodyAsync(bytes, bytes.Length, 0));
                    var request = client.Request.SetBegin("GET", "/empty");
                    Assert.Throws<ArgumentOutOfRangeException>(() => request.SetBodyLength(-1));
                    Assert.AreEqual(0, request.Headers);
                    session.Response.SetBegin(200);
                    Assert.Throws<ArgumentOutOfRangeException>(() => session.Response.SetBodyLength(-1));
                    Assert.AreEqual(0, session.Response.Headers);
                    Assert.Greater(client.SendRequest(request.SetBodyLength(0)), 0);
                    client.Socket.ReceiveTimeout = 3000;
                    var read = new byte[128];
                    while (client.Bodies.Count == 0 && client.Receive(read) > 0) { }
                    CollectionAssert.AreEqual(new[] { "" }, client.Bodies);
                    CollectionAssert.AreEqual(new[] { "/empty" }, server.Requests.ToArray());
                }
            }
        }

        [Test]
        public void BodyWriteThatStopsAfterProgressClosesThePartialMessage()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new Client((IPEndPoint)listener.LocalEndpoint))
                {
                    Assert.IsTrue(client.Connect());
                    using (var peer = listener.AcceptTcpClient())
                    {
                        client.MaxWrite = 2;
                        client.RemainingWrites = 1;
                        Assert.AreEqual(2, client.SendRequestBody("A中😀"));
                        Assert.IsFalse(client.IsConnected);
                        var stream = peer.GetStream();
                        stream.ReadTimeout = 3000;
                        Assert.AreEqual('A', (char)stream.ReadByte());
                        Assert.AreEqual(0xE4, stream.ReadByte());
                        Assert.AreEqual(-1, stream.ReadByte());
                    }
                }
            }
            finally { listener.Stop(); }
        }

        [TestCase(0, false)]
        [TestCase(4096, true)]
        public void CompletedResponseRespectsIdleBufferBudget(int budget, bool retained)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new Client((IPEndPoint)listener.LocalEndpoint))
                {
                    client.ReceiveLimits = new HttpReceiveLimits(128, 4096, budget);
                    Assert.IsTrue(client.Connect());
                    using (var peer = listener.AcceptTcpClient())
                    {
                        client.Feed("HTTP/1.1 200 OK\r\nContent-Length: 1024\r\n\r\n" + new string('a', 1024));
                        Assert.AreEqual(retained, client.ReceiveCapacity > 0);
                        client.Feed("HTTP/1.1 204 No Content\r\n\r\n");
                        Assert.AreEqual(2, client.Bodies.Count);
                        Assert.IsTrue(client.LengthsMatch);
                    }
                }
            }
            finally { listener.Stop(); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SeparateRequestBodyWritesExactlyTheUtf8Bytes(bool async)
        {
            const string payload = "A中😀";
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new Client((IPEndPoint)listener.LocalEndpoint))
                {
                    Assert.IsTrue(client.Connect());
                    using (var peer = listener.AcceptTcpClient())
                    using (var stream = peer.GetStream())
                    {
                        stream.ReadTimeout = 3000;
                        int length = Encoding.UTF8.GetByteCount(payload);
                        var request = client.Request.SetBegin("POST", "/a").SetBodyLength(length);
                        if (async)
                        {
                            Assert.IsTrue(client.SendRequestAsync(request));
                            Assert.IsTrue(client.SendRequestBodyAsync((string)null));
                            Assert.IsTrue(client.SendRequestBodyAsync(payload));
                            Assert.IsTrue(client.SendRequestAsync(request.MakeGetRequest("/b")));
                        }
                        else
                        {
                            client.MaxWrite = 2;
                            Assert.Greater(client.SendRequest(request), 0);
                            Assert.AreEqual(0, client.SendRequestBody(""));
                            Assert.AreEqual(length, client.SendRequestBody(payload));
                            Assert.Greater(client.SendRequest(request.MakeGetRequest("/b")), 0);
                        }
                        var expected = Encoding.UTF8.GetBytes("POST /a HTTP/1.1\r\nContent-Length: 8\r\n\r\n" + payload +
                                                             "GET /b HTTP/1.1\r\nContent-Length: 0\r\n\r\n");
                        var actual = new byte[expected.Length];
                        for (int i = 0; i < actual.Length;)
                        {
                            int n = stream.Read(actual, i, actual.Length - i);
                            Assert.Greater(n, 0);
                            i += n;
                        }
                        CollectionAssert.AreEqual(expected, actual);
                    }
                }
            }
            finally { listener.Stop(); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SeparateResponseBodyPreservesNextResponse(bool async)
        {
            using (var server = new Server { MaxWrite = 2 })
            using (var client = new System.Net.Sockets.TcpClient())
            {
                Assert.IsTrue(server.Start());
                client.Connect((IPEndPoint)server.Endpoint);
                using (var stream = client.GetStream())
                {
                    stream.ReadTimeout = 3000;
                    string route = async ? "/parts/async" : "/parts/sync";
                    byte[] request = Encoding.ASCII.GetBytes("GET " + route + " HTTP/1.1\r\n\r\nGET /empty HTTP/1.1\r\n\r\n");
                    stream.Write(request, 0, request.Length);
                    CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("A中😀"), StaticContentTests.ReadBody(stream, out _));
                    CollectionAssert.IsEmpty(StaticContentTests.ReadBody(stream, out _));
                }
            }
        }

        [Test]
        public void ZeroBodyBudgetStillAllowsHeadMetadataAndEmptyBodies()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new Client((IPEndPoint)listener.LocalEndpoint))
                {
                    client.ReceiveLimits = new HttpReceiveLimits(128, 0);
                    Assert.IsTrue(client.Connect());
                    using (var peer = listener.AcceptTcpClient())
                    {
                        Assert.Greater(client.SendRequest(client.Request.MakeHeadRequest("/large")), 0);
                        client.Feed("HTTP/1.1 200 OK\r\nContent-Length: 3221225472\r\n\r\n" +
                                    "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n0\r\n\r\n");
                        CollectionAssert.AreEqual(new[] { "", "" }, client.Bodies);
                        Assert.IsEmpty(client.Errors);
                    }
                }
            }
            finally { listener.Stop(); }
        }

        [Test]
        public void ServerRejectsUnterminatedHeaderAtItsConfiguredLimit()
        {
            using (var server = new Server { ReceiveLimits = new HttpReceiveLimits(24, 0) })
            using (var client = new System.Net.Sockets.TcpClient())
            {
                Assert.IsTrue(server.Start());
                client.Connect((IPEndPoint)server.Endpoint);
                var bytes = Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nX-Test: ");
                Assert.AreEqual(24, bytes.Length);
                client.GetStream().Write(bytes, 0, bytes.Length);
                Assert.IsTrue(SpinWait.SpinUntil(() => !server.Errors.IsEmpty, 3000));
                Assert.IsEmpty(server.Requests);
                CollectionAssert.AreEqual(new[] { true }, server.Errors.ToArray());
            }
        }

        [TestCase("header")]
        [TestCase("fixed")]
        [TestCase("chunked")]
        [TestCase("eof")]
        public void ResponseLimitsApplyAtMessageBoundaries(string framing)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new Client((IPEndPoint)listener.LocalEndpoint))
                {
                    Assert.IsTrue(client.Connect());
                    using (var peer = listener.AcceptTcpClient())
                    {
                        const string header = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\n";
                        client.ReceiveLimits = new HttpReceiveLimits(header.Length, 2);
                        client.Feed(header.Substring(0, 10));
                        client.ReceiveLimits = new HttpReceiveLimits(framing == "header" ? header.Length - 1 : 128, 1);
                        client.Feed(header.Substring(10) + "ab");
                        CollectionAssert.AreEqual(new[] { "ab" }, client.Bodies);
                        string second;
                        switch (framing)
                        {
                            case "header": second = header; break;
                            case "fixed": second = header; break;
                            case "chunked": second = "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n1\r\na\r\n1\r\n"; break;
                            default: second = "HTTP/1.1 200 OK\r\n\r\nab"; break;
                        }
                        client.Feed(second);
                        CollectionAssert.AreEqual(new[] { true }, client.Errors);
                        Assert.IsFalse(client.IsConnected);
                        CollectionAssert.AreEqual(new[] { "ab" }, client.Bodies);
                    }
                }
            }
            finally { listener.Stop(); }
        }

        [TestCase("POST /big HTTP/1.1\r\nContent-Length: 3\r\n\r\n")]
        [TestCase("POST /big HTTP/1.1\r\nTransfer-Encoding: chunked\r\n\r\n1\r\na\r\n2\r\n")]
        public void RequestBodyLimitAcceptsExactBoundaryThenRejectsOverrun(string over)
        {
            using (var server = new Server { ReceiveLimits = new HttpReceiveLimits(128, 2) })
            using (var client = new System.Net.Sockets.TcpClient())
            {
                Assert.IsTrue(server.Start());
                client.Connect((IPEndPoint)server.Endpoint);
                var stream = client.GetStream();
                var bytes = Encoding.ASCII.GetBytes("POST /ok HTTP/1.1\r\nTransfer-Encoding: chunked\r\n\r\n2\r\nab\r\n0\r\n\r\n" + over);
                stream.Write(bytes, 0, bytes.Length);
                Assert.IsTrue(SpinWait.SpinUntil(() => !server.Errors.IsEmpty, 3000));
                CollectionAssert.AreEqual(new[] { "/okab" }, server.Requests.ToArray());
                CollectionAssert.AreEqual(new[] { true }, server.Errors.ToArray());
            }
        }

        [Test]
        public void PipelinedRequestsReturnExactUtf8BodiesAndReportTruncatedRequestOnce()
        {
            using (var server = new Server())
            using (var client = new System.Net.Sockets.TcpClient())
            {
                Assert.IsTrue(server.Start());
                client.Connect((IPEndPoint)server.Endpoint);
                using (var stream = client.GetStream())
                {
                    stream.ReadTimeout = 4000;
                    var wire = Encoding.ASCII.GetBytes("POST /text HTTP/1.1\r\nContent-Length: 1\r\n\r\nx" +
                        "GET /chars HTTP/1.1\r\n\r\nGET /empty HTTP/1.1\r\n\r\n" +
                        "POST /short HTTP/1.1\r\nContent-Length: 3\r\n\r\na");
                    stream.Write(wire, 0, wire.Length);
                    foreach (var expected in new[] { "A😀中", "中😀A", "" })
                        CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(expected), StaticContentTests.ReadBody(stream, out _));
                    client.Client.Shutdown(SocketShutdown.Send);
                    Assert.IsTrue(SpinWait.SpinUntil(() => !server.Errors.IsEmpty, 3000));
                    CollectionAssert.AreEqual(new[] { "/textx", "/chars", "/empty" }, server.Requests.ToArray());
                    CollectionAssert.AreEqual(new[] { true }, server.Errors.ToArray());
                }
            }
        }

        [Test]
        public void ResponseMetadataMatchesEncodedBodyAndTraceOmitsUnusedCapacity()
        {
            var response = new HttpResponse();
            foreach (var value in new[] { "中A😀", "" })
            {
                foreach (var chars in new[] { false, true })
                {
                    response.SetBegin(200);
                    if (chars) response.SetBody(new List<char>(value));
                    else response.SetBody(value);
                    Assert.AreEqual(value, response.Body);
                    Assert.AreEqual(Encoding.UTF8.GetByteCount(value), response.BodyLength);
                    CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(value), response.BodyBytes);
                }
            }
            var req = new HttpRequest().MakeGetRequest("/" + new string('x', 100));
            req.MakeGetRequest("/s");
            response.MakeTraceResponse(req);
            Assert.AreEqual("GET /s HTTP/1.1\r\nContent-Length: 0\r\n\r\n", response.Body);
        }

        private sealed class Client : AIO.Net.HttpClient
        {
            internal readonly List<string> Bodies = new List<string>();
            internal readonly List<bool> Errors = new List<bool>();
            internal string PartialBody;
            internal bool LengthsMatch = true;
            internal int HeaderCount;
            internal int Completed;
            internal int FirstReadCapacity;
            internal int LastReadCapacity;
            protected override void OnReceived(byte[] buffer, int offset, int size)
            {
                Interlocked.CompareExchange(ref FirstReadCapacity, buffer.Length, 0);
                Volatile.Write(ref LastReadCapacity, buffer.Length);
                base.OnReceived(buffer, offset, size);
            }
            internal volatile bool Disconnected;
            internal int MaxWrite = int.MaxValue;
            internal int RemainingWrites = int.MaxValue;
            internal int ReceiveCapacity
            {
                get
                {
                    var buffer = typeof(HttpResponse).GetProperty("Cache", System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance).GetValue(Response, null);
                    return (int)buffer.GetType().GetProperty("Capacity").GetValue(buffer, null);
                }
            }
            public override long Send(byte[] buffer, int offset, int size) =>
                RemainingWrites-- > 0 ? base.Send(buffer, offset, Math.Min(size, MaxWrite)) : 0;
            internal Client(IPEndPoint endpoint) : base(endpoint) { }
            internal void Feed(string segment)
            {
                var bytes = Encoding.ASCII.GetBytes("!" + segment + "!");
                OnReceived(bytes, 1, bytes.Length - 2);
            }
            protected override void OnReceivedResponseHeader(HttpResponse response) => HeaderCount++;
            protected override void OnReceivedResponse(HttpResponse response)
            {
                LengthsMatch &= response.BodyBytes.Length == response.BodyLength;
                Bodies.Add(response.Body);
                Interlocked.Increment(ref Completed);
            }
            protected override void OnReceivedResponseError(HttpResponse response, string error)
            {
                PartialBody = response.Body;
                Errors.Add(response.IsErrorSet);
            }

            protected override void OnDisconnected()
            {
                base.OnDisconnected();
                Disconnected = true;
            }
        }

        [TestCase("HTTP/1.1 200 OK\r\n\r\nbody", true)]
        [TestCase("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n4\r\nbody\r\n0\r\n\r\n", true)]
        [TestCase("HTTP/1.1 200 OK\r\nTransfer-Encoding: gzip\r\n\r\n", false)]
        [TestCase("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n4\r\nbo", false)]
        [TestCase("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n4000001\r\n", false)]
        [TestCase("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n1\r\na\r\n4000000\r\n", false)]
        public void AsyncSocketCloseAndUnsupportedTransferCoding(string wire, bool complete)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new Client((IPEndPoint)listener.LocalEndpoint))
                {
                    Assert.IsTrue(client.Connect());
                    using (var peer = listener.AcceptTcpClient())
                    {
                        var bytes = Encoding.ASCII.GetBytes(wire);
                        peer.GetStream().Write(bytes, 0, bytes.Length);
                        peer.Client.Shutdown(SocketShutdown.Send);
                        client.ReceiveAsync();
                        Assert.IsTrue(SpinWait.SpinUntil(() => client.Disconnected, 4000));
                        Assert.IsTrue(client.LengthsMatch);
                        CollectionAssert.AreEqual(complete ? new[] { "body" } : Array.Empty<string>(), client.Bodies);
                        CollectionAssert.AreEqual(complete ? Array.Empty<bool>() : new[] { true }, client.Errors);
                        if (wire.EndsWith("4\r\nbo", StringComparison.Ordinal)) Assert.AreEqual("bo", client.PartialBody);
                    }
                }
            }
            finally { listener.Stop(); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HeadInformationalAndFollowingChunkedResponse(bool asynchronousHead)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new Client((IPEndPoint)listener.LocalEndpoint))
                {
                    Assert.IsTrue(client.Connect());
                    using (var peer = listener.AcceptTcpClient())
                    {
                        var request = client.Request.MakeHeadRequest("/metadata");
                        client.Option.SendBufferLimit = 1;
                        Assert.IsFalse(client.SendRequestAsync(request));
                        client.Option.SendBufferLimit = 0;
                        if (asynchronousHead) Assert.IsTrue(client.SendRequestAsync(request));
                        else Assert.Greater(client.SendRequest(request), 0);
                        Assert.IsTrue(client.SendRequestAsync(request.MakeGetRequest("/chunked")));
                        Assert.IsTrue(client.SendRequestAsync(request.MakeGetRequest("/last")));
                        string sequence = "HTTP/1.1 103 Early Hints\r\n\r\n" +
                            "HTTP/1.1 200 OK\r\nContent-Length: 128\r\n\r\n" +
                            "HTTP/1.1 200 OK\r\nTransfer-Encoding: Chunked\r\n\r\n" +
                            "2;id=one\r\nhi\r\nA\r\n0123456789\r\n0\r\nX-End: yes\r\n\r\n" +
                            "HTTP/1.1 200 OK\r\nContent-Length: 1\r\n\r\n!";
                        if (asynchronousHead)
                            foreach (char c in sequence) client.Feed(c.ToString());
                        else client.Feed(sequence);
                        Assert.IsEmpty(client.Errors);
                        Assert.IsTrue(client.LengthsMatch);
                        CollectionAssert.AreEqual(new[] { "", "", "hi0123456789", "!" }, client.Bodies);
                    }
                }
            }
            finally { listener.Stop(); }
        }

        [Test]
        public void ServerDecodesChunkedUtf8RequestBeforeNextRequest()
        {
            using (var server = new Server())
            using (var client = new System.Net.Sockets.TcpClient())
            {
                Assert.IsTrue(server.Start());
                client.Connect((IPEndPoint)server.Endpoint);
                using (var stream = client.GetStream())
                {
                    stream.ReadTimeout = 4000;
                    var bytes = Encoding.UTF8.GetBytes("POST /one HTTP/1.1\r\nTransfer-Encoding: chunked\r\n\r\n" +
                        "4\r\n😀\r\n3;type=text\r\n中\r\n0\r\nX-Result: ok\r\n\r\nGET /two HTTP/1.1\r\n\r\n");
                    stream.Write(bytes, 0, bytes.Length);
                    StaticContentTests.ReadBody(stream, out _);
                    StaticContentTests.ReadBody(stream, out _);
                    CollectionAssert.AreEqual(new[] { "/one😀中", "/two" }, server.Requests.ToArray());
                    Assert.IsEmpty(server.Errors);
                }
            }
        }

        [TestCase("HTTP/1.1 200 OK\r\n\r\nabc\r\n\r\n", "abc\r\n\r\n", false)]
        [TestCase("HTTP/1.1 200 OK\r\n\r\n", "", false)]
        [TestCase("HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nab", null, false)]
        [TestCase("HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\n", null, false)]
        [TestCase("HTTP/1.1 200 OK\r\n", null, false)]
        [TestCase("HTTP/1.1 200 OK\r\n\r\nab", null, true)]
        public void FragmentedAndCoalescedResponsesRespectEof(string last, string bodyAtEof, bool localClose)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new Client((IPEndPoint)listener.LocalEndpoint))
                {
                    Assert.IsTrue(client.Connect());
                    using (var peer = listener.AcceptTcpClient())
                    {
                        client.Feed("HTTP/1.1 200 OK\r\nContent-Length: 3\r\n\r");
                        client.Feed("\na");
                        client.Feed("bcHTTP/1.1 204 No Content\r\n\r\n" + last);
                        CollectionAssert.AreEqual(new[] { "abc", "" }, client.Bodies);
                        if (localClose) client.Disconnect();
                        else
                        {
                            peer.Client.Shutdown(SocketShutdown.Send);
                            Assert.AreEqual(0, client.Receive(new byte[8]));
                        }
                        if (bodyAtEof != null)
                        {
                            CollectionAssert.AreEqual(new[] { "abc", "", bodyAtEof }, client.Bodies);
                            Assert.IsEmpty(client.Errors);
                        }
                        else
                        {
                            CollectionAssert.AreEqual(new[] { "abc", "" }, client.Bodies);
                            CollectionAssert.AreEqual(new[] { true }, client.Errors);
                        }
                        Assert.AreEqual(last.EndsWith("OK\r\n", StringComparison.Ordinal) ? 2 : 3, client.HeaderCount);
                        Assert.IsTrue(client.LengthsMatch);
                    }
                }
            }
            finally { listener.Stop(); }
        }
    }
}
