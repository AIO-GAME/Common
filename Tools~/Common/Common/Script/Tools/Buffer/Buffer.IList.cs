#region

using System;
using System.Collections;
using System.Collections.Generic;

#endregion

namespace AIO
{
    public partial class Buffer<T> : IList<T>, IDisposable
    {
        #region IDisposable Members

        /// <summary>
        /// 释放
        /// </summary>
        public virtual void Dispose() { Arrays = null; }

        #endregion

        #region IList<T> Members

        /// <summary>
        /// 是否为只读
        /// </summary>
        public virtual bool IsReadOnly => false;

        /// <summary>
        /// 获取指定元素
        /// </summary>
        /// <param name="index">下标</param>
        public virtual T this[int index]
        {
            get => Arrays[PhysicalIndex(index)];
            set => Arrays[PhysicalIndex(index)] = value;
        }

        /// <summary>
        /// 判断元素所在下标
        /// </summary>
        /// <param name="item">元素</param>
        /// <returns>-1未找到指定下标</returns>
        public virtual int IndexOf(T item)
        {
            var index = Array.IndexOf(Arrays, item, ReadIndex, Count);
            return index < 0 ? -1 : index - ReadIndex;
        }

        private int PhysicalIndex(int index)
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            return ReadIndex + index;
        }

        /// <summary>
        /// 在指定位置插入元素
        /// </summary>
        /// <param name="index">下标</param>
        /// <param name="item">元素</param>
        /// <exception cref="IndexOutOfRangeException">数组越界</exception>
        public virtual void Insert(int index, T item)
        {
            if ((uint)index > (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            Capacity = checked(WriteIndex + 1);
            int position = ReadIndex + index;
            Array.Copy(Arrays, position, Arrays, position + 1, WriteIndex - position);
            Arrays[position] = item;
            WriteIndex++;
        }

        /// <summary>
        /// 移除指定下标元素
        /// </summary>
        /// <param name="index">下标</param>
        /// <exception cref="IndexOutOfRangeException">数组越界</exception>
        public virtual void RemoveAt(int index)
        {
            int position = PhysicalIndex(index);
            Array.Copy(Arrays, position + 1, Arrays, position, WriteIndex - position - 1);
            Arrays[--WriteIndex] = default;
        }

        /// <summary>
        /// 添加指定元素
        /// </summary>
        /// <param name="item">元素</param>
        public virtual void Add(T item) { Insert(Count, item); }

        /// <summary>
        /// 确定序列是否包含指定的元素使用的默认相等比较器。
        /// </summary>
        /// <param name="item">要在其中定位某个值的序列。</param>
        /// <returns>true 如果源序列包含具有指定的值; 的元素否则为 false。</returns>
        public virtual bool Contains(T item) { return IndexOf(item) >= 0; }

        /// <summary>
        /// 复制
        /// </summary>
        /// <param name="array">目标数组</param>
        /// <param name="arrayIndex">数组下标</param>
        public virtual void CopyTo(T[] array, int arrayIndex) { Array.Copy(Arrays, ReadIndex, array, arrayIndex, Count); }

        /// <summary>
        /// 移除指定元素
        /// </summary>
        /// <param name="item">元素</param>
        /// <returns>true 移除成功 false 集合不包含该元素</returns>
        public virtual bool Remove(T item)
        {
            int index = IndexOf(item);
            if (index < 0) return false;
            RemoveAt(index);
            return true;
        }

        /// <summary>
        /// 获取迭代器
        /// </summary>
        /// <returns>返回指定元素</returns>
        public virtual IEnumerator<T> GetEnumerator()
        {
            for (var index = ReadIndex; index < WriteIndex; index++)
            {
                yield return Arrays[index];
            }
        }

        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }

        #endregion
    }
}