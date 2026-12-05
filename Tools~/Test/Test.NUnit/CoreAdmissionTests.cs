using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    [TestFixture]
    public class CoreAdmissionTests
    {
        private string directory;
        private string path;

        [SetUp]
        public void SetUp()
        {
            directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            path = Path.Combine(directory, "save.bin");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
            Directory.Delete(directory);
        }

        [TestCase("")]
        [TestCase("EF-BB")]
        [TestCase("EF-BB-BF")]
        [TestCase("EF-BB-BF-2A")]
        [TestCase("00-EF-BB-BF-FF")]
        public async Task BinaryReadersPreserveEveryByte(string hex)
        {
            var bytes = hex.Length == 0 ? Array.Empty<byte>() : hex.Split('-').Select(b => Convert.ToByte(b, 16)).ToArray();
            Assert.IsTrue(AHelper.IO.WriteByteArray(path, bytes));
            CollectionAssert.AreEqual(bytes, AHelper.IO.Read(path, 1));
            CollectionAssert.AreEqual(bytes, await AHelper.IO.ReadAsync(path, 1));
            CollectionAssert.AreEqual(bytes, AHelper.IO.ReadFile(path));
            CollectionAssert.AreEqual(bytes, await AHelper.IO.ReadFileAsync(path));
            CollectionAssert.AreEqual(bytes, AHelper.IO.ReadByteArray(path));
            CollectionAssert.AreEqual(bytes, await AHelper.IO.ReadByteArrayAsync(path));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Utf8AndJsonReadWithOrWithoutPreamble(bool withBom)
        {
            const string json = "\"存档\"";
            var bytes = Encoding.UTF8.GetBytes(json);
            File.WriteAllBytes(path, withBom ? new byte[] { 0xef, 0xbb, 0xbf }.Concat(bytes).ToArray() : bytes);
            Assert.AreEqual(json, AHelper.IO.ReadText(path, new UTF8Encoding(false, true)));
            Assert.AreEqual(json, await AHelper.IO.ReadUTF8Async(new FileInfo(path)));
            Assert.AreEqual("存档", AHelper.IO.ReadJson<string>(path));
            Assert.AreEqual("存档", await AHelper.IO.ReadJsonAsync<string>(path));
        }

        [Test]
        public async Task TextConsumesOnlyOneLeadingUtf8Marker()
        {
            File.WriteAllBytes(path, new byte[] { 0xef, 0xbb, 0xbf });
            Assert.AreEqual(string.Empty, AHelper.IO.ReadUTF8(path));
            var bytes = Encoding.UTF8.GetBytes("\uFEFF\uFEFFa\uFEFFb");
            File.WriteAllBytes(path, bytes);
            Assert.AreEqual("\uFEFFa\uFEFFb", await AHelper.IO.ReadUTF8Async(path));
            var latin = Encoding.GetEncoding(28591);
            Assert.AreEqual(latin.GetString(bytes), AHelper.IO.ReadText(path, latin));
            Assert.AreEqual(latin.GetString(bytes), await AHelper.IO.ReadTextAsync(path, latin.WebName));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RejectedSlicePreservesOldSaveAndTimestamp(bool asyncWrite)
        {
            var old = new byte[] { 4, 5, 6 };
            File.WriteAllBytes(path, old);
            File.SetLastWriteTimeUtc(path, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            var stamp = File.GetLastWriteTimeUtc(path);
            CollectionAssert.AreEqual(old, asyncWrite ? await AHelper.IO.ReadAsync(path) : AHelper.IO.Read(path));
            if (asyncWrite)
                Assert.ThrowsAsync<IOException>(async () => await AHelper.IO.WriteAsync(path, old, 2, 3, false));
            else
                Assert.Throws<IOException>(() => AHelper.IO.Write(path, old, 2, 3, false));
            CollectionAssert.AreEqual(old, File.ReadAllBytes(path));
            Assert.AreEqual(stamp, File.GetLastWriteTimeUtc(path));
            if (asyncWrite) Assert.IsTrue(await AHelper.IO.WriteAsync(path, old, 1, 1, false));
            else Assert.IsTrue(AHelper.IO.Write(path, old, 1, 1, false));
            CollectionAssert.AreEqual(new byte[] { 5 }, File.ReadAllBytes(path));
            Assert.IsTrue(await AHelper.IO.WriteAsync(path, old, 2, 1, true));
            CollectionAssert.AreEqual(new byte[] { 5, 6 }, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory));
        }

        private sealed class InterruptedInput : MemoryStream
        {
            public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
            {
                await destination.WriteAsync(new byte[] { 99 }, 0, 1, cancellationToken);
                throw new IOException("Simulated interrupted input");
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task InterruptedSaveDiscardsOnlyStagedContent(bool exists)
        {
            if (exists) File.WriteAllBytes(path, new byte[] { 11, 12 });
            using (var input = new InterruptedInput())
                Assert.ThrowsAsync<IOException>(async () => await AHelper.IO.WriteFileAsync(path, input));
            Assert.AreEqual(exists, File.Exists(path));
            if (exists) CollectionAssert.AreEqual(new byte[] { 11, 12 }, File.ReadAllBytes(path));
            Assert.AreEqual(exists ? 1 : 0, Directory.GetFiles(directory).Length);
            using (var retry = new MemoryStream(new byte[] { 7 }))
                Assert.IsTrue(await AHelper.IO.WriteFileAsync(path, retry));
            CollectionAssert.AreEqual(new byte[] { 7 }, File.ReadAllBytes(path));
        }

        [Test]
        public async Task ExistingReaderKeepsSnapshotWhileRetryReusesOriginalSource()
        {
            byte[] data = { 5, 6, 7 };
            AHelper.IO.WriteFile(path, new byte[] { 9 });
            using (var old = AHelper.IO.ReadStream(path))
            {
                await AHelper.IO.WriteByteArrayAsync(path, data, coded: true);
                Assert.AreEqual(9, old.ReadByte());
                Assert.AreEqual(-1, old.ReadByte());
            }
            var encoded = File.ReadAllBytes(path);
            CollectionAssert.AreEqual(new byte[] { 5, 6, 7 }, data);
            AHelper.IO.WriteByteArray(path, data, coded: true);
            CollectionAssert.AreEqual(encoded, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(new byte[] { 5, 6, 7 }, data);
        }

        [Test]
        [Platform("Win")]
        public void FailedCommitPreservesSaveAndAllowsRetry()
        {
            File.WriteAllBytes(path, new byte[] { 1 });
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Throws<IOException>(() => AHelper.IO.WriteFile(path, new byte[] { 2 }));
            Assert.AreEqual(1, Directory.GetFiles(directory).Length);
            CollectionAssert.AreEqual(new byte[] { 1 }, File.ReadAllBytes(path));
            Assert.IsTrue(AHelper.IO.WriteFile(path, new byte[] { 2 }));
        }

        [TestCase("tcp")]
        [TestCase("http-async")]
        [TestCase("http-sync")]
        public void SendWaitingForLockCannotReachReplacementConnection(string entry)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new AIO.Net.HttpClient((IPEndPoint)listener.LocalEndpoint))
                using (var ready = new ManualResetEventSlim())
                {
                    Assert.IsTrue(client.Connect());
                    using (var old = listener.AcceptTcpClient())
                    {
                        var gate = typeof(AIO.Net.TcpClient).GetField("SendLock", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(client);
                        bool accepted = false;
                        Exception failure = null;
                        var request = client.Request.MakeGetRequest("/old");
                        var writer = new Thread(() =>
                        {
                            try
                            {
                                ready.Set();
                                if (entry == "tcp") accepted = client.SendAsync(new byte[] { 42 });
                                else if (entry == "http-async") accepted = client.SendRequestAsync(request);
                                else accepted = client.SendRequest(request) != 0;
                            }
                            catch (Exception ex) { failure = ex; }
                        }) { IsBackground = true };
                        lock (gate)
                        {
                            writer.Start();
                            Assert.IsTrue(ready.Wait(3000));
                            Assert.IsTrue(SpinWait.SpinUntil(() => (writer.ThreadState & ThreadState.WaitSleepJoin) != 0, 3000));
                            Assert.IsTrue(client.Reconnect());
                        }
                        Assert.IsTrue(writer.Join(3000));
                        Assert.IsNull(failure);
                        Assert.IsFalse(accepted);
                        Assert.AreEqual(0, client.BytesPending);
                        Assert.AreEqual(0, client.BytesSent);
                        using (var peer = listener.AcceptTcpClient())
                        {
                            peer.ReceiveTimeout = 3000;
                            Assert.IsTrue(client.SendAsync(new byte[] { 17 }));
                            Assert.AreEqual(17, peer.GetStream().ReadByte());
                        }
                    }
                }
            }
            finally { listener.Stop(); }
        }

        private sealed class ShortWriteClient : AIO.Net.HttpClient
        {
            public ShortWriteClient(IPEndPoint address) : base(address) { }
            private bool switched;
            public override long Send(byte[] buffer, int offset, int size) =>
                base.Send(buffer, offset, Math.Min(size, 1));

            protected override void OnSent(long sent, long pending)
            {
                if (switched) return;
                switched = true;
                Assert.IsTrue(Reconnect());
            }
        }

        [Test]
        public void ReconnectDuringShortWriteLeavesNewSessionUsable()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using (var client = new ShortWriteClient((IPEndPoint)listener.LocalEndpoint))
                {
                    Assert.IsTrue(client.Connect());
                    using (var first = listener.AcceptTcpClient())
                    {
                        Assert.AreEqual(1, client.SendRequestBody(new byte[] { 5, 6, 7 }));
                        first.ReceiveTimeout = 3000;
                        Assert.AreEqual(5, first.GetStream().ReadByte());
                        using (var second = listener.AcceptTcpClient())
                        {
                            second.ReceiveTimeout = 3000;
                            Assert.AreEqual(1, client.SendRequestBody(new byte[] { 17 }));
                            Assert.AreEqual(17, second.GetStream().ReadByte());
                        }
                    }
                }
            }
            finally { listener.Stop(); }
        }

        private sealed class Entity
        {
            internal int Id = 123;
            public Entity() { }
            public override int GetHashCode() => Id;
            public override bool Equals(object other) => other is Entity;
        }

        [Test]
        public void ReturnsUseEntityIdentityEvenWhenIdsCollideOrChange()
        {
            var first = PoolSystem.Alloc<Entity>();
            var second = PoolSystem.Alloc<Entity>();
            PoolSystem.Recycle<Entity>(123);
            PoolSystem.Recycle(new Entity());
            var third = PoolSystem.Alloc<Entity>();
            Assert.AreNotSame(first, third);
            Assert.AreNotSame(second, third);
            first.Id = 456;
            PoolSystem.Recycle(first);
            PoolSystem.Recycle(first);
            Assert.AreSame(first, PoolSystem.Alloc<Entity>());
            var fourth = PoolSystem.Alloc<Entity>();
            Assert.AreNotSame(first, fourth);
            Assert.AreNotSame(second, fourth);
            PoolSystem.Recycle<Entity>(456);
            Assert.AreSame(first, PoolSystem.Alloc<Entity>());
            first.Id = 123;
            foreach (var entity in new[] { first, second, third, fourth }) PoolSystem.Recycle(entity);
        }

        [Test, Timeout(3000)]
        public void RandomSamplingHasFiniteAndDefinedBoundaries()
        {
            ICollection<int> empty = new HashSet<int>(), one = new HashSet<int> { 8 };
            IList<int> list = new List<int> { 3, 4 };
            Assert.IsEmpty(AHelper.Random.RandArray(1, empty));
            Assert.IsEmpty(AHelper.Random.RandArray(0, one));
            Assert.Throws<ArgumentOutOfRangeException>(() => AHelper.Random.RandArray(-1, one));
            CollectionAssert.AreEqual(new[] { 8, 8, 8 }, AHelper.Random.RandArray(3, one));
            Assert.AreEqual(8, AHelper.Random.RandArrayValue(one));
            Assert.AreEqual(4, AHelper.Random.RandArrayValue(list, 1, 2));
            IDictionary<string, int> table = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "a", 1 }, { "b", 2 } };
            Assert.IsEmpty(AHelper.Random.RandArray(0, table));
            Assert.Throws<ArgumentOutOfRangeException>(() => AHelper.Random.RandArray(-1, table));
            Assert.AreEqual(1, AHelper.Random.RandArray(1, table).Count);
            Assert.IsTrue(AHelper.Random.RandArray(10, table).ContainsKey("A"));
            Assert.AreEqual(2, table.Count);
        }
    }
}
