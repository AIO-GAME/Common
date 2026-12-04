#region

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

#endregion

namespace AIO
{
    /// <summary>
    /// 闭环数据流
    /// </summary>
    /// 参考链接
    /// <see>
    ///     <cref>https://ifeve.com/dissecting-disruptor-whats-so-special/</cref>
    /// </see>
    public sealed class BufferRing<T> : Buffer<T>
    where T : struct
    {
        /// <summary>
        /// 存储队列 该队列专门存储数据作为对象池
        /// </summary>
        private static readonly ConcurrentDictionary<int, ConcurrentQueue<T[]>> FreedDic =
            new ConcurrentDictionary<int, ConcurrentQueue<T[]>>();

        /// <summary>
        /// 读写队列 该队列专门处理数据读写
        /// </summary>
        private readonly Queue<T[]> UsedDic;
        private readonly ConcurrentQueue<T[]> freeSegments;

        /// <summary>
        /// 构造函数
        /// </summary>
        public BufferRing(int capacity = 4096)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            UsedDic = new Queue<T[]>();
            freeSegments = FreedDic.GetOrAdd(capacity, _ => new ConcurrentQueue<T[]>());
            Capacity = capacity;
            AddLast();
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        public BufferRing(IList<T> buffer, int capacity = 4096) : this(capacity)
        {
            Write(buffer);
        }

        /// <summary>
        /// 容量
        /// </summary>
        public override int Capacity
        {
            get => segmentSize;
            protected set
            {
                if (segmentSize != 0 && value != segmentSize)
                    throw new NotSupportedException("Ring segment size is fixed.");
                segmentSize = value;
            }
        }
        private int segmentSize;

        public override void Skip(int count)
        {
            ValidateRange(Count, 0, count);
            while (count > 0)
            {
                var length = Math.Min(count, Capacity - ReadIndex);
                ReadOffset += length;
                count -= length;
            }
        }

        /// <summary>
        /// 第一个读取的数组长度 队列最上面的数据数组
        /// </summary>
        public T[] First
        {
            get
            {
                if (UsedDic.Count == 0)
                    AddLast();
                return UsedDic.Peek();
            }
        }

        /// <summary>
        /// 最后读取的数组长度 队列最下面的数据数组
        /// </summary>
        public T[] Last
        {
            get
            {
                if (UsedDic.Count == 0)
                    AddLast();
                return Arrays;
            }
        }

        /// <summary>
        /// 当前可读取数据长度
        /// </summary>
        public override int Count
        {
            get
            {
                if (UsedDic.Count == 0) return 0;
                return (UsedDic.Count - 1) * Capacity + WriteIndex - ReadIndex;
            }
        }

        /// <summary>
        /// 缓存写入进度: 当前首位
        /// </summary>
        public override int WriteOffset
        {
            get => WriteIndex;
            set
            {
                if (value < 0 || value > Capacity || (UsedDic.Count <= 1 && value < ReadIndex))
                    throw new ArgumentOutOfRangeException(nameof(value));
                if (UsedDic.Count == 0) AddLast();
                WriteIndex = value;
            }
        }

        /// <summary> 返回:有效字节数组 </summary>
        public override T[] ToArray()
        {
            var bytes = new T[Count];
            int destination = 0, offset = ReadIndex;
            foreach (var segment in UsedDic)
            {
                var length = Math.Min(Capacity - offset, bytes.Length - destination);
                Array.Copy(segment, offset, bytes, destination, length);
                destination += length;
                offset = 0;
            }
            return bytes;
        }

        /// <summary>
        /// 添加 读写数据数组 进入 读写队列
        /// </summary>
        internal void AddLast()
        {
            if (!freeSegments.TryDequeue(out var segment)) segment = new T[Capacity];
            UsedDic.Enqueue(segment);
            Arrays = segment;
            WriteIndex = 0;
        }

        /// <summary>
        /// 移除最上层的数据 添加进入到对象池
        /// </summary>
        internal void RemoveFirst()
        {
            var segment = UsedDic.Dequeue();
            Array.Clear(segment, 0, segment.Length);
            freeSegments.Enqueue(segment);
            if (UsedDic.Count == 0)
            {
                Arrays = null;
                WriteIndex = 0;
            }
            ReadIndex = 0;
        }

        /// <summary>
        /// 读取
        /// </summary>
        public int Read(T[] buffer)
        {
            return Read(buffer, 0, buffer.Length);
        }

        /// <summary>
        /// 读取
        /// </summary>
        public T[] Read(int count)
        {
            var Buffer = new T[count];
            Read(Buffer, 0, count);
            return Buffer;
        }

        /// <summary>
        /// 读取
        /// </summary>
        /// <param name="Buffer">字节数组</param>
        /// <param name="Offset">开始值 偏移量</param>
        /// <param name="count">读取长度</param>
        /// <returns>实际读取长度</returns>
        public int Read(T[] Buffer, int Offset, int count)
        {
            if (Buffer == null) throw new ArgumentNullException(nameof(Buffer));
            ValidateRange(Buffer.Length, Offset, count);

            var length = Count;
            // 传入读取长度 比 存储容量小的时候 则默认读取 存储容量的最大值 并将实际读取长度返回
            if (length < count) count = length;

            var alreadyCopyCount = 0;
            // 拷贝的长度 小余 实际读取长度 则继续拷贝
            while (alreadyCopyCount < count)
            {
                // 剩余拷贝长度
                var n = count - alreadyCopyCount;
                if (Capacity - ReadIndex > n)
                {
                    // 队列数组剩余容量 大于 实际需要拷贝长度 则正常拷贝
                    Array.Copy(First, ReadIndex, Buffer, alreadyCopyCount + Offset, n);
                    ReadIndex        += n;
                    alreadyCopyCount += n;
                }
                else
                {
                    // 队列数组剩余容量不足 则先把剩余数组数据拷贝 再重置读写开始位置 最后让处理数据队列 mUsed 出列一个
                    Array.Copy(First, ReadIndex, Buffer, alreadyCopyCount + Offset, Capacity - ReadIndex);
                    alreadyCopyCount += Capacity - ReadIndex;
                    RemoveFirst();
                }
            }

            return count;
        }

        /// <inheritdoc />
        public override void Write(ICollection<T> buffer)
        {
            if (buffer == null) return;
            Write(buffer, 0, buffer.Count);
        }

        /// <inheritdoc />
        public override void Write(IList<T> buffer, int offset, int count)
        {
            if (buffer == null) return;
            if (buffer is Buffer<T> source) buffer = source.ToArray();
            ValidateRange(buffer.Count, offset, count);
            while (count > 0)
            {
                if (UsedDic.Count == 0 || WriteIndex == Capacity) AddLast();
                var length = Math.Min(Capacity - WriteIndex, count);
                for (var i = 0; i < length; i++) Arrays[WriteIndex + i] = buffer[offset + i];
                WriteIndex += length;
                offset += length;
                count -= length;
            }
        }

        private static void ValidateRange(int length, int offset, int count)
        {
            if (offset < 0 || offset > length) throw new ArgumentOutOfRangeException(nameof(offset));
            if (count < 0 || count > length - offset) throw new ArgumentOutOfRangeException(nameof(count));
        }

        public override void Write(ICollection<T> bytes, int pos, int len)
        {
            if (bytes == null) return;
            if (bytes is IList<T> list && !(bytes is Buffer<T>))
            {
                Write(list, pos, len);
                return;
            }
            ValidateRange(bytes.Count, pos, len);
            if (len == 0) return;
            var source = bytes is Buffer<T> buffer ? buffer.ToArray() : new List<T>(bytes).ToArray();
            Write(source, pos, len);
        }

        public override int ReadOffset
        {
            get => ReadIndex;
            set
            {
                var limit = UsedDic.Count > 1 ? Capacity : WriteIndex;
                if (value < 0 || value > limit) throw new ArgumentOutOfRangeException(nameof(value));
                ReadIndex = value;
                if (value == Capacity) RemoveFirst();
            }
        }

        private T[] Locate(int index, out int offset)
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            offset = ReadIndex;
            foreach (var segment in UsedDic)
            {
                if (index < Capacity - offset)
                {
                    offset += index;
                    return segment;
                }
                index -= Capacity - offset;
                offset = 0;
            }
            throw new InvalidOperationException();
        }

        public override T this[int index]
        {
            get { var segment = Locate(index, out var offset); return segment[offset]; }
            set { var segment = Locate(index, out var offset); segment[offset] = value; }
        }

        public override void Add(T item)
        {
            if (UsedDic.Count == 0 || WriteIndex == Capacity) AddLast();
            Arrays[WriteIndex++] = item;
        }

        public override IEnumerator<T> GetEnumerator()
        {
            int remaining = Count, start = ReadIndex;
            foreach (var segment in UsedDic)
            {
                var length = Math.Min(remaining, Capacity - start);
                for (var i = 0; i < length; i++) yield return segment[start + i];
                remaining -= length;
                start = 0;
            }
        }

        public override int IndexOf(T item)
        {
            var index = 0;
            foreach (var element in this)
            {
                if (EqualityComparer<T>.Default.Equals(element, item)) return index;
                index++;
            }
            return -1;
        }

        public override bool Contains(T item) => IndexOf(item) >= 0;
        public override void CopyTo(T[] array, int arrayIndex) => ToArray().CopyTo(array, arrayIndex);
        public override object Clone() => new BufferRing<T>(ToArray(), Capacity);

        public override void Insert(int index, T item)
        {
            if (index == Count) { Add(item); return; }
            var items = new List<T>(ToArray());
            items.Insert(index, item);
            Clear();
            Write(items);
        }

        public override void RemoveAt(int index)
        {
            if (index == 0 && Count > 0) { Skip(1); return; }
            var items = new List<T>(ToArray());
            items.RemoveAt(index);
            Clear();
            Write(items);
        }

        public override bool Remove(T item)
        {
            var index = IndexOf(item);
            if (index < 0) return false;
            RemoveAt(index);
            return true;
        }

        /// <inheritdoc />
        public override void Clear()
        {
            while (UsedDic.Count > 0)
                RemoveFirst();
            AddLast();
        }

        /// <summary>
        /// 判断Last数组是否满
        /// </summary>
        public void IsLastFull()
        {
            if (WriteIndex == Capacity)
                AddLast();
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            while (UsedDic.Count > 0)
                RemoveFirst();
        }
    }
}