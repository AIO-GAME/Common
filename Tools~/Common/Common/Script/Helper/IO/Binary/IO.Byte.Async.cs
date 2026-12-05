#region

using System;
using System.IO;
using System.Threading.Tasks;

#endregion

namespace AIO
{
    public partial class AHelper
    {
        #region Nested type: IO

        public partial class IO
        {
            /// <summary>
            /// 异步 加载 Byte Array
            /// </summary>
            /// <param name="path">路径</param>
            public static async Task<byte[]> ReadByteArrayAsync(string path)
            {
                return await ReadAsync(path);
            }

            /// <summary>
            /// 异步 写入数据
            /// </summary>
            public static async Task<bool> WriteByteArrayAsync(
                string path,
                byte[] bytes,
                bool coded = false,
                bool concat = false)
            {
                var data = coded ? EncodeBytes(bytes) : bytes;
                return await WriteAsync(path, data, 0, data.Length, concat).ConfigureAwait(false);
            }

            /// <summary>
            /// 异步写入 将指定数据从offset开始写入length长度到文件中,是否追加到文件尾
            /// </summary>
            /// <param name="path">路径</param>
            /// <param name="bytes">内容</param>
            /// <param name="offset">写入内容位置</param>
            /// <param name="length">长度</param>
            /// <param name="concat">true:拼接 | false:覆盖</param>
            /// <param name="bufferSize">缓冲区大小</param>
            public static async Task<bool> WriteAsync(
                string path,
                byte[] bytes,
                int offset,
                int length,
                bool concat,
                int bufferSize = 4096)
            {
                try
                {
                    ValidateWriteSlice(bytes, offset, length);
                    using (var output = new FileWrite(path, concat, bufferSize, true))
                    {
                        await output.Stream.WriteAsync(bytes, offset, length).ConfigureAwait(false);
                        output.Commit();
                    }
                    return true;
                }
                catch (Exception e)
                {
                    throw new IOException($"Error writing to file '{path}': {e.Message}", e);
                }
            }

            /// <summary>
            /// 异步写入 将指定数据从offset开始写入length长度到文件中,是否追加到文件尾
            /// </summary>
            /// <param name="path">路径</param>
            /// <param name="stream">内容</param>
            /// <param name="concat">true:拼接 | false:覆盖</param>
            /// <param name="bufferSize">缓冲区大小</param>
            public static async Task<bool> WriteAsync(
                string path,
                Stream stream,
                bool concat,
                int bufferSize = 4096)
            {
                try
                {
                    if (stream == null) throw new ArgumentNullException(nameof(stream));
                    if (!stream.CanRead) throw new ArgumentException("Stream must be readable.", nameof(stream));
                    if (stream.CanSeek) stream.Seek(0, SeekOrigin.Begin);
                    using (var output = new FileWrite(path, concat, bufferSize, true))
                    {
                        await stream.CopyToAsync(output.Stream, bufferSize).ConfigureAwait(false);
                        output.Commit();
                    }
                    return true;
                }
                catch (Exception e)
                {
                    throw new IOException($"Error writing to file '{path}': {e.Message}", e);
                }
            }

            /// <summary>
            /// 异步读取
            /// </summary>
            /// <param name="path">路径</param>
            /// <param name="bufferSize">缓冲区大小</param>
            public static async Task<byte[]> ReadAsync(string path, int bufferSize = 4096)
            {
                if (!ExistsFile(path)) return Array.Empty<byte>();
                try
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                               FileShare.ReadWrite | FileShare.Delete | FileShare.Inheritable, bufferSize, true))
                    {
                        var bytes = new byte[checked((int)stream.Length)];
                        int offset = 0;
                        while (offset < bytes.Length)
                        {
                            int count = System.Math.Min(bufferSize, bytes.Length - offset);
                            int read = await stream.ReadAsync(bytes, offset, count).ConfigureAwait(false);
                            if (read == 0)
                            {
                                Array.Resize(ref bytes, offset);
                                break;
                            }
                            offset += read;
                        }
                        return bytes;
                    }
                }
                catch (Exception ioEx)
                {
                    throw new IOException($"Error reading file '{path}': {ioEx.Message}", ioEx);
                }
            }
        }

        #endregion
    }
}