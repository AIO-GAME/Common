using System;
using System.Collections.Generic;
namespace AIO
{
    partial class ExtendSort
    {
        private static IList<T> SortShell<T>(IList<T> array, int start, int end) where T : IComparable<T>
            => SortShell(array, start, end, System.Collections.Generic.Comparer<T>.Default);
        private static IList<T> SortShell<T>(IList<T> array, int start, int end, in IComparer<T> comparer)
        {
            for (int gap = (end - start + 1) / 2; gap > 0; gap /= 2)
                for (int i = start + gap; i <= end; i++)
                {
                    var value = array[i];
                    int j = i;
                    while (j - gap >= start && comparer.Compare(array[j - gap], value) > 0)
                    { array[j] = array[j - gap]; j -= gap; }
                    array[j] = value;
                }
            return array;
        }
    }
}
