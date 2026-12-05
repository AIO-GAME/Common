#region

using System;
using System.Collections.Generic;
using System.Linq;

#endregion

namespace AIO
{
    /// <summary>
    /// IList扩展
    /// </summary>
    partial class ExtendIList
    {
        /// <summary>
        /// 插入
        /// </summary>
        public static void Insert<T>(this IList<T> list, int index, in IEnumerable<T> value)
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            if (value is null) throw new ArgumentNullException(nameof(value));
            if (index < 0 || index > list.Count)
                throw new IndexOutOfRangeException(nameof(index));
            var items = value.ToArray();
            foreach (var item in items) list.Insert(index++, item);
        }

        /// <summary>
        /// 插入
        /// </summary>
        public static void Insert<T>(this IList<T> list, int index, in IList<T> value)
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            if (value is null) throw new ArgumentNullException(nameof(value));
            if (index < 0 || index > list.Count)
                throw new IndexOutOfRangeException(nameof(index));
            var items = value.ToArray();
            foreach (var item in items) list.Insert(index++, item);
        }
    }
}
