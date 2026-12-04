using System;

namespace AIO.Net
{
    /// <summary>Per-message byte limits for incoming HTTP headers and decoded bodies.</summary>
    public sealed class HttpReceiveLimits
    {
        internal static readonly HttpReceiveLimits Default = new HttpReceiveLimits();

        /// <summary>Includes the start line, headers, and terminating blank line.</summary>
        public int MaxHeaderBytes { get; }

        /// <summary>Maximum payload bytes. Zero permits only empty bodies.</summary>
        public int MaxBodyBytes { get; }

        /// <summary>Largest reusable receive buffer kept after a message finishes. Zero releases every buffer.</summary>
        public int MaxRetainedBufferBytes { get; }

        /// <summary>Defaults to 64 KiB of headers and 64 MiB of payload.</summary>
        public HttpReceiveLimits(int maxHeaderBytes = 64 * 1024, int maxBodyBytes = 64 * 1024 * 1024)
            : this(maxHeaderBytes, maxBodyBytes, 256 * 1024) { }

        /// <summary>Sets message limits and the idle receive buffer budget per connection.</summary>
        public HttpReceiveLimits(int maxHeaderBytes, int maxBodyBytes, int maxRetainedBufferBytes)
        {
            // Wire headers, payload and chunk framing share one .NET Framework byte array.
            const int maxMessage = 0x7FEFFFFF - HttpChunkReader.MaxMetadata;
            if (maxHeaderBytes <= 0 || maxHeaderBytes > maxMessage)
                throw new ArgumentOutOfRangeException(nameof(maxHeaderBytes));
            if (maxBodyBytes < 0 || maxBodyBytes > maxMessage - maxHeaderBytes)
                throw new ArgumentOutOfRangeException(nameof(maxBodyBytes));
            MaxHeaderBytes = maxHeaderBytes;
            MaxBodyBytes = maxBodyBytes;
            if (maxRetainedBufferBytes < 0) throw new ArgumentOutOfRangeException(nameof(maxRetainedBufferBytes));
            MaxRetainedBufferBytes = maxRetainedBufferBytes;
        }
    }
}
