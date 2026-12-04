#region

using System;
using System.IO;

#endregion

namespace AIO
{
    /// <summary>
    /// 扩展
    /// </summary>
    public static class RingBufferExtend
    {
        /// <summary>
        /// 读取数据流
        /// </summary>
        public static void Read(this BufferRing<byte> buffer, Stream stream, in int count)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            if (count < 0 || count > buffer.Count) throw new ArgumentOutOfRangeException(nameof(count));
            var remaining = count;
            while (remaining > 0)
            {
                var length = Math.Min(remaining, buffer.Capacity - buffer.ReadOffset);
                stream.Write(buffer.First, buffer.ReadOffset, length);
                buffer.ReadOffset += length;
                remaining -= length;
            }
        }

        /// <summary>
        /// 写入数据
        /// </summary>
        public static void Write(this BufferRing<byte> buffer, Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            while (true)
            {
                buffer.IsLastFull();
                var read = stream.Read(buffer.Last, buffer.WriteOffset, buffer.Capacity - buffer.WriteOffset);
                if (read == 0) return;
                buffer.WriteOffset += read;
            }
        }
    }
}
