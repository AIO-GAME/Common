#region

using System;
using System.Collections.Generic;

#endregion

namespace AIO
{
    /// <summary>
    /// 缓冲流
    /// </summary>
    public partial class Buffer<T> : Buffer
    where T : struct
    {
        /// <summary>
        /// 构建一个指定容量的Buffer
        /// </summary>
        protected Buffer(int capacity = CAPACITY) { Arrays = new T[capacity < 8 ? 8 : capacity]; }
        //
        // /// <summary>
        // /// 构建一个指定数据的ByteBuffer
        // /// </summary>
        // protected Buffer(T[] bytes)
        // {
        //     if (bytes == null || bytes.Length == 0)
        //     {
        //         Arrays = new T[CAPACITY];
        //         WriteIndex = 0;
        //     }
        //     else
        //     {
        //         WriteIndex = bytes.Length;
        //         Arrays = new T[WriteIndex];
        //         Array.ConstrainedCopy(bytes, 0, Arrays, 0, WriteIndex);
        //     }
        //
        //     ReadIndex = 0;
        // }

        /// <summary>
        /// 构建一个指定数据的ByteBuffer
        /// </summary>
        public Buffer(T[] bytes, int index = 0, int count = 0)
        {
            bytes = bytes ?? Array.Empty<T>();
            if ((uint)index > (uint)bytes.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (count == 0) count = bytes.Length - index;
            if ((uint)count > (uint)(bytes.Length - index)) throw new ArgumentOutOfRangeException(nameof(count));
            Arrays = new T[count == 0 ? CAPACITY : count];
            Array.Copy(bytes, index, Arrays, 0, count);
            WriteIndex = count;
        }

        /// <summary>
        /// 数据缓存
        /// </summary>
        internal T[] Arrays { get; set; }

        /// <summary> 
        /// 数据缓存:容量
        /// </summary>
        public override int Capacity
        {
            get => Arrays.Length;
            protected set
            {
                var c = Arrays.Length;
                if (value > c)
                {
                    // 每次扩大一倍 +1是防止i=0导致死循环
                    while (c < value) c = c >= int.MaxValue / 2 ? value : (c << 1) + 1;
                    var newArray        = new T[c];
                    Array.ConstrainedCopy(Arrays, 0, newArray, 0, WriteIndex);
                    Arrays = newArray;
                }
            }
        }

        /// <summary>
        /// Is the buffer empty?
        /// </summary>
        public bool IsEmpty => Count == 0;

        /// <summary>
        /// 自动扩容一杯
        /// </summary>
        /// <remarks>Reserve the buffer of the given capacity</remarks>
        public void Reserve() { Capacity = checked(Arrays.Length * 2); }

        /// <summary>
        /// 自动扩容
        /// </summary>
        /// <remarks>Reserve the buffer of the given capacity</remarks>
        public void Reserve(int capacity) { Capacity = capacity; }

        /// <summary> 
        /// 获取有效字节数组
        /// </summary>
        public virtual T[] ToArray()
        {
            var Len = WriteIndex - ReadIndex;
            if (Len <= 0) return Array.Empty<T>();
            var bytes = new T[Len];
            Array.ConstrainedCopy(Arrays, ReadIndex, bytes, 0, Len);
            return bytes;
        }

        /// <summary> 
        /// 将指定字节缓冲区数据写入当前缓存区
        /// </summary>
        public virtual void Write(Buffer<T> data) { Write(data.ToArray()); }

        /// <summary> 
        /// 将指定字节缓冲区数据写入当前缓存区
        /// </summary>
        public virtual void Write(ICollection<T> bytes) { Write(bytes, 0, bytes.Count); }

        /// <summary>
        /// 写入byte数组(从position开始写入len个)
        /// </summary>
        public virtual void Write(IList<T> bytes, int pos, int len)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            ValidateSlice(bytes.Count, pos, len);
            Capacity = checked(WriteIndex + len);
            if (bytes is T[] array) Array.Copy(array, pos, Arrays, WriteIndex, len);
            else for (var i = 0; i < len; i++) Arrays[WriteIndex + i] = bytes[pos + i];
            WriteIndex += len;
        }

        private static void ValidateSlice(int length, int pos, int len)
        {
            if ((uint)pos > (uint)length) throw new ArgumentOutOfRangeException(nameof(pos));
            if ((uint)len > (uint)(length - pos)) throw new ArgumentOutOfRangeException(nameof(len));
        }

        /// <summary>
        /// 写入byte数组(从position开始写入len个)
        /// </summary>
        public virtual void Write(ICollection<T> bytes, int pos, int len)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes is IList<T> list) { Write(list, pos, len); return; }
            ValidateSlice(bytes.Count, pos, len);
            Capacity = checked(WriteIndex + len);
            int copied = 0;
            foreach (var item in bytes)
            {
                if (copied == len) break;
                if (pos-- > 0) continue;
                Arrays[WriteIndex + copied++] = item;
            }
            WriteIndex += copied;
        }
    }
}
