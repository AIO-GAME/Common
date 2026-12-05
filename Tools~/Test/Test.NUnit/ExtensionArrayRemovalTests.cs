using System;
using System.Collections.Generic;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    [TestFixture]
    public class ExtensionArrayRemovalTests
    {
        [Test]
        public void MultiIndexRemovalUsesOriginalPositionsAndDoesNotMutateIndices()
        {
            var input = new[] { 10, 20, 30, 40, 50 };
            var indices = new[] { 3, 1, 3 };
            CollectionAssert.AreEqual(new[] { 10, 30, 50 }, input.RemoveAt(1, indices));
            CollectionAssert.AreEqual(new[] { 3, 1, 3 }, indices);
            CollectionAssert.AreEqual(new[] { 10, 20, 30, 40, 50 }, input);
            input.MRemoveAt(indices);
            CollectionAssert.AreEqual(new[] { 10, 30, 50, 0, 0 }, input);
            Assert.Throws<IndexOutOfRangeException>(() => input.MRemoveAt(new[] { 0, 9 }));
            CollectionAssert.AreEqual(new[] { 10, 30, 50, 0, 0 }, input);
        }

        [Test]
        public void RemoveNullUsesEqualityAndPreservesOtherNullsWhenRemovingAnotherValue()
        {
            var input = new string[] { null, "a", null, "b" };
            CollectionAssert.AreEqual(new[] { "a", "b" }, input.Exclude(null));
            CollectionAssert.AreEqual(new string[] { null, null, "b" }, input.Exclude("a"));
            CollectionAssert.AreEqual(new string[] { "a", null, "b" }, input.Remove(null));
            var copy = (string[])input.Clone();
            copy.MRemove(null);
            CollectionAssert.AreEqual(new string[] { "a", null, "b", null }, copy);
            copy = (string[])input.Clone(); copy.MRemoveAll(null);
            CollectionAssert.AreEqual(new string[] { "a", "b", null, null }, copy);
        }

        [Test]
        public void ArrayCollectionAppendAndSliceRespectBounds()
        {
            var source = new[] { 1, 2 };
            ICollection<int> added = new List<int> { 3, 4 };
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, ExtendISpan.Add<int, int>(source, added));
            CollectionAssert.AreEqual(new[] { 2 }, source.Slice(1, 2));
            Assert.IsEmpty(source.Slice(2, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => source.Slice(0, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => source.Slice(1, 0));
        }
    }
}
