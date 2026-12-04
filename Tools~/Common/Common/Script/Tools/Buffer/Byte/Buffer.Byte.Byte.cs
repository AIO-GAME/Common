#region

using System.Collections.Generic;

#endregion

namespace AIO
{
    partial class BufferByte : IWriteByte, IReadByte
    {
        /// <inheritdoc/> 
        public byte ReadByte() => Arrays[ReadIndex++];

        /// <inheritdoc/> 
        public void WriteByte(byte value)
        {
            AutomaticExpansion(1);
            Arrays[WriteIndex++] = value;
        }

        /// <inheritdoc/>
        public byte[] ReadByteArray(bool reverse = false)
        {
            int next = ReadIndex;
            int length = LengthPrefix.Read(Arrays, ref next, WriteIndex);
            if (length < 0) { ReadIndex = next; return null; }
            if (length > WriteIndex - next) throw new System.IO.EndOfStreamException();
            var value = new byte[length];
            System.Array.Copy(Arrays, next, value, 0, length);
            if (!reverse) System.Array.Reverse(value);
            ReadIndex = next + length;
            return value;
        }

        /// <inheritdoc/> 
        public void WriteByteArray(ICollection<byte> value, bool reverse = false)
        {
            if (value == null) { WriteLen(-1); return; }
            WriteLen(value.Count);
            AutomaticExpansion(value.Count);
            if (reverse)
            {
                var j                                   = WriteIndex;
                foreach (var item in value) Arrays[j++] = item;
            }
            else
            {
                var j                                   = WriteIndex + value.Count - 1;
                foreach (var item in value) Arrays[j--] = item;
            }

            WriteIndex += value.Count;
        }
    }
}