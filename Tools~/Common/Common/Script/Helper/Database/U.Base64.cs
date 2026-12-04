#region

using System;
using System.Text;

#endregion

namespace AIO
{
    public partial class AHelper
    {
        #region Nested type: Base64

        /// <summary>
        /// Base64 文件 解析
        /// </summary>
        public class Base64
        {
            /// <summary>
            /// 序列化 未加密
            /// </summary>
            public static string SerializeData<T>(T data)
            {
                return Convert.ToBase64String(Binary.Serialize(data));
            }

            /// <summary>
            /// 序列化 未加密
            /// </summary>
            public static string SerializeData<T>(in T data)
            where T : struct
            {
                return Convert.ToBase64String(Binary.Serialize(data));
            }

            /// <summary>
            /// 序列化 未加密
            /// </summary>
            public static string Serialize(byte[] data, Base64FormattingOptions options = Base64FormattingOptions.None)
            {
                return Convert.ToBase64String(data, options);
            }

            /// <summary>
            /// 序列化 未加密
            /// </summary>
            public static string Serialize(string data, Encoding encoding = null)
            {
                return Convert.ToBase64String((encoding ?? Encoding.UTF8).GetBytes(data));
            }


            /// <summary>
            /// 反序列化 未加密
            /// </summary>
            public static T Deserialize<T>(string data)
            {
                return Binary.Deserialize<T>(Convert.FromBase64String(data));
            }
        }

        #endregion
    }
}