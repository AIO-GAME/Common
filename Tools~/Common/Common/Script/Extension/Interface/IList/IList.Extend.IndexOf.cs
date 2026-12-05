#region

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

#endregion

namespace AIO
{
    partial class ExtendIList
    {
        /// <summary>
        /// 按查询顺序返回每个匹配元素在源列表中的首次下标。
        /// </summary>
        public static List<(int, T)> IndexOf<T>(this IList<T> list, in IEnumerable<T> items)
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            if (items is null) throw new ArgumentNullException(nameof(items));
            var tuples = new List<(int, T)>();
            foreach (var item in items)
            {
                var found = list.IndexOf(item);
                if (found >= 0) tuples.Add((found, item));
            }

            return tuples;
        }

        /// <summary>
        /// 按查询顺序返回每个匹配元素在源列表中的首次下标。
        /// </summary>
        public static List<(int, T)> IndexOf<T>(this IList<T> list, in IList<T> items)
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            if (items is null) throw new ArgumentNullException(nameof(items));
            var tuples = new List<(int, T)>();
            for (var i = 0; i < items.Count; i++)
            {
                var found = list.IndexOf(items[i]);
                if (found >= 0) tuples.Add((found, items[i]));
            }

            return tuples;
        }

        /// <summary>
        /// 兼容入口；为遵守自定义列表的 IndexOf 语义，当前按顺序查询。
        /// </summary>
        public static List<(int, T)> IndexOfParallel<T>(this IList<T> list, in IEnumerable<T> items)
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            if (items is null) throw new ArgumentNullException(nameof(items));
            // IList<T> may implement custom equality and need not support concurrent reads.
            return IndexOf(list, items);
        }
    }
}
