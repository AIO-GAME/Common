/*|============================================|*|
|*|Author:        |*|XiNan                     |*|
|*|Date:          |*|2020-05-10                |*|
|*|E-Mail:        |*|1398581458@qq.com         |*|
|*|=============================================*/


using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace AIO
{
    /// <summary>
    /// 接口方法
    /// </summary>
    public partial class BufferArray<T> :
        IDisposable,
        ICloneable,
        IReadOnlyList<T>,
        IList<T>
    {
        /// <summary>
        /// 清除 当前清空中重置标识下标 不重写数据
        /// </summary>
        public void Clear()
        {
            System.Array.Clear(Array, 0, Offset);
            Offset = 0;
        }

        /// <summary>
        /// 转化为数组
        /// </summary>
        public T[] ToArray()
        {
            var Temp = new T[Offset];
            System.Array.Copy(Array, 0, Temp, 0, Offset);
            return Temp;
        }

        /// <summary>
        /// 释放
        /// </summary>
        public void Dispose()
        {
            Array = null;
            Offset = Capacity = 0;
            IsReadOnly = false;
        }

        /// <summary>
        /// 拷贝
        /// </summary>
        public void CopyTo(T[] array, int index)
        {
            System.Array.Copy(Array, 0, array, index, Offset);
        }

        /// <summary>
        /// 克隆
        /// </summary>
        public object Clone()
        {
            return new BufferArray<T>(ToArray(), Capacity);
        }

        /// <summary>
        /// 迭代
        /// </summary>
        public IEnumerator<T> GetEnumerator()
        {
            for (var i = 0; i < Offset; i++)
                yield return Array[i];
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            for (var i = 0; i < Offset; i++)
                yield return Array[i];
        }

        /// <summary>
        /// 输出
        /// </summary>
        public sealed override string ToString()
        {
            var builder = new StringBuilder().Append('[');
            for (var i = 0; i < Offset; i++)
                builder.Append(Array[i]).Append(',');
            return builder.Append(']').ToString().Replace(",]", "]");
        }

        /// <summary>
        /// 反转
        /// </summary>
        public void Reverse()
        {
            for (var i = 0; i < Math.Ceiling(Offset / 2f); i++)
            {
                var right = Offset - 1 - i;
                (Array[i], Array[right]) = (Array[right], Array[i]);
            }
        }

        /// <summary>
        /// 判断是否有相同元素
        /// </summary>
        public bool Contains(T Obj)
        {
            return (IndexOf(Obj, 0) >= 0);
        }

        /// <summary>
        /// 交换数组元素位置
        /// </summary>
        public void Swap(int A, int B)
        {
            (this[A], this[B]) = (this[B], this[A]);
        }
    }

    /// <summary>
    /// 属性 私有方法
    /// </summary>
    public partial class BufferArray<T>
    {
        /// <summary>
        /// 容量
        /// </summary>
        protected const int CAPACITY = 32;

        /// <summary>
        /// 当前数组
        /// </summary>
        protected T[] Array { get; set; }

        /// <summary>
        /// 数据写入下标
        /// </summary>
        public int Offset { get; protected set; }

        /// <summary>
        /// 容量
        /// </summary>
        public int Capacity { get; private set; }

        /// <summary>
        /// 当前容器数量
        /// </summary>
        public int Count => Offset;

        /// <inheritdoc />
        public bool IsReadOnly { get; private set; }

        /// <inheritdoc cref="IList{T}.this" />
        public T this[int index]
        {
            get => Get(index);
            set => Set(value, index);
        }

        /// <inheritdoc cref="IList{T}.this" />
        public T this[long index]
        {
            get => Get(index);
            set => Set(value, index);
        }

        /// <summary>
        /// 初始化
        /// </summary>
        /// <param name="capacity">容量</param>
        public BufferArray(in int capacity)
        {
            Capacity = capacity;
            Array = new T[capacity];
        }

        /// <summary>
        /// 初始化
        /// </summary>
        public BufferArray() : this(CAPACITY)
        {
        }

        /// <summary>
        /// 初始化
        /// </summary>
        public BufferArray(T[] array, in int Capacity = CAPACITY) : this(Capacity)
        {
            Add(array);
        }

        /// <summary>
        /// 扩大容量
        /// </summary>
        private void EnsureRoom(int count)
        {
            int required = checked(Offset + count);
            if (required <= Capacity) return;
            int capacity = Math.Max(required, Capacity > int.MaxValue / 2 ? required : Capacity * 2);
            var items = new T[capacity];
            System.Array.Copy(Array, 0, items, 0, Offset);
            Array = items;
            Capacity = capacity;
        }

        /// <summary>
        /// 修改元素
        /// </summary>
        private void Set(T Obj, int Index)
        {
            if (Index >= Offset || Index < 0)
                throw new IndexOutOfRangeException();
            Array[Index] = Obj;
        }

        /// <summary>
        /// 获取元素
        /// </summary>
        private T Get(in int Index)
        {
            if (Index >= Offset || Index < 0)
                throw new IndexOutOfRangeException();
            else return Array[Index];
        }

        /// <summary>
        /// 修改元素
        /// </summary>
        private void Set(T Obj, in long Index)
        {
            if (Index >= Offset || Index < 0)
                throw new IndexOutOfRangeException();
            else Array[Index] = Obj;
        }

        /// <summary>
        /// 获取元素
        /// </summary>
        private T Get(in long Index)
        {
            if (Index >= Offset || Index < 0)
                throw new IndexOutOfRangeException();
            return Array[Index];
        }
    }

    /// <summary>
    /// 基础方法
    /// </summary>
    public partial class BufferArray<T>
    {
        #region Get

        /// <summary>
        /// 获取最后一个元素
        /// </summary>
        public T GetLast()
        {
            return Get(Offset - 1);
        }

        /// <summary>
        /// 获取第一个元素
        /// </summary>
        public T GetFirst()
        {
            return Get(0);
        }

        #endregion

        #region Add

        /// <summary>
        /// 添加
        /// </summary>
        public void Add(T Obj)
        {
            EnsureRoom(1);
            Array[Offset++] = Obj;
        }

        /// <summary>
        /// 添加
        /// </summary>
        public void Add(T Obj, in int count)
        {
            for (var i = 0; i < count; i++)
                Add(Obj);
        }

        /// <summary>
        /// 添加
        /// </summary>
        public void Add(params T[] Objs)
        {
            // 如果为负数 则说明剩余长度不够 如果为正数 说明长度足以容纳
            EnsureRoom(Objs.Length);
            foreach (var item in Objs)
                Array[Offset++] = item;
        }

        /// <summary>
        /// 添加
        /// </summary>
        public void Add<R>(R Objs) where R : IList<T>, IEnumerable<T>
        {
            // 如果为负数 则说明剩余长度不够 如果为正数 说明长度足以容纳
            if (Objs == null) throw new ArgumentNullException($"Buffer Array Insert Obj is null!");

            if (ReferenceEquals(this, Objs)) { Add(ToArray()); return; }
            EnsureRoom(Objs.Count);
            foreach (var item in Objs)
                Array[Offset++] = item;
        }

        /// <summary>
        /// 添加指定元素
        /// </summary>
        /// <param name="item">元素</param>
        public void AddFirst(T item)
        {
            Insert(0, item);
        }

        #endregion

        #region Insert

        /// <summary>
        /// 插入
        /// </summary>
        public void Insert(int Index, T Obj)
        {
            if (Index > Offset || Index < 0) throw new IndexOutOfRangeException($"Buffer Array Insert Index Out of!");
            EnsureRoom(1);
            System.Array.Copy(Array, Index, Array, Index + 1, Offset - Index);
            Offset++;
            Array[Index] = Obj;
        }

        /// <summary>
        /// 插入
        /// </summary>
        public void Insert(int Index, params T[] Obj)
        {
            if (Index > Offset || Index < 0) throw new IndexOutOfRangeException($"Buffer Array Insert Index Out of!");
            if (Obj == null) throw new ArgumentNullException(nameof(Obj));
            EnsureRoom(Obj.Length);
            System.Array.Copy(Array, Index, Array, Index + Obj.Length, Offset - Index);
            System.Array.Copy(Obj, 0, Array, Index, Obj.Length);
            Offset += Obj.Length;
        }

        /// <summary>
        /// 插入
        /// </summary>
        public void Insert<R>(int Index, R Obj) where R : IList<T>, IEnumerable<T>
        {
            if (Index > Offset || Index < 0) throw new IndexOutOfRangeException($"Buffer Array Insert Index Out of!");
            if (Obj == null) throw new ArgumentNullException($"Buffer Array Insert Obj is null!");

            var values = new T[Obj.Count];
            Obj.CopyTo(values, 0);
            Insert(Index, values);
        }

        #endregion

        #region IndexOf

        /// <summary>
        /// 查找指定元素在第几位
        /// </summary>
        public int IndexOf(T Obj)
        {
            return IndexOf(Obj, 0);
        }

        /// <summary>
        /// 获取指定值下标 从元素第几个开始查找
        /// </summary>
        private int IndexOf(T Obj, int offset)
        {
            return System.Array.IndexOf(Array, Obj, offset, Offset - offset);
        }

        #endregion

        #region Remove

        /// <summary>
        /// 移除指定元素
        /// </summary>
        public bool Remove(T Obj)
        {
            int i = IndexOf(Obj, 0);
            if (i < 0) return false;
            RemoveAt(i);
            return true;
        }

        /// <summary>
        /// 移除指定下标元素
        /// </summary>
        public T RemoveAt(int Index)
        {
            if (Index >= Offset || Index < 0) return default;
            T removed = Array[Index];
            System.Array.Copy(Array, Index + 1, Array, Index, Offset - Index - 1);
            Array[--Offset] = default;
            return removed;
        }

        /// <summary>
        /// 移除指定下标元素
        /// </summary>
        void IList<T>.RemoveAt(int Index)
        {
            if ((uint)Index >= (uint)Offset) throw new ArgumentOutOfRangeException(nameof(Index));
            RemoveAt(Index);
        }

        /// <summary>
        /// 移除第一个
        /// </summary>
        public T RemoveFirst()
        {
            return RemoveAt(0);
        }

        /// <summary>
        /// 移除最后一个
        /// </summary>
        public T RemoveLast()
        {
            return RemoveAt(Offset - 1);
        }

        #endregion
    }
}