#region

using System.Runtime.CompilerServices;
using System.Text;

#endregion

namespace AIO
{
    public partial class AHelper
    {
        #region Nested type: IO

        public partial class IO
        {
            /// <summary>
            /// 按照指定编码读取文本文件
            /// </summary>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static string ReadText(
                in string path,
                Encoding  charset = null)
            {
                return DecodeText(ReadFile(path), charset ?? Encoding.UTF8);
            }

            private static string DecodeText(byte[] bytes, Encoding encoding)
            {
                // An explicit non-UTF-8 encoding owns all input bytes.
                bool hasUtf8Bom = encoding.CodePage == Encoding.UTF8.CodePage && bytes.Length >= 3 &&
                                 bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf;
                int offset = hasUtf8Bom ? 3 : 0;
                return encoding.GetString(bytes, offset, bytes.Length - offset);
            }

            /// <summary>
            /// 将字符串按照指定编码写入文件,是否追加到文件尾
            /// </summary>
            /// <param name="path">路径</param>
            /// <param name="text">内容</param>
            /// <param name="charset">保存文本格式</param>
            /// <param name="concat">true:拼接 | false:覆盖</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static bool WriteText(
                string        path,
                StringBuilder text,
                Encoding      charset = null,
                in bool       concat  = false)
            {
                var b = (charset ?? Encoding.UTF8).GetBytes(text.ToString());
                return Write(path, b, 0, b.Length, concat);
            }

            /// <summary>
            /// 将字符串按照指定编码写入文件,是否追加到文件尾
            /// </summary>
            /// <param name="path">路径</param>
            /// <param name="text">内容</param>
            /// <param name="charset">保存文本格式</param>
            /// <param name="concat">true:拼接 | false:覆盖</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static bool WriteText(
                in string path,
                in string text,
                Encoding  charset = null,
                in bool   concat  = false)
            {
                var b = (charset ?? Encoding.UTF8).GetBytes(text);
                return Write(path, b, 0, b.Length, concat);
            }
        }

        #endregion
    }
}