#region

using System;
using System.IO;

#endregion

namespace AIO
{
    public partial class AHelper
    {
        #region Nested type: IO

        public partial class IO
        {
            /// <summary>
            /// 加载 Byte Array
            /// </summary>
            /// <param name="path">路径</param>
            public static byte[] ReadByteArray(string path) { return Read(path); }

            /// <summary>
            /// 写入数据
            /// </summary>
            public static bool WriteByteArray(
                string    path,
                in byte[] bytes,
                in bool   coded  = false,
                in bool   concat = false)
            {
                path = path.Replace('\\', Path.AltDirectorySeparatorChar);
                var data = coded ? EncodeBytes(bytes) : bytes;
                return Write(path, data, 0, data.Length, concat);
            }

            private static byte[] EncodeBytes(byte[] bytes)
            {
                var result = new byte[bytes.Length];
                for (int i = 0; i < bytes.Length; i++) result[i] = EncodingBitByte(bytes[i]);
                return result;
            }

            /// <summary>
            /// 将指定数据从offset开始写入length长度到文件中,是否追加到文件尾
            /// </summary>
            /// <param name="path">路径</param>
            /// <param name="bytes">内容</param>
            /// <param name="offset">写入内容位置</param>
            /// <param name="length">长度</param>
            /// <param name="concat">true:拼接 | false:覆盖</param>
            /// <param name="bufferSize">缓冲区大小</param>
            public static bool Write(
                string    path,
                in byte[] bytes,
                in int    offset,
                in int    length,
                in bool   concat,
                in int    bufferSize = 4096)
            {
                try
                {
                    ValidateWriteSlice(bytes, offset, length);
                    using (var output = new FileWrite(path, concat, bufferSize, false))
                    {
                        output.Stream.Write(bytes, offset, length);
                        output.Commit();
                    }
                    return true;
                }
                catch (Exception e)
                {
                    throw new IOException($"Error writing to file '{path}': {e.Message}", e);
                }
            }

            private static void ValidateWriteSlice(byte[] bytes, int offset, int length)
            {
                if (bytes == null) throw new ArgumentNullException(nameof(bytes));
                if ((uint)offset > (uint)bytes.Length) throw new ArgumentOutOfRangeException(nameof(offset));
                if ((uint)length > (uint)(bytes.Length - offset)) throw new ArgumentOutOfRangeException(nameof(length));
            }

            private sealed class FileWrite : IDisposable
            {
                private readonly string destination;
                private string temporary;
                internal FileStream Stream { get; }

                internal FileWrite(string path, bool append, int bufferSize, bool asynchronous)
                {
                    if (bufferSize <= 0) throw new ArgumentOutOfRangeException(nameof(bufferSize));
                    destination = Path.GetFullPath(path.Replace('\\', Path.DirectorySeparatorChar));
                    var directory = Path.GetDirectoryName(destination);
                    Directory.CreateDirectory(directory);
                    if (append)
                    {
                        Stream = new FileStream(destination, FileMode.Append, FileAccess.Write, FileShare.Read, bufferSize, asynchronous);
                        return;
                    }

                    var staged = Path.Combine(directory, ".aio-" + System.Guid.NewGuid().ToString("N") + ".tmp");
                    Stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize, asynchronous);
                    temporary = staged;
                }

                internal void Commit()
                {
                    Stream.Flush(true);
                    Stream.Dispose();
                    if (temporary == null) return;

                    if (!File.Exists(destination))
                    {
                        try
                        {
                            File.Move(temporary, destination);
                            temporary = null;
                            return;
                        }
                        catch (IOException) when (File.Exists(destination)) { }
                    }
                    File.Replace(temporary, destination, null);
                    temporary = null;
                }

                public void Dispose()
                {
                    try { Stream.Dispose(); }
                    finally { if (temporary != null) File.Delete(temporary); }
                }
            }

            /// <summary>
            /// 读取
            /// </summary>
            /// <param name="path">路径</param>
            /// <param name="bufferSize">缓冲区大小</param>
            public static Stream ReadStream(string path, in int bufferSize = 4096)
            {
                path = path.Replace('\\', Path.AltDirectorySeparatorChar);
                if (!ExistsFile(path)) return Stream.Null;
                return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete | FileShare.Inheritable, bufferSize, false);
            }

            /// <summary>
            /// 读取
            /// </summary>
            /// <param name="path">路径</param>
            /// <param name="bufferSize">缓冲区大小</param>
            public static byte[] Read(
                string path,
                in int bufferSize = 4096)
            {
                path = path.Replace('\\', Path.AltDirectorySeparatorChar);
                if (!ExistsFile(path)) return Array.Empty<byte>();
                try
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                               FileShare.ReadWrite | FileShare.Delete | FileShare.Inheritable, bufferSize, false))
                    {
                        var bytes = new byte[checked((int)stream.Length)];
                        int offset = 0;
                        while (offset < bytes.Length)
                        {
                            int count = System.Math.Min(bufferSize, bytes.Length - offset);
                            int read = stream.Read(bytes, offset, count);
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