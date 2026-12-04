using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    [TestFixture]
    public class FoundationTests
    {
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(16)]
        public void RingMatchesQueueDuringInterleavedReadsAndWrites(int capacity)
        {
            var random = new Random(42);
            var expected = new Queue<int>();
            using (var ring = new BufferRing<int>(capacity))
            {
                for (int step = 0; step < 300; step++)
                {
                    int count = random.Next(10);
                    if (random.Next(2) == 0)
                    {
                        var source = Enumerable.Range(step, count + 3).ToArray();
                        ring.Write(source, 3, count);
                        foreach (var item in source.Skip(3)) expected.Enqueue(item);
                    }
                    else
                    {
                        var destination = new int[count + 2];
                        int actual = ring.Read(destination, 2, count);
                        Assert.AreEqual(Math.Min(count, expected.Count), actual);
                        for (int i = 0; i < actual; i++) Assert.AreEqual(expected.Dequeue(), destination[2 + i]);
                    }
                    Assert.AreEqual(expected.Count, ring.Count);
                    CollectionAssert.AreEqual(expected, ring.ToArray());
                }
            }
        }

        [Test]
        public void ListOperationsRespectHeadOffsetAndSegmentBoundaries()
        {
            using (var ring = new BufferRing<int>(new[] { 9, 1, 2, 3 }, 2))
            {
                IList<int> items = ring;
                ring.Skip(1);
                items.Insert(2, 7);
                items[0] = 8;
                items.Add(4);
                Assert.IsTrue(items.Remove(2));
                Assert.AreEqual(2, items.IndexOf(3));
                var copy = new int[5];
                items.CopyTo(copy, 1);
                CollectionAssert.AreEqual(new[] { 0, 8, 7, 3, 4 }, copy);
                using (var clone = (BufferRing<int>)ring.Clone())
                {
                    items.Clear();
                    CollectionAssert.AreEqual(new[] { 8, 7, 3, 4 }, clone);
                }
            }
        }

        private sealed class ShortStream : MemoryStream
        {
            public ShortStream(byte[] data) : base(data) { }
            public override long Length => throw new NotSupportedException();
            public override int Read(byte[] data, int offset, int count) => base.Read(data, offset, Math.Min(count, 1));
        }

        [Test]
        public void StreamTransferHandlesPartialReadsAndChecksAvailableBytes()
        {
            using (var ring = new BufferRing<byte>(3))
            using (var source = new ShortStream(new byte[] { 1, 2, 3, 4, 5, 6 }))
            using (var target = new MemoryStream())
            {
                ring.Write(source);
                Assert.Throws<ArgumentOutOfRangeException>(() => ring.Read(target, 7));
                ring.Skip(2);
                ring.Read(target, 4);
                CollectionAssert.AreEqual(new byte[] { 3, 4, 5, 6 }, target.ToArray());
                Assert.IsTrue(ring.IsEmpty);
            }
        }

        [Test]
        public void CollectionOverloadAndPoolReusePreserveData()
        {
            Parallel.For(0, 200, i =>
            {
                using (var ring = new BufferRing<int>(2))
                {
                    ICollection<int> input = new LinkedList<int>(new[] { 0, i, i + 1, i + 2 });
                    ring.Write(input, 1, 3);
                    CollectionAssert.AreEqual(new[] { i, i + 1, i + 2 }, ring.ToArray());
                    Assert.Throws<ArgumentOutOfRangeException>(() => ring.Write(input, 2, 3));
                    Assert.AreEqual(3, ring.Count);
                }
            });
        }

        [Test]
        public void LruMovesHeadAndMiddleAndSupportsReinitialization()
        {
            var lru = new LruCache();
            lru.Init(4);
            foreach (int index in new[] { 0, 2, 2 }) Assert.IsTrue(lru.SetActive(index));
            var node = lru.First;
            LruCache.NodeInfo previous = null;
            foreach (int id in new[] { 1, 3, 0, 2 })
            {
                Assert.AreEqual(id, node.id);
                Assert.AreSame(previous, node.Prev);
                previous = node;
                node = node.Next;
            }
            Assert.IsNull(node);
            lru.Init(0);
            Assert.IsNull(lru.First);
            Assert.IsFalse(lru.SetActive(0));
        }

        [Test]
        public void BinaryAndBase64RoundTripTypedDataAndRejectUnknownFormat()
        {
            var value = new Dictionary<string, int[]> { { "score", new[] { 0, 42 } } };
            var bytes = AHelper.Binary.Serialize(value);
            CollectionAssert.AreEqual(value["score"], AHelper.Binary.Deserialize<Dictionary<string, int[]>>(bytes)["score"]);
            var text = new string('x', 20000);
            Assert.AreEqual(text, AHelper.Base64.Deserialize<string>(AHelper.Base64.SerializeData(text)));
            Assert.Throws<InvalidDataException>(() => AHelper.Binary.Deserialize<int>(new byte[32]));
            Assert.Throws<InvalidDataException>(() => AHelper.Base64.Deserialize<int>("AAAA"));
        }
    }
}
