using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using AIO;
using AIO.Net;
using NUnit.Framework;

namespace ALL.Test
{
    public class ProtocolAndWatchTests
    {
        [TestCase(-1, "00")]
        [TestCase(0, "80")]
        [TestCase(127, "FF")]
        [TestCase(128, "40-80")]
        [TestCase(16383, "7F-FF")]
        [TestCase(16384, "20-00-40-00")]
        [TestCase(536870911, "3F-FF-FF-FF")]
        public void LengthPrefixMatchesFixedWireBytes(int value, string wire)
        {
            var b = new BufferByte();
            b.WriteLen(value);
            Assert.AreEqual(wire, BitConverter.ToString(b.ToArray()));
            Assert.AreEqual(value, b.ReadLen());
            Assert.AreEqual(0, b.Count);
            var legacy = wire.Split('-').Select(h => Convert.ToByte(h, 16)).Reverse().ToArray();
            Assert.AreEqual(value, new BufferByte(legacy).ReadLegacyLength(legacy.Length));
        }

        [Test]
        public void StringAndArrayBoundariesRespectWrittenLength()
        {
            var b = new BufferByte();
            string[] texts = { null, "", "\u4e2d\u6587", new string('x', 127), new string('y', 128),
                               new string('z', 16383), new string('w', 16384) };
            foreach (string text in texts) b.WriteString(text);
            var numbers = Enumerable.Range(0, 128).ToArray();
            b.WriteInt32Array(numbers);
            foreach (string text in texts) Assert.AreEqual(text, b.ReadString());
            CollectionAssert.AreEqual(numbers, b.ReadInt32Array());
            b.Clear();
            b.WriteByte(0x40); // stale capacity contains bytes beyond WriteOffset
            Assert.Throws<EndOfStreamException>(() => b.ReadLen());
            Assert.AreEqual(0, b.ReadOffset);
            b.Clear();
            b.WriteLen(128);
            Assert.Throws<EndOfStreamException>(() => b.ReadString());
            Assert.AreEqual(0, b.ReadOffset);
        }

        [Test]
        public void ReaderHandlesEverySplitAndMultipleFrames()
        {
            var text = new string('X', 140) + "\u4e2d";
            var data = TcpTextFrames.Encode(text).ToArray().Concat(TcpTextFrames.Encode("").ToArray()).ToArray();
            for (int split = 0; split <= data.Length; split++)
            {
                var messages = new List<string>();
                var reader = new TcpTextFrames();
                reader.Append(data, 0, split, messages.Add);
                reader.Append(data, split, data.Length - split, messages.Add);
                CollectionAssert.AreEqual(new[] { text, "" }, messages);
                Assert.IsTrue(reader.Finish());
            }
            var limited = new TcpTextFrames();
            var header = new BufferByte();
            header.WriteLen(TcpTextFrames.MaxPayloadBytes + 1);
            Assert.Throws<InvalidDataException>(() => limited.Append(header.ToArray(), 0, header.Count, _ => {}));
            limited.Finish();
            limited.Append(data, 0, 1, _ => Assert.Fail());
            Assert.IsFalse(limited.Finish());
            Assert.IsTrue(limited.Finish());
        }

        [Test]
        public void ChatSessionEchoesSplitAndCoalescedFramesOnLoopback()
        {
            using (var server = new global::ChatServer(IPAddress.Loopback, 0))
            using (var peer = new System.Net.Sockets.TcpClient())
            {
                Assert.IsTrue(server.Start());
                peer.Connect((IPEndPoint)server.Endpoint);
                using (var stream = peer.GetStream())
                {
                    stream.ReadTimeout = 5000;
                    var reader = new TcpTextFrames();
                    var messages = new List<string>();
                    var scratch = new byte[37];
                    void ReceiveUntil(int count)
                    {
                        while (messages.Count < count)
                        {
                            int read = stream.Read(scratch, 0, scratch.Length);
                            Assert.That(read, Is.GreaterThan(0));
                            reader.Append(scratch, 0, read, messages.Add);
                        }
                    }
                    ReceiveUntil(1);
                    Assert.That(messages[0], Does.StartWith("Hello from TCP chat"));
                    var text = new string('a', 130);
                    var first = TcpTextFrames.Encode(text).ToArray();
                    stream.Write(first, 0, 1);
                    Assert.IsTrue(SpinWait.SpinUntil(() => server.BytesReceived >= 1, 5000));
                    var rest = first.Skip(1).Concat(TcpTextFrames.Encode("two").ToArray()).ToArray();
                    stream.Write(rest, 0, rest.Length);
                    ReceiveUntil(3);
                    CollectionAssert.AreEqual(new[] { text, "two" }, messages.Skip(1));
                }
            }
        }

        private sealed class ProbeClient : AIO.Net.TcpClient
        {
            private readonly TcpTextFrames reader = new TcpTextFrames();
            internal readonly System.Collections.Concurrent.BlockingCollection<string> Messages =
                new System.Collections.Concurrent.BlockingCollection<string>();

            internal ProbeClient(IPEndPoint endpoint) : base(endpoint) { }

            protected override void OnReceived(byte[] buffer, int offset, int size)
            {
                reader.Append(buffer, offset, size, Messages.Add);
            }
        }

        [Test]
        public void AsyncClientSendsSliceAndReceivesOnlyTransferredBytes()
        {
            using (var server = new global::ChatServer(IPAddress.Loopback, 0))
            {
                Assert.IsTrue(server.Start());
                using (var client = new ProbeClient((IPEndPoint)server.Endpoint))
                {
                    Assert.IsTrue(client.ConnectAsync());
                    Assert.IsTrue(client.Messages.TryTake(out string welcome, 5000));
                    Assert.That(welcome, Does.StartWith("Hello"));
                    var frame = TcpTextFrames.Encode("offset").ToArray();
                    var bytes = new byte[frame.Length + 8];
                    Array.Copy(frame, 0, bytes, 7, frame.Length);
                    Assert.IsTrue(client.SendAsync(bytes, 7, frame.Length));
                    Assert.IsTrue(client.Messages.TryTake(out string echo, 5000));
                    Assert.AreEqual("offset", echo);
                }
            }
        }

        [Test]
        public void WatcherKeepsInitialAndLiveKeysConsistent()
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string sub = Directory.CreateDirectory(Path.Combine(root, "nested")).FullName;
            string file = Path.Combine(sub, "a.txt");
            string ignored = Path.Combine(sub, "skip.bin");
            string moved = Path.Combine(sub, "b.txt");
            try
            {
                File.WriteAllBytes(file, new byte[] { 1 });
                File.WriteAllBytes(ignored, new byte[] { 9 });
                using (var cache = new FileCache())
                {
                    Assert.IsTrue(cache.InsertPath(root + Path.DirectorySeparatorChar, "/assets/", "*.txt"));
                    Assert.IsTrue(cache.ContainPath(root));
                    Assert.AreEqual(1, cache.Size);
                    byte Value(string key)
                    {
                        var data = cache.Get("/assets/nested/" + key);
                        return data.Item1 && data.Item2.Length == 1 ? data.Item2[0] : (byte)0;
                    }
                    Assert.AreEqual(1, Value("a.txt"));
                    File.WriteAllBytes(file, new byte[] { 2 });
                    Assert.IsTrue(SpinWait.SpinUntil(() => Value("a.txt") == 2, 5000));
                    File.Move(file, moved);
                    Assert.IsTrue(SpinWait.SpinUntil(() => Value("a.txt") == 0 && Value("b.txt") == 2, 5000));
                    File.Delete(moved);
                    Assert.IsTrue(SpinWait.SpinUntil(() => cache.Empty, 5000));
                    File.Move(ignored, file);
                    Assert.IsTrue(SpinWait.SpinUntil(() => Value("a.txt") == 9, 5000));
                    Assert.IsTrue(cache.RemovePath(root));
                    File.WriteAllBytes(file, new byte[] { 3 });
                    Assert.IsTrue(cache.Empty);
                    Assert.IsTrue(cache.InsertPath(root, "/new", "*.txt"));
                    Assert.AreEqual(3, cache.Get("/new/nested/a.txt").Item2[0]);
                    string renamed = Path.Combine(root, "renamed");
                    Directory.Move(sub, renamed);
                    try
                    {
                        Assert.IsTrue(SpinWait.SpinUntil(() => cache.Get("/new/renamed/a.txt").Item1 &&
                                                               !cache.Get("/new/nested/a.txt").Item1, 5000));
                    }
                    finally { Directory.Move(renamed, sub); }
                    cache.Dispose();
                    Assert.IsTrue(cache.Empty);
                    Assert.Throws<ObjectDisposedException>(() => cache.InsertPath(root));
                }
            }
            finally
            {
                foreach (var path in new[] { file, moved, ignored }) File.Delete(path);
                Directory.Delete(sub);
                Directory.Delete(root);
            }
        }
    }
}
