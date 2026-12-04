#region

using System.Collections.Generic;

#endregion

namespace AIO
{
    partial class BufferByte : IWriteUInt32, IReadUInt32
    {
        #region IReadData Members

        /// <inheritdoc/> 
        public uint ReadUInt32(bool reverse = false)
        {
            return Arrays.GetUInt32(ref ReadIndex, reverse);
        }

        /// <inheritdoc/> 
        public uint[] ReadUInt32Array(bool reverse = false)
        {
            return WrittenBytes.GetUInt32Array(ref ReadIndex, reverse);
        }

        #endregion

        #region IWriteData Members

        /// <inheritdoc/> 
        public void WriteUInt32(uint value, bool reverse = false)
        {
            AutomaticExpansion(4);
            Arrays.SetUInt32(ref WriteIndex, value, reverse);
        }

        /// <inheritdoc/> 
        public void WriteUInt32Array(ICollection<uint> value, bool reverse = false)
        {
            if (value == null) { WriteLen(-1); return; }
            WriteLen(value.Count);
            AutomaticExpansion(value.Count * 4);
            foreach (var item in value) Arrays.SetUInt32(ref WriteIndex, item, reverse);
        }

        #endregion
    }
}