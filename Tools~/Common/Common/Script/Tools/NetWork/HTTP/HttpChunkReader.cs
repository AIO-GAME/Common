using System;

namespace AIO.Net
{
    // Keep the wire bytes for forwarding/TRACE and expose only decoded payload as Body.
    internal sealed class HttpChunkReader
    {
        private enum State { Size, Data, DataCr, DataLf, Trailers }
        internal const int MaxMetadata = 4 * 1024 * 1024;
        private const int MaxLine = 8192;
        private readonly int maxBody;
        private State state;
        private int remaining, metadata, lineBytes;
        internal int Count { get; private set; }
        internal bool Invalid { get; private set; }

        internal HttpChunkReader(int maxBody) { this.maxBody = maxBody; }

        // Only validated payload contributes to Count. Walk the retained wire on demand,
        // including the bytes received so far if an error callback inspects a partial body.
        internal byte[] GetBody(NetBuffer wire, int start)
        {
            if (Count == 0) return Array.Empty<byte>();
            var result = new byte[Count];
            for (int dest = 0; dest < Count;)
            {
                int lf = Array.IndexOf(wire.Arrays, (byte)'\n', start, wire.Count - start);
                if (!ReadSize(wire, start, lf - 1, maxBody, out int length) || length == 0)
                    throw new InvalidOperationException("Invalid stored chunk size.");
                int n = Math.Min(length, Count - dest);
                Array.Copy(wire.Arrays, lf + 1, result, dest, n);
                dest += n;
                start = lf + 1 + n + 2;
            }
            return result;
        }

        internal bool Read(NetBuffer wire, byte[] input, ref int offset, int end)
        {
            while (offset < end)
            {
                if (state == State.Data)
                {
                    int n = Math.Min(remaining, end - offset);
                    wire.Write(input, offset, n);
                    Count += n;
                    remaining -= n;
                    offset += n;
                    if (remaining == 0) state = State.DataCr;
                    continue;
                }

                byte b = input[offset++];
                if (++metadata > MaxMetadata) return Fail();
                wire.Write(b);
                if (state == State.DataCr || state == State.DataLf)
                {
                    if (state == State.DataCr && b == '\r') state = State.DataLf;
                    else if (state == State.DataLf && b == '\n') state = State.Size;
                    else return Fail();
                    continue;
                }

                if (++lineBytes > MaxLine) return Fail();
                if (b != '\n') continue;
                int start = wire.Count - lineBytes;
                int stop = wire.Count - 2;
                lineBytes = 0;
                if (stop < start || wire[stop] != '\r') return Fail();
                if (state == State.Trailers)
                {
                    if (start == stop) return true;
                    if (!HttpFraming.ReadField(wire, ref start, out var name, out _, out _) || start != wire.Count ||
                        name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase)) return Fail();
                }
                else
                {
                    if (!ReadSize(wire, start, stop, maxBody - Count, out remaining)) return Fail();
                    state = remaining == 0 ? State.Trailers : State.Data;
                }
            }
            return false;
        }

        private bool Fail()
        {
            Invalid = true;
            return false;
        }

        private static bool ReadSize(NetBuffer wire, int start, int stop, int limit, out int size)
        {
            int i = start;
            size = 0;
            for (; i < stop; i++)
            {
                int c = wire[i];
                int digit;
                if (c >= '0' && c <= '9') digit = c - '0';
                else if ((c | 32) >= 'a' && (c | 32) <= 'f') digit = (c | 32) - 'a' + 10;
                else break;
                if (size > limit / 16) return false;
                size = size * 16 + digit;
                if (size > limit) return false;
            }
            if (i == start) return false;
            while (i < stop && (wire[i] == ' ' || wire[i] == '\t')) i++;
            if (i < stop && wire[i++] != ';') return false;
            for (; i < stop; i++)
                if ((wire[i] < 32 && wire[i] != '\t') || wire[i] == 127) return false;
            return true;
        }
    }
}
