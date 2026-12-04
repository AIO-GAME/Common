#region

using System.Collections.Generic;

#endregion

namespace AIO
{
    partial class BufferByte : IWriteUInt16, IReadUInt16
    {
        #region IReadData Members

        /// <inheritdoc/> 
        public ushort ReadUInt16(bool reverse = false)
        {
            return Arrays.GetUInt16(ref ReadIndex, reverse);
        }

        /// <inheritdoc/> 
        public ushort[] ReadUInt16Array(bool reverse = false)
        {
            return WrittenBytes.GetUInt16Array(ref ReadIndex, reverse);
        }

        #endregion

        #region IWriteData Members

        /// <inheritdoc/> 
        public void WriteUInt16(ushort value, bool reverse = false)
        {
            AutomaticExpansion(2);
            Arrays.SetUInt16(ref WriteIndex, value, reverse);
        }

        /// <inheritdoc/> 
        public void WriteUInt16Array(ICollection<ushort> value, bool reverse = false)
        {
            if (value == null) { WriteLen(-1); return; }
            WriteLen(value.Count);
            AutomaticExpansion(value.Count * 2);
            foreach (var item in value) Arrays.SetUInt16(ref WriteIndex, item, reverse);
        }

        #endregion
    }
}