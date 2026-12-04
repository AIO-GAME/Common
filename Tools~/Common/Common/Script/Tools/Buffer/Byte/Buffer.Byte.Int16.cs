#region

using System.Collections.Generic;

#endregion

namespace AIO
{
    partial class BufferByte : IWriteInt16, IReadInt16
    {
        /// <inheritdoc/> 
        public short ReadInt16(bool reverse = false) { return Arrays.GetInt16(ref ReadIndex, reverse); }

        /// <inheritdoc/> 
        public short[] ReadInt16Array(bool reverse = false) { return WrittenBytes.GetInt16Array(ref ReadIndex, reverse); }

        /// <inheritdoc/> 
        public void WriteInt16(short value, bool reverse = false)
        {
            AutomaticExpansion(2);
            Arrays.SetInt16(ref WriteIndex, value, reverse);
        }

        /// <inheritdoc/> 
        public void WriteInt16Array(ICollection<short> value, bool reverse = false)
        {
            if (value == null) { WriteLen(-1); return; }
            WriteLen(value.Count);
            AutomaticExpansion(value.Count * 2);
            foreach (var item in value) Arrays.SetInt16(ref WriteIndex, item, reverse);
        }
    }
}