#region

using System;
using System.Collections.Generic;
using System.Linq;

#endregion

namespace AIO
{
    partial class ExtendISpan
    {
        /// <summary>
        /// 移除 指定元素 默认移除 null
        /// </summary>
        /// <remarks> 不修改原始数组 </remarks>
        public static T[] Exclude<T>(this T[] arrays, T value = default)
        {
            if (arrays is null)
                return Array.Empty<T>();
            return arrays.Where(item => !EqualityComparer<T>.Default.Equals(item, value)).ToArray();
        }

        /// <summary>
        /// 将空元素移除到数组末尾
        /// </summary>
        /// <remarks>修改原始数组</remarks>
        public static T[] MExclude<T>(this T[] arrays, T value = default)
        {
            if (arrays is null) throw new ArgumentNullException(nameof(arrays));
            var index = 0;
            for (var i = 0; i < arrays.Length; i++)
                if (EqualityComparer<T>.Default.Equals(arrays[i], value))
                {
                    index++;
                }
                else if (index > 0)
                {
                    arrays[i - index] = arrays[i];
                    arrays[i]         = default;
                }

            for (var i = arrays.Length - index; i < arrays.Length; i++) arrays[i] = default;
            return arrays;
        }

        /// <summary>
        /// 移除 重复 元素 并将其移动到数组末尾
        /// </summary>
        /// <remarks>修改原始数组</remarks>
        public static T[] MRemoveAll<T>(this T[] arrays, T value)
        {
            if (arrays is null) throw new ArgumentNullException(nameof(arrays));

            var index = 0;
            for (var i = 0; i < arrays.Length; i++)
                if (EqualityComparer<T>.Default.Equals(arrays[i], value))
                {
                    index++;
                }
                else if (index > 0)
                {
                    arrays[i - index] = arrays[i];
                    arrays[i]         = default;
                }

            for (var i = arrays.Length - index; i < arrays.Length; i++) arrays[i] = default;
            return arrays;
        }

        /// <summary>
        /// 移除 重复 元素的第一个
        /// </summary>
        /// <remarks>返回新数组，不修改原始数组。</remarks>
        public static T[] Remove<T>(this T[] arrays, T value)
        {
            if (arrays is null) throw new ArgumentNullException(nameof(arrays));
            for (var i = 0; i < arrays.Length; i++)
            {
                if (EqualityComparer<T>.Default.Equals(arrays[i], value))
                {
                    var newArray = new T[arrays.Length - 1];
                    Array.ConstrainedCopy(arrays, 0, newArray, 0, i);
                    Array.ConstrainedCopy(arrays, i + 1, newArray, i, arrays.Length - i - 1);
                    return newArray;
                }
            }

            return arrays;
        }

        /// <summary>
        /// 移除 重复 元素的第一个
        /// </summary>
        /// <remarks>修改原始数组</remarks>
        public static T[] MRemove<T>(this T[] arrays, T value)
        {
            if (arrays is null) throw new ArgumentNullException(nameof(arrays));
            for (var i = 0; i < arrays.Length; i++)
            {
                if (EqualityComparer<T>.Default.Equals(value, arrays[i])) return arrays.MRemoveAt(i);
            }

            return arrays;
        }

        /// <summary>
        /// 移除重复元素
        /// </summary>
        public static T[] MRemoveRepeat<T>(this T[] array)
        {
            if (array is null) throw new ArgumentNullException(nameof(array));
            if (array.Length <= 1) return array;
            var hashSet = Pool.HashSet<T>();
            for (var index = 0; index < array.Length; index++)
            {
                var num = array[index];
                array[index] = default;
                if (hashSet.Count == 0 || !hashSet.Contains(num))
                {
                    array[hashSet.Count] = num;
                    hashSet.Add(num);
                }
            }

            hashSet.Free();
            return array;
        }

        /// <summary>
        /// 移除重复元素
        /// </summary>
        public static T[] RemoveRepeat<T>(this T[] array)
        {
            if (array is null) throw new ArgumentNullException(nameof(array));
            if (array.Length <= 0) return Array.Empty<T>();
            var hashSet = Pool.HashSet<T>();
            foreach (var num in array)
                if (hashSet.Count == 0 || !hashSet.Contains(num))
                    hashSet.Add(num);

            var newArray = hashSet.ToArray();
            hashSet.Free();
            return newArray;
        }

        #region RemoveAt

        #region Modify

        /// <summary>
        /// 移除 指定 下标元素
        /// </summary>
        /// <remarks>修改原始数组</remarks>
        public static T[] MRemoveAt<T>(this T[] arrays, in int index)
        {
            if (arrays is null) throw new ArgumentNullException(nameof(arrays));
            var len = arrays.Length - 1;
            if (index < 0 || index > len) throw new IndexOutOfRangeException("RemoveAt index out of range");
            for (var i = index; i < len; i++)
                arrays[i] = arrays[i + 1];
            arrays[len] = default;
            return arrays;
        }

        /// <summary>
        /// 移除 指定 下标元素
        /// </summary>
        /// <remarks>下标指向原数组；重复下标只移除一次。保留元素前移，尾部填充默认值。</remarks>
        public static T[] MRemoveAt<T>(this T[] arrays, params int[] indexes)
        {
            if (arrays is null) throw new ArgumentNullException(nameof(arrays));
            var remove = ValidateRemovalIndexes(arrays.Length, indexes);
            int write = 0;
            for (int read = 0; read < arrays.Length; read++)
                if (!remove.Contains(read)) arrays[write++] = arrays[read];
            Array.Clear(arrays, write, arrays.Length - write);
            return arrays;
        }

        #endregion

        #region Not Modify

        /// <summary>
        /// 移除 指定 下标元素
        /// </summary>
        /// <remarks>不修改原始数组</remarks>
        public static T[] RemoveAt<T>(this T[] arrays, in int index)
        {
            if (arrays is null) throw new ArgumentNullException(nameof(arrays));
            var len = arrays.Length - 1;
            if (index < 0 || index > len) throw new IndexOutOfRangeException("RemoveAt index out of range");
            var newArray = new T[len];
            Array.ConstrainedCopy(arrays, 0, newArray, 0, index);
            Array.ConstrainedCopy(arrays, index + 1, newArray, index, len - index);
            return newArray;
        }

        /// <summary>
        /// 移除 指定 下标元素
        /// </summary>
        /// <remarks>下标指向原数组；重复下标只移除一次，不修改输入下标或原数组。</remarks>
        public static T[] RemoveAt<T>(this T[] arrays, int index, params int[] indexes)
        {
            if (arrays is null) throw new ArgumentNullException(nameof(arrays));
            var remove = ValidateRemovalIndexes(arrays.Length, indexes);
            if (index < 0 || index >= arrays.Length) throw new IndexOutOfRangeException("RemoveAt index out of range");
            remove.Add(index);
            var result = new T[arrays.Length - remove.Count];
            int write = 0;
            for (int i = 0; i < arrays.Length; i++) if (!remove.Contains(i)) result[write++] = arrays[i];
            return result;
        }

        private static HashSet<int> ValidateRemovalIndexes(int length, int[] indexes)
        {
            if (indexes == null) throw new ArgumentNullException(nameof(indexes));
            var result = new HashSet<int>();
            foreach (int index in indexes)
            {
                if (index < 0 || index >= length) throw new IndexOutOfRangeException("RemoveAt index out of range");
                result.Add(index);
            }
            return result;
        }

        #endregion

        #endregion
    }
}
