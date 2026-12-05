#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

#endregion

namespace AIO
{
    /// <summary>
    /// Dynamic byte buffer
    /// </summary>
    internal class NetBuffer
    {
        internal const int MaxCapacity = 0x7FEFFFFF;

        /// <summary>
        /// Initialize a new expandable buffer with zero capacity
        /// </summary>
        public NetBuffer()
        {
            Arrays = Array.Empty<byte>();
            Count  = 0;
            Offset = 0;
        }

        /// <summary>
        /// Initialize a new expandable buffer with the given capacity
        /// </summary>
        public NetBuffer(long capacity)
        {
            if (capacity < 0 || capacity > MaxCapacity) throw new ArgumentOutOfRangeException(nameof(capacity));
            Arrays = new byte[capacity];
            Count  = 0;
            Offset = 0;
        }

        /// <summary>
        /// Initialize a new expandable buffer with the given data
        /// </summary>
        public NetBuffer(byte[] arrays)
        {
            Arrays = arrays;
            Count  = arrays.Length;
            Offset = 0;
        }

        /// <summary>
        /// Is the buffer empty?
        /// </summary>
        public bool IsEmpty => Arrays == null || Count == 0;

        /// <summary>
        /// Bytes memory buffer
        /// </summary>
        public byte[] Arrays { get; private set; }

        /// <summary>
        /// Bytes memory buffer capacity
        /// </summary>
        public int Capacity => Arrays.Length;

        /// <summary>
        /// Bytes memory buffer size
        /// </summary>
        public int Count { get; private set; }

        /// <summary>
        /// Bytes memory buffer offset
        /// </summary>
        public int Offset { get; private set; }

        /// <summary>
        /// Buffer indexer operator
        /// </summary>
        public byte this[long index]
        {
            get
            {
                if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
                return Arrays[index];
            }
        }

        #region Memory buffer methods

        /// <summary>
        /// Get a string from the current buffer
        /// </summary>
        public override string ToString()
        {
            return ExtractString(0, Count);
        }

        // Clear the current buffer and its offset
        public void Clear()
        {
            Count  = 0;
            Offset = 0;
        }

        internal void Clear(int maxRetainedBytes)
        {
            Clear();
            if (Capacity > maxRetainedBytes) Arrays = Array.Empty<byte>();
        }

        private void ValidateRange(long offset, long size)
        {
            if (offset < 0 || offset > Count) throw new ArgumentOutOfRangeException(nameof(offset));
            if (size < 0 || size > Count - offset) throw new ArgumentOutOfRangeException(nameof(size));
        }

        /// <summary>
        /// Extract the string from buffer of the given offset and size
        /// </summary>
        public string ExtractString(long offset, long size)
        {
            ValidateRange(offset, size);

            return Encoding.UTF8.GetString(Arrays, (int)offset, (int)size);
        }

        /// <summary>
        /// Remove the buffer of the given offset and size
        /// </summary>
        public void Remove(int offset, int size)
        {
            ValidateRange(offset, size);

            Array.Copy(Arrays, offset + size, Arrays, offset, Count - size - offset);
            Count -= size;
            if (Offset > offset)
                Offset -= Math.Min(size, Offset - offset);
        }

        /// <summary>
        /// Reserve the buffer of the given capacity
        /// </summary>
        public void Reserve(long capacity)
        {
            if (capacity < 0 || capacity > MaxCapacity) throw new ArgumentOutOfRangeException(nameof(capacity));

            if (capacity > Capacity)
            {
                var data = new byte[Math.Max(capacity, Math.Min(MaxCapacity, 2L * Capacity))];
                Array.Copy(Arrays, 0, data, 0, Count);
                Arrays = data;
            }
        }

        internal bool CanAppend(int size, int limit)
        {
            int maximum = limit > 0 ? Math.Min(limit, MaxCapacity) : MaxCapacity;
            return size >= 0 && size <= maximum - Count;
        }

        // Resize the current buffer
        public void Resize(int size)
        {
            Reserve(size);
            Count = size;
            if (Offset > Count)
                Offset = Count;
        }

        // Shift the current buffer offset
        public void Shift(int offset)
        {
            MoveOffset((long)Offset + offset);
        }

        // Unshift the current buffer offset
        public void Unshift(int offset)
        {
            MoveOffset((long)Offset - offset);
        }

        private void MoveOffset(long position)
        {
            if (position < 0 || position > Count) throw new ArgumentOutOfRangeException(nameof(position));
            Offset = (int)position;
        }

        #endregion

        #region Buffer I/O methods

        /// <summary>
        /// Append the single byte
        /// </summary>
        /// <param name="value">Byte value to append</param>
        /// <returns>Count of append bytes</returns>
        public long Write(byte value)
        {
            Reserve((long)Count + 1);
            Arrays[Count] =  value;
            Count         += 1;
            return 1;
        }

        /// <summary>
        /// Append the given buffer
        /// </summary>
        /// <param name="buffer">Buffer to append</param>
        /// <returns>Count of append bytes</returns>
        public long Write(byte[] buffer)
        {
            return Write(buffer, 0, buffer.Length);
        }

        /// <summary>
        /// Append the given buffer fragment
        /// </summary>
        /// <param name="buffer">Buffer to append</param>
        /// <param name="offset">Buffer offset</param>
        /// <param name="size">Buffer size</param>
        /// <returns>Count of append bytes</returns>
        public long Write(byte[] buffer, int offset, int size)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if ((uint)offset > (uint)buffer.Length) throw new ArgumentOutOfRangeException(nameof(offset));
            if ((uint)size > (uint)(buffer.Length - offset)) throw new ArgumentOutOfRangeException(nameof(size));
            Reserve((long)Count + size);
            Array.Copy(buffer, offset, Arrays, Count, size);
            Count += size;
            return size;
        }

        /// <summary>
        /// Append the given span of bytes
        /// </summary>
        /// <param name="buffer">Buffer to append as a span of bytes</param>
        /// <returns>Count of append bytes</returns>
        public long Write(ICollection<byte> buffer)
        {
            var size = buffer.Count;
            Reserve((long)Count + size);
            buffer.CopyTo(Arrays, Count);
            Count += size;
            return size;
        }

        /// <summary>
        /// Append the given buffer
        /// </summary>
        /// <param name="netBuffer">Buffer to append</param>
        /// <returns>Count of append bytes</returns>
        public long Write(NetBuffer netBuffer)
        {
            return Write(netBuffer.Arrays, 0, netBuffer.Count);
        }

        /// <summary>
        /// Append the given text in UTF-8 encoding
        /// </summary>
        /// <param name="text">Text to append</param>
        /// <returns>Count of append bytes</returns>
        public long Write(string text)
        {
            var length = Encoding.UTF8.GetMaxByteCount(text.Length);
            Reserve((long)Count + length);
            var result = Encoding.UTF8.GetBytes(text, 0, text.Length, Arrays, Count);
            Count += result;
            return result;
        }

        /// <summary>
        /// Append the given text in UTF-8 encoding
        /// </summary>
        /// <param name="text">Text to append as a span of characters</param>
        /// <returns>Count of append bytes</returns>
        public long Write(ICollection<char> text)
        {
            var length = Encoding.UTF8.GetMaxByteCount(text.Count);
            Reserve((long)Count + length);
            var result = Encoding.UTF8.GetBytes(text.ToArray(), 0, text.Count, Arrays, Count);
            Count += result;
            return result;
        }

        #endregion
    }
}
