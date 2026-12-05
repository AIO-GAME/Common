using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIO.Net;
using NUnit.Framework;

namespace ALL.Test
{
    public class ConnectionLifetimeTests
    {
        private sealed class ReconnectingClient : AIO.Net.HttpClient
        {
            internal readonly ConcurrentQueue<string> Bodies = new ConcurrentQueue<string>();
            internal Action ReconnectInCallback;
            internal string Error;
            internal ReconnectingClient(IPEndPoint endpoint) : base(endpoint) { }

            internal void Feed(string text)
            {
                var bytes = Encoding.ASCII.GetBytes(text);
                OnReceived(bytes, 0, bytes.Length);
            }

            protected override void OnReceivedResponse(HttpResponse response)
            {
                Bodies.Enqueue(response.Body);
                Interlocked.Exchange(ref ReconnectInCallback, null)?.Invoke();
            }

            protected override void OnReceivedResponseError(HttpResponse response, string error) => Error = error;
        }

        private static string Reply(string body) => "HTTP/1.1 200 OK\r\nContent-Length: " + body.Length + "\r\n\r\n" + body;

        [TestCase(true)]
        [TestCase(false)]
        public void ReconnectFromResponseCallbackKeepsOnlyNewConnectionBytes(bool pendingRead)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new ReconnectingClient((IPEndPoint)listener.LocalEndpoint))
                using (var callbackReturned = new ManualResetEventSlim())
                {
                    Assert.IsTrue(client.Connect());
                    using (var oldPeer = listener.AcceptTcpClient())
                    {
                        System.Net.Sockets.TcpClient newPeer = null;
                        try
                        {
                            Exception failure = null;
                            client.ReconnectInCallback = () =>
                            {
                                try
                                {
                                    if (!client.Reconnect()) throw new InvalidOperationException("Reconnect failed");
                                    newPeer = listener.AcceptTcpClient();
                                    // Parse the new header before the old response notification unwinds.
                                    client.Feed("HTTP/1.1 200 OK\r\nContent-Length: 3\r\n\r\n");
                                    if (pendingRead) client.ReceiveAsync();
                                }
                                catch (Exception ex) { failure = ex; }
                                finally { callbackReturned.Set(); }
                            };
                            var wire = Reply("old") + Reply("discard");
                            if (pendingRead)
                            {
                                client.ReceiveAsync();
                                var bytes = Encoding.ASCII.GetBytes(wire);
                                oldPeer.GetStream().Write(bytes, 0, bytes.Length);
                            }
                            else client.Feed(wire);
                            Assert.IsTrue(callbackReturned.Wait(5000));
                            Assert.IsNull(failure);
                            var body = Encoding.ASCII.GetBytes("new");
                            newPeer.GetStream().Write(body, 0, body.Length);
                            if (!pendingRead)
                            {
                                client.Socket.ReceiveTimeout = 3000;
                                var scratch = new byte[32];
                                while (client.Bodies.Count < 2 && client.Error == null && client.Receive(scratch) > 0) { }
                            }
                            Assert.IsTrue(SpinWait.SpinUntil(() => client.Bodies.Count >= 2 || client.Error != null, 3000));
                            Assert.IsNull(client.Error);
                            CollectionAssert.AreEqual(new[] { "old", "new" }, client.Bodies.ToArray());
                            Assert.IsTrue(client.IsConnected);
                        }
                        finally { newPeer?.Dispose(); }
                    }
                }
            }
            finally { listener.Stop(); }
        }

        private sealed class RetryClient : AIO.Net.TcpClient
        {
            internal Action Connecting;
            internal Action Disconnected;
            internal RetryClient(IPEndPoint endpoint) : base(endpoint) { }
            protected override void OnConnecting() => Interlocked.Exchange(ref Connecting, null)?.Invoke();
            protected override void OnDisconnected() => Interlocked.Exchange(ref Disconnected, null)?.Invoke();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ConnectingCallbackCanReplaceThePendingAttempt(bool asynchronous)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new RetryClient((IPEndPoint)listener.LocalEndpoint))
                {
                    client.Connecting = () =>
                    {
                        Assert.IsTrue(client.IsConnecting);
                        Assert.IsTrue(client.Disconnect());
                        Assert.IsTrue(client.Connect());
                    };
                    Assert.IsFalse(asynchronous ? client.ConnectAsync() : client.Connect());
                    Assert.IsTrue(client.IsConnected);
                    Assert.IsFalse(client.IsConnecting);
                    using (var peer = listener.AcceptTcpClient())
                    {
                        peer.ReceiveTimeout = 3000;
                        Assert.AreEqual(1, client.Send(new byte[] { 17 }));
                        Assert.AreEqual(17, peer.GetStream().ReadByte());
                    }
                }
            }
            finally { listener.Stop(); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RefusedConnectionDisposesOldSocketBeforeRetry(bool asynchronous)
        {
            using (var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
            {
                // Reserve a loopback port. Enable listening only when the first attempt has failed.
                listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                using (var client = new RetryClient((IPEndPoint)listener.LocalEndPoint))
                using (var done = new ManualResetEventSlim())
                {
                    Exception failure = null;
                    Socket retired = null;
                    client.Disconnected = () =>
                    {
                        try
                        {
                            retired = client.Socket;
                            listener.Listen(1);
                            if (!client.Connect()) throw new InvalidOperationException("Retry failed");
                        }
                        catch (Exception ex) { failure = ex; }
                        finally { done.Set(); }
                    };
                    if (asynchronous) Assert.IsTrue(client.ConnectAsync());
                    else Assert.IsFalse(client.Connect());
                    Assert.IsTrue(done.Wait(5000));
                    Assert.IsNull(failure);
                    Assert.Throws<ObjectDisposedException>(() => retired.Poll(0, SelectMode.SelectRead));

                    using (var peer = listener.Accept())
                    {
                        peer.ReceiveTimeout = 3000;
                        client.Option.SendBufferLimit = 1;
                        Assert.IsFalse(client.SendAsync(new byte[] { 1, 2 }));
                        Assert.AreEqual(0L, client.BytesPending);
                        Assert.IsTrue(client.SendAsync(new byte[] { 42 }));
                        var data = new byte[1];
                        Assert.AreEqual(1, peer.Receive(data));
                        Assert.AreEqual(42, data[0]);
                    }
                }
            }
        }

        [Test]
        public void InvalidAsyncBufferSizeReleasesConnectionForRetry()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new RetryClient((IPEndPoint)listener.LocalEndpoint))
                using (var done = new ManualResetEventSlim())
                {
                    bool retried = false;
                    client.Option.SendBufferSize = -1;
                    client.Disconnected = () =>
                    {
                        client.Option.SendBufferSize = 256;
                        retried = client.Connect();
                        done.Set();
                    };
                    Assert.IsTrue(client.ConnectAsync());
                    Assert.IsTrue(done.Wait(5000));
                    Assert.IsTrue(retried && client.IsConnected);
                    using (var retired = listener.AcceptTcpClient())
                    using (var active = listener.AcceptTcpClient())
                    {
                        retired.ReceiveTimeout = active.ReceiveTimeout = 3000;
                        Assert.AreEqual(-1, retired.GetStream().ReadByte());
                        Assert.AreEqual(1, client.Send(new byte[] { 9 }));
                        Assert.AreEqual(9, active.GetStream().ReadByte());
                    }
                }
            }
            finally { listener.Stop(); }
        }

        private sealed class DelayedSocketClient : AIO.Net.TcpClient
        {
            internal Action<Socket> FirstSocket;
            internal int Created;

            internal DelayedSocketClient(IPEndPoint endpoint) : base(endpoint) { }

            protected override Socket CreateSocket()
            {
                var socket = base.CreateSocket();
                if (Interlocked.Increment(ref Created) == 1) FirstSocket(socket);
                return socket;
            }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void ConcurrentConnectCreatesOnlyOneSocket(bool firstAsync, bool secondAsync)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new DelayedSocketClient((IPEndPoint)listener.LocalEndpoint))
                using (var entered = new ManualResetEventSlim())
                using (var release = new ManualResetEventSlim())
                {
                    client.FirstSocket = socket => { entered.Set(); release.Wait(5000); };
                    var first = Task.Run(() => firstAsync ? client.ConnectAsync() : client.Connect());
                    try
                    {
                        Assert.IsTrue(entered.Wait(3000));
                        Assert.IsFalse(secondAsync ? client.ConnectAsync() : client.Connect());
                        Assert.AreEqual(1, client.Created);
                    }
                    finally { release.Set(); }
                    Assert.IsTrue(first.Wait(5000) && first.Result);
                    Assert.IsTrue(SpinWait.SpinUntil(() => client.IsConnected, 3000));
                    using (var peer = listener.AcceptTcpClient())
                    {
                        peer.ReceiveTimeout = 3000;
                        Assert.AreEqual(1, client.Send(new byte[] { 19 }));
                        Assert.AreEqual(19, peer.GetStream().ReadByte());
                    }
                }
            }
            finally { listener.Stop(); }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void LateFactoryResultIsReleasedAfterCancellation(bool asyncConnect, bool dispose)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new DelayedSocketClient((IPEndPoint)listener.LocalEndpoint))
                using (var entered = new ManualResetEventSlim())
                using (var release = new ManualResetEventSlim())
                {
                    Socket retired = null;
                    client.FirstSocket = socket => { retired = socket; entered.Set(); release.Wait(5000); };
                    var first = Task.Run(() => asyncConnect ? client.ConnectAsync() : client.Connect());
                    try
                    {
                        Assert.IsTrue(entered.Wait(3000));
                        if (dispose)
                        {
                            client.Dispose();
                            Assert.IsFalse(client.Connect());
                            Assert.IsFalse(client.ConnectAsync());
                        }
                        else
                        {
                            Assert.IsTrue(client.Disconnect());
                            Assert.IsTrue(client.Connect());
                        }
                    }
                    finally { release.Set(); }
                    Assert.IsTrue(first.Wait(5000));
                    Assert.IsFalse(first.Result);
                    Assert.Throws<ObjectDisposedException>(() => retired.Poll(0, SelectMode.SelectRead));
                    Assert.AreEqual(!dispose, client.IsConnected);
                    Assert.IsFalse(client.IsConnecting);
                    if (!dispose)
                    {
                        using (var peer = listener.AcceptTcpClient())
                        {
                            peer.ReceiveTimeout = 3000;
                            Assert.AreEqual(1, client.Send(new byte[] { 23 }));
                            Assert.AreEqual(23, peer.GetStream().ReadByte());
                        }
                    }
                }
            }
            finally { listener.Stop(); }
        }

        private sealed class PausedConnectedClient : AIO.Net.TcpClient
        {
            internal Action Connected;
            internal int EmptyCount;
            internal int DisconnectCount;
            internal PausedConnectedClient(IPEndPoint endpoint) : base(endpoint) { }
            protected override void OnConnected() => Connected();
            protected override void OnEmpty() => Interlocked.Increment(ref EmptyCount);
            protected override void OnDisconnected() => Interlocked.Increment(ref DisconnectCount);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DisposeWhileConnectedCallbackIsRunningClosesOnce(bool asynchronous)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new PausedConnectedClient((IPEndPoint)listener.LocalEndpoint))
                using (var entered = new ManualResetEventSlim())
                using (var release = new ManualResetEventSlim())
                using (var finished = new ManualResetEventSlim())
                {
                    client.Connected = () => { entered.Set(); release.Wait(5000); finished.Set(); };
                    var start = Task.Run(() => asynchronous ? client.ConnectAsync() : client.Connect());
                    try
                    {
                        Assert.IsTrue(entered.Wait(3000));
                        using (var peer = listener.AcceptTcpClient())
                        {
                            client.Dispose();
                            client.Dispose();
                            peer.ReceiveTimeout = 3000;
                            Assert.AreEqual(-1, peer.GetStream().ReadByte());
                            Assert.IsFalse(client.IsConnected || client.IsConnecting);
                            Assert.IsFalse(client.ReconnectAsync());
                        }
                    }
                    finally { release.Set(); }
                    Assert.IsTrue(start.Wait(5000) && finished.Wait(5000));
                    Assert.AreEqual(0, client.EmptyCount);
                    Assert.AreEqual(1, client.DisconnectCount);
                }
            }
            finally { listener.Stop(); }
        }

        [Test]
        public void ReadRangesAndCursorUseWrittenBytes()
        {
            var type = typeof(AIO.FileCache).Assembly.GetType("AIO.NetBuffer", true);
            object buffer = Activator.CreateInstance(type, new object[] { 64L });
            type.GetMethod("Write", new[] { typeof(byte[]) }).Invoke(buffer, new object[] { Encoding.UTF8.GetBytes("ABCDE") });
            object Call(string method, params object[] args) => type.GetMethod(method).Invoke(buffer, args);
            void Reject(string method, params object[] args) =>
                Assert.IsInstanceOf<ArgumentOutOfRangeException>(Assert.Throws<TargetInvocationException>(() => Call(method, args)).InnerException);
            int Offset() => (int)type.GetProperty("Offset").GetValue(buffer);

            var indexer = type.GetProperty("Item");
            Assert.AreEqual((byte)65, indexer.GetValue(buffer, new object[] { 0L }));
            Assert.IsInstanceOf<ArgumentOutOfRangeException>(Assert.Throws<TargetInvocationException>(
                () => indexer.GetValue(buffer, new object[] { 5L })).InnerException);
            Assert.AreEqual("", Call("ExtractString", 5L, 0L));
            Reject("ExtractString", -1L, 1L);
            Reject("ExtractString", long.MaxValue, 1L);
            Reject("ExtractString", 1L, long.MaxValue);
            Reject("ExtractString", 4L, -1L);
            Reject("ExtractString", 5L, 1L);
            Reject("Remove", 1, int.MaxValue);
            Reject("Remove", -1, 1);
            Reject("Remove", 4, -1);
            Call("Shift", 5);
            Reject("Shift", 1);
            Reject("Unshift", int.MinValue);
            Assert.AreEqual(5, Offset());
            Call("Shift", -1);
            Call("Unshift", 1);
            Reject("Unshift", 4);
            Assert.AreEqual(3, Offset());
            Assert.AreEqual("ABCDE", buffer.ToString());
            Call("Remove", 1, 1);
            Assert.AreEqual(2, Offset());
            Call("Remove", 1, 2);
            Assert.AreEqual(1, Offset());
            Assert.AreEqual("AE", buffer.ToString());
            Call("Unshift", -1);
            Call("Remove", 2, 0);
            Assert.AreEqual(2, Offset());
        }

        [Test]
        public void NetBufferChecksCapacityAndCopiesOnlyWrittenBytes()
        {
            var type = typeof(AIO.FileCache).Assembly.GetType("AIO.NetBuffer", true);
            object source = Activator.CreateInstance(type, new object[] { 64L });
            var write = type.GetMethod("Write", new[] { typeof(byte[]), typeof(int), typeof(int) });
            write.Invoke(source, new object[] { new byte[] { 10, 11, 12 }, 1, 2 });
            var canAppend = type.GetMethod("CanAppend", BindingFlags.NonPublic | BindingFlags.Instance);
            int maximum = (int)type.GetField("MaxCapacity", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue();
            Assert.AreEqual(true, canAppend.Invoke(source, new object[] { maximum - 2, 0 }));
            Assert.AreEqual(false, canAppend.Invoke(source, new object[] { int.MaxValue, 0 }));
            Assert.AreEqual(false, canAppend.Invoke(source, new object[] { 2, 3 }));
            var rejected = Assert.Throws<TargetInvocationException>(() =>
                type.GetMethod("Reserve").Invoke(source, new object[] { (long)int.MaxValue + 1 }));
            Assert.IsInstanceOf<ArgumentOutOfRangeException>(rejected.InnerException);
            var target = Activator.CreateInstance(type);
            Assert.AreEqual(2L, type.GetMethod("Write", new[] { type }).Invoke(target, new[] { source }));
            Assert.AreEqual(2, type.GetProperty("Count").GetValue(source));
            Assert.AreEqual(64, type.GetProperty("Capacity").GetValue(source));
            CollectionAssert.AreEqual(new byte[] { 11, 12 }, (byte[])type.GetProperty("Arrays").GetValue(target));
        }
    }
}
