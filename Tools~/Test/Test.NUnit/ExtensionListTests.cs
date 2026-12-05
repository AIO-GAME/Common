using System;
using System.Collections.Generic;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    [TestFixture]
    public class ExtensionListTests
    {
        [Test]
        public void ArrayShufflePreservesAllElementsAndOriginalWhenCopied()
        {
            var original = new[] { 1, 2, 3, 4, 5, 6, 7 };
            var shuffled = original.Random();
            CollectionAssert.AreEquivalent(original, shuffled);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 7 }, original);
            CollectionAssert.AreEquivalent(original, original.MRandom());
            Assert.IsEmpty(new int[0].Random());
        }

        [Test]
        public void CustomDuplicateComparisonAndRangeAppendRespectInputs()
        {
            IList<string> words = new List<string> { "A", "b", "a" };
            Assert.IsTrue(words.ExistRepeat((a, b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase)));
            IList<int> source = new List<int> { 1, 2, 3 };
            IList<int> result = new List<int>();
            result.AddRange(source, 2, 3);
            CollectionAssert.AreEqual(new[] { 3 }, result);
            source.AddRange(source, 1, 3);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 2, 3 }, source);
            ExtendIList.Add<int>(source, (IEnumerable<int>)source);
            Assert.AreEqual(10, source.Count);
        }

        [Test]
        public void Md5ExtensionMatchesStandardAsciiVector()
        {
            Assert.AreEqual("900150983cd24fb0d6963f7d28e17f72", "abc".GetMD5Digest());
        }

        [Test]
        public void MovingOnlyMovesExistingOccurrences()
        {
            System.Collections.IList list = new System.Collections.ArrayList { 1, 2, 3 };
            list.MoveToTop(new[] { 3, 9, 3 });
            CollectionAssert.AreEqual(new[] { 3, 1, 2 }, list);
            list.MoveToBottom(new[] { 1, 7 });
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, list);
        }

        [Test]
        public void RetainZeroClearsAndNegativeCountIsRejected()
        {
            IList<int> values = new List<int> { 1, 2 };
            Assert.Throws<ArgumentOutOfRangeException>(() => values.Remove(-1, true));
            values.Remove(0, false);
            Assert.IsEmpty(values);
        }

        [Test]
        public void IndexMethodsReturnFirstIndexInSourceInQueryOrder()
        {
            IList<int> source = new List<int> { 8, 4, 8, 6 };
            IList<int> query = new List<int> { 6, 8, 0, 4 };
            var expected = new[] { (3, 6), (0, 8), (1, 4) };
            CollectionAssert.AreEqual(expected, source.IndexOf(query));
            CollectionAssert.AreEqual(expected, source.IndexOf((IEnumerable<int>)query));
            CollectionAssert.AreEqual(expected, source.IndexOfParallel(query));
        }

        [Test]
        public void InsertRangeSupportsOffsetEndEmptyAndSelfInsertion()
        {
            IList<int> list = new List<int> { 1, 4 };
            IList<int> items = new List<int> { 2, 3 };
            list.Insert(1, items);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, list);
            list.Insert(list.Count, new List<int> { 5 });
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, list);
            IList<int> empty = new List<int>();
            empty.Insert(0, (IEnumerable<int>)new[] { 6 });
            empty.Insert(1, empty);
            CollectionAssert.AreEqual(new[] { 6, 6 }, empty);
            Assert.Throws<IndexOutOfRangeException>(() => list.Insert(-1, items));
        }
    }
}
