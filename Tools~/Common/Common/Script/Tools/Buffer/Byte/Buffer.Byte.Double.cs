using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AIO
{
    partial class BufferByte : IReadDouble, IWriteDouble
    {
        /// <inheritdoc/> 
        public double ReadDouble(bool reverse = false) { return WrittenBytes.GetDouble(ref ReadIndex, true, reverse); }

        /// <inheritdoc/>
        public void WriteDouble(double value, bool reverse = false)
        {
            var bytes = Encoding.UTF8.GetBytes(value.ToString(NumberFormatInfo.CurrentInfo));
            WriteByteArray(bytes, reverse);
        }

        /// <inheritdoc/>
        public double[] ReadDoubleArray(bool reverse = false)
        {
            var len = ReadArrayCount();
            if (len < 0) return null;
            var doubles = new double[len];
            for (var i = 0; i < len; i++)
            {
                var bytes = WrittenBytes.GetByteArray(ref ReadIndex, reverse);
                doubles[i] = double.Parse(Encoding.UTF8.GetString(bytes), NumberFormatInfo.CurrentInfo);
            }

            return doubles;
        }

        /// <inheritdoc/>
        public void WriteDoubleArray(ICollection<double> value, bool reverse = false)
        {
            if (value == null) { WriteLen(-1); return; }
            WriteLen(value.Count);
            foreach (var item in value)
            {
                var bytes = Encoding.UTF8.GetBytes(item.ToString(NumberFormatInfo.CurrentInfo));
                WriteByteArray(bytes, reverse);
            }
        }
    }
}