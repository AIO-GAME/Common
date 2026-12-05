using System;

namespace AIO.Net
{
    internal static class TcpReceiveBuffer
    {
        private static int Maximum(int limit) => limit > 0 ? Math.Min(limit, NetBuffer.MaxCapacity) : NetBuffer.MaxCapacity;

        internal static byte[] Create(int size, int limit) =>
            new byte[Math.Min(Math.Max(1, size), Maximum(limit))];

        internal static byte[] AfterRead(byte[] buffer, int received, int limit)
        {
            int maximum = Maximum(limit);
            if (buffer.Length > maximum) return new byte[maximum];
            if (received < buffer.Length || buffer.Length == maximum) return buffer;

            int next = (int)Math.Min((long)buffer.Length * 2, maximum);
            return new byte[next];
        }
    }
}
