using System;
using System.Collections.Generic;
namespace AIO
{
    partial class ExtendSort
    {
        /// <summary>对包含两端的区间执行堆排序。</summary>
        public static IList<T> SortHeap<T>(IList<T> array, int start, int end, in IComparer<T> comparer)
        {
            if (array == null) throw new ArgumentNullException(nameof(array));
            if (comparer == null) throw new ArgumentNullException(nameof(comparer));
            if (start < 0 || start > array.Count) throw new ArgumentOutOfRangeException(nameof(start));
            if (end < start - 1 || end >= array.Count) throw new ArgumentOutOfRangeException(nameof(end));
            int count = end - start + 1;
            for (int i = count / 2 - 1; i >= 0; i--) SiftDown(array, start, i, count, comparer);
            for (int i = count - 1; i > 0; i--)
            {
                (array[start], array[start + i]) = (array[start + i], array[start]);
                SiftDown(array, start, 0, i, comparer);
            }
            return array;
        }
        private static IList<T> SortHeap<T>(IList<T> array, int start, int end) where T : IComparable<T>
            => SortHeap(array, start, end, System.Collections.Generic.Comparer<T>.Default);
        private static void SiftDown<T>(IList<T> array, int start, int root, int count, IComparer<T> comparer)
        {
            while (root < count / 2)
            {
                int child = root * 2 + 1;
                if (child + 1 < count && comparer.Compare(array[start + child], array[start + child + 1]) < 0) child++;
                if (comparer.Compare(array[start + root], array[start + child]) >= 0) break;
                (array[start + root], array[start + child]) = (array[start + child], array[start + root]);
                root = child;
            }
        }
    }
}
