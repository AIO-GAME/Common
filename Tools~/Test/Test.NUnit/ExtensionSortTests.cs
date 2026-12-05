using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    [TestFixture]
    public class ExtensionSortTests
    {
        [TestCase(ESort.Bubble)] [TestCase(ESort.BubbleTwoWay)] [TestCase(ESort.Select)]
        [TestCase(ESort.Insert)] [TestCase(ESort.Shell)] [TestCase(ESort.Heap)]
        [TestCase(ESort.Merge)] [TestCase(ESort.Quick)]
        public void ComparisonSortsMatchReferenceForVariousInputs(ESort sort)
        {
            var random = new Random  (123);
            for (int length = 0; length < 24; length++)
            {
                var input = Enumerable.Range(0, length).Select(_ => random.Next(-5, 6)).ToArray();
                var expected = input.OrderBy(x => x).ToArray();
                IList<int> natural = new List<int>(input);
                ExtendSort.Sort<int>(natural, sort);
                CollectionAssert.AreEqual(expected, natural, $"{sort}, length {length}");
                IList<int> compared = new List<int>(input);
                ExtendSort.Sort<int>(compared, Comparer<int>.Default, sort);
                CollectionAssert.AreEqual(expected, compared, $"{sort}, comparer, length {length}");
                var array = (int[])input.Clone();
                ExtendSort.Sort<int>(array, Comparer<int>.Default, sort);
                CollectionAssert.AreEqual(expected, array, $"{sort}, array, length {length}");
            }
        }

        [Test]
        public void HeapSortRespectsSubrange()
        {
            IList<int> values = new List<int> { 99, 4, 3, 2, 1, 88 };
            ExtendSort.SortHeap(values, 1, 4, Comparer<int>.Default);
            CollectionAssert.AreEqual(new[] { 99, 1, 2, 3, 4, 88 }, values);
        }

        [TestCase(false)] [TestCase(true)]
        public void BubbleSortsNonzeroSubrange(bool useComparer)
        {
            var values = new List<int> { 99, 4, 3, 2, 1, 88 };
            var method = typeof(ExtendSort).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                .Single(m => m.Name == "SortBubble" && m.GetParameters().Length == (useComparer ? 4 : 3));
            var args = useComparer ? new object[] { values, 1, 4, Comparer<int>.Default } : new object[] { values, 1, 4 };
            method.MakeGenericMethod(typeof(int)).Invoke(null, args);
            CollectionAssert.AreEqual(new[] { 99, 1, 2, 3, 4, 88 }, values);
        }

        [Test]
        public void ArrayComparerSortIncludesLastElement()
        {
            var values = new[] { 3, 2, 1 };
            ExtendSort.Sort(values, Comparer<int>.Default, ESort.Bubble);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, values);
        }

        [Test]
        public void RemoveAndDeduplicatePreserveRemainingItems()
        {
            IList<int> values = new List<int> { 1, 2, 1, 3, 2 };
            values.RemoveRepeat();
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, values);
            values.Remove((Predicate<int>)(x => x % 2 != 0));
            CollectionAssert.AreEqual(new[] { 2 }, values);
        }
    }
}
