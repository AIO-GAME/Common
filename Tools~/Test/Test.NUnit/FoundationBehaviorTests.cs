using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    public class FoundationBehaviorTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void BufferListMatchesListDuringEdits(bool useArray)
        {
            IList<int> actual = useArray ? (IList<int>)new BufferArray<int>(0)
                                         : new AIO.Buffer<int>(new[] { 99 }) { ReadOffset = 1 };
            var expected = new List<int>();
            var random = new Random(13);
            for (var step = 0; step < 400; step++)
            {
                int index = random.Next(expected.Count + 1);
                if (index < expected.Count && step % 3 == 0)
                {
                    expected.RemoveAt(index);
                    actual.RemoveAt(index);
                }
                else
                {
                    expected.Insert(index, step);
                    actual.Insert(index, step);
                }
                CollectionAssert.AreEqual(expected, actual);
                Assert.AreEqual(-1, actual.IndexOf(-1));
                var target = new int[expected.Count + 2];
                actual.CopyTo(target, 2);
                CollectionAssert.AreEqual(expected, target.Skip(2));
            }
        }

        [Test]
        public void BufferSlicesAndBulkInsertsHandleOffsetsAndSelfReferences()
        {
            var buffer = new AIO.Buffer<int>(new[] { 0, 1, 2, 3, 4 }, 2, 2);
            buffer.Skip(1);
            buffer.Write(new LinkedList<int>(new[] { 8, 9, 10, 11 }), 2, 1);
            buffer.Write((IList<int>)buffer, 0, 2);
            CollectionAssert.AreEqual(new[] { 3, 10, 3, 10 }, buffer.ToArray());
            var framed = new BufferByte();
            framed.Write((IList<byte>)new byte[] { 1, 2, 3, 4 }, 2, 1);
            CollectionAssert.AreEqual(new byte[] { 3 }, framed.ReadByteArray());
            var array = new BufferArray<string>(0);
            array.Add(new[] { "a", null, "b", "c" });
            array.Insert(2, array);
            CollectionAssert.AreEqual(new[] { "a", null, "a", null, "b", "c", "b", "c" }, array);
            Assert.IsTrue(array.Remove(null));
            Assert.AreEqual("c", array.RemoveLast());
        }

        [Test]
        public void CacheExpiryUsesExactBoundaryAndStartsAgainOnReplacement()
        {
            var now = TimeSpan.Zero;
            using (var cache = new FileCache(() => now))
            {
                var ttl = TimeSpan.FromTicks(10);
                cache.Add("raw", new byte[] { 1 }, ttl);
                cache.Add("typed", 7, ttl);
                cache.Add("forever", 0);
                now += TimeSpan.FromTicks(9);
                Assert.IsTrue(cache.Get("raw").Item1);
                cache.Add("raw", new byte[] { 2 }, ttl);
                now += TimeSpan.FromTicks(1);
                Assert.IsFalse(cache.Get<int>("typed").Item1);
                Assert.AreEqual(2, cache.Size);
                Assert.AreEqual(2, cache.Get("raw").Item2[0]);
                Assert.Throws<ArgumentOutOfRangeException>(() => cache.Add("raw", new byte[1], -ttl));
                now += ttl;
                Assert.AreEqual(1, cache.Size);
                Assert.IsFalse(cache.Get("raw").Item1);
                Assert.IsTrue(cache.Get<int>("forever").Item1);
                cache.Remove("forever");
                Assert.IsTrue(cache.Empty);
            }
        }

        [Test]
        public void CacheReadersAndWritersCanShareAnInstance()
        {
            using (var cache = new FileCache())
            {
                Parallel.For(0, 400, i =>
                {
                    cache.Add("shared", i);
                    Assert.IsTrue(cache.Get<int>("shared").Item1);
                    Assert.AreEqual(1, cache.Size);
                });
            }
        }
    }
}
