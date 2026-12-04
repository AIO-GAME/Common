using System;
using System.IO;
using System.Text;

namespace AIO.Net
{
    /// <summary>Incremental reader for BufferByte.WriteString frames, one reader per connection.</summary>
    public sealed class TcpTextFrames
    {
        public const int MaxPayloadBytes = 64 * 1024;
        private readonly byte[] header = new byte[4];
        private int headerCount;
        private byte[] payload;
        private int received;

        public static BufferByte Encode(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (Encoding.UTF8.GetByteCount(text) > MaxPayloadBytes)
                throw new ArgumentOutOfRangeException(nameof(text));
            var buffer = new BufferByte();
            buffer.WriteString(text);
            return buffer;
        }

        public void Append(byte[] bytes, int offset, int count, Action<string> onMessage)
        {
            if (bytes == null || onMessage == null) throw new ArgumentNullException(bytes == null ? nameof(bytes) : nameof(onMessage));
            if ((uint)offset > (uint)bytes.Length || (uint)count > (uint)(bytes.Length - offset))
                throw new ArgumentOutOfRangeException();
            while (count > 0)
            {
                if (payload == null)
                {
                    header[headerCount++] = bytes[offset++];
                    count--;
                    if (headerCount < LengthPrefix.Width(header[0])) continue;
                    int position = 0;
                    int length = LengthPrefix.Read(header, ref position, headerCount);
                    if (length < 0 || length > MaxPayloadBytes) throw new InvalidDataException("Invalid TCP text length.");
                    headerCount = 0;
                    if (length == 0) { onMessage(string.Empty); continue; }
                    payload = new byte[length];
                }
                int n = Math.Min(count, payload.Length - received);
                Array.Copy(bytes, offset, payload, received, n);
                offset += n;
                count -= n;
                received += n;
                if (received != payload.Length) continue;
                Array.Reverse(payload);
                string text = Encoding.UTF8.GetString(payload);
                payload = null;
                received = 0;
                onMessage(text);
            }
        }

        /// <summary>Ends a connection, discards pending bytes and reports whether the last frame was complete.</summary>
        public bool Finish()
        {
            bool complete = headerCount == 0 && payload == null;
            headerCount = received = 0;
            payload = null;
            return complete;
        }
    }
}
