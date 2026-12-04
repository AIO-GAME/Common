using System;

namespace AIO.Net
{
    internal static class HttpFraming
    {
        internal static void ValidateSlice(byte[] buffer, long offset, long size)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0 || offset > buffer.Length) throw new ArgumentOutOfRangeException(nameof(offset));
            if (size < 0 || size > buffer.Length - offset) throw new ArgumentOutOfRangeException(nameof(size));
        }

        internal static int SendAll(byte[] buffer, int offset, int size, Func<byte[], int, int, long> write,
                                    Func<bool> disconnect)
        {
            int sent = 0, window = size;
            try
            {
                while (sent < size)
                {
                    int count = Math.Min(window, size - sent);
                    long n = write(buffer, offset + sent, count);
                    if (n == 0) break;
                    if (n < 0 || n > count) throw new InvalidOperationException("Invalid transport byte count.");
                    sent += (int)n;
                    // Avoid copying the full remaining session buffer after a short write.
                    if (n < count) window = (int)n;
                    else if (window < size - sent) window = (int)Math.Min(2L * window, size - sent);
                }
            }
            catch
            {
                // A transport or its sent callback may throw after bytes reached the peer.
                disconnect();
                throw;
            }
            if (sent > 0 && sent < size) disconnect();
            return sent;
        }

        // Stop at the first complete header, including when its terminator spans reads.
        internal static bool ReadHeader(NetBuffer cache, byte[] buffer, ref int offset, int end, int maxBytes)
        {
            end = offset + Math.Min(end - offset, maxBytes - cache.Count);
            while (offset < end)
            {
                int lf = Array.IndexOf(buffer, (byte)'\n', offset, end - offset);
                int next = lf < 0 ? end : lf + 1;
                cache.Write(buffer, offset, next - offset);
                offset = next;
                int n = cache.Count;
                if (lf >= 0 && n >= 4 && cache[n - 4] == '\r' && cache[n - 3] == '\n' && cache[n - 2] == '\r')
                    return true;
            }
            return false;
        }

        internal static bool ReadField(NetBuffer cache, ref int index, out string name, out int valueIndex, out int valueSize)
        {
            int start = index;
            name = null;
            valueIndex = valueSize = 0;
            while (index < cache.Count && cache[index] > ' ' && cache[index] < 127 && cache[index] != ':') index++;
            if (index == start || index >= cache.Count || cache[index] != ':') return false;
            name = cache.ExtractString(start, index - start);
            index++;
            while (index < cache.Count && (cache[index] == ' ' || cache[index] == '\t')) index++;
            valueIndex = index;
            while (index < cache.Count && cache[index] != '\r' && cache[index] != '\n') index++;
            valueSize = index - valueIndex;
            if (index + 1 >= cache.Count || cache[index] != '\r' || cache[index + 1] != '\n') return false;
            index += 2;
            return true;
        }

        internal static bool ReadLength(string value, ref long? length)
        {
            value = value.TrimEnd(' ', '\t');
            if (value.Length == 0) return false;
            long parsed = 0;
            foreach (char c in value)
            {
                int digit = c - '0';
                if (digit < 0 || digit > 9 || parsed > (long.MaxValue - digit) / 10) return false;
                parsed = parsed * 10 + digit;
            }
            if (length.HasValue && length != parsed) return false;
            length = parsed;
            return true;
        }
    }
}
