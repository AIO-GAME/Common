using System;
using System.Collections.Generic;
using System.IO;

namespace AIO
{
    // V1 stores the tag in the first byte, matching the IList<byte> protocol.
    internal static class LengthPrefix
    {
        internal static int Size(int value)
        {
            if (value < -1 || value > 0x1fffffff) throw new ArgumentOutOfRangeException(nameof(value));
            return value < 128 ? 1 : value < 16384 ? 2 : 4;
        }

        internal static int Width(byte tag)
        {
            if (tag >= 0x80 || tag == 0) return 1;
            if (tag >= 0x40) return 2;
            if (tag >= 0x20) return 4;
            throw new InvalidDataException("Reserved length prefix.");
        }

        internal static int Read(IList<byte> bytes, ref int index, int limit, int legacyWidth = 0)
        {
            if ((uint)index >= (uint)limit) throw new EndOfStreamException();
            int width = legacyWidth == 0 ? Width(bytes[index]) : legacyWidth;
            if (width > limit - index) throw new EndOfStreamException();
            int step = legacyWidth == 0 ? 1 : -1;
            int position = legacyWidth == 0 ? index : index + width - 1;
            byte tag = bytes[position];
            if (Width(tag) != width) throw new InvalidDataException("Length tag does not match field width.");
            int mask = width == 1 ? 0x7f : width == 2 ? 0x3f : 0x1f;
            int value = tag == 0 ? -1 : tag & mask;
            for (int i = 1; i < width; i++) value = (value << 8) | bytes[position += step];
            if (Size(value) != width) throw new InvalidDataException("Noncanonical length.");
            index += width;
            return value;
        }
    }

    partial class BufferByte : IWriteLength, IReadLength
    {
        private ArraySegment<byte> WrittenBytes => new ArraySegment<byte>(Arrays, 0, WriteIndex);

        private int ReadArrayCount()
        {
            int next = ReadIndex;
            int length = LengthPrefix.Read(Arrays, ref next, WriteIndex);
            if (length > WriteIndex - next) throw new EndOfStreamException();
            ReadIndex = next;
            return length;
        }

        public int ReadLen() => LengthPrefix.Read(Arrays, ref ReadIndex, WriteIndex);

        /// <summary>Reads a pre-V1 little-endian tagged field whose width is known from the enclosing format.</summary>
        public int ReadLegacyLength(int encodedWidth)
        {
            if (encodedWidth != 1 && encodedWidth != 2 && encodedWidth != 4)
                throw new ArgumentOutOfRangeException(nameof(encodedWidth));
            return LengthPrefix.Read(Arrays, ref ReadIndex, WriteIndex, encodedWidth);
        }

        public void WriteLen(int value)
        {
            AutomaticExpansion(LengthPrefix.Size(value));
            Arrays.SetLen(ref WriteIndex, value);
        }

        public void WriteLen(ushort value) => WriteLen((int)value);
        public void WriteLen(short value) => WriteLen((int)value);
        public void WriteLen(byte value) => WriteLen((int)value);
        public void WriteLen(sbyte value) => WriteLen((int)value);
    }
}
