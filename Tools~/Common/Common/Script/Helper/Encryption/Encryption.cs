#region

using System;
using System.Security.Cryptography;
using System.Text;

#endregion

namespace AIO
{
    public partial class AHelper
    {
        #region Nested type: Encrypt

        /// <summary>
        /// Encrypt 加密
        /// </summary>
        public class Encrypt
        {
            private Encrypt() { }

            /// <summary>
            /// HmacSHA256 单向散列函数
            /// </summary>
            /// <param name="secret">签名</param>
            /// <param name="signKey">签名字符串</param>
            /// <param name="encoding">编码</param>
            /// <returns>签名</returns>
            public static string HmacSHA256ToBase64(string secret, string signKey, Encoding encoding = null)
            {
                encoding ??= Encoding.UTF8;
                using var mac  = new HMACSHA256(encoding.GetBytes(signKey));
                var       hash = mac.ComputeHash(encoding.GetBytes(secret));
                return Convert.ToBase64String(hash);
            }

            /// <summary>
            /// HmacSHA256 单向散列函数
            /// </summary>
            /// <param name="secret">签名</param>
            /// <param name="signKey">签名字符串</param>
            /// <param name="encoding">编码</param>
            /// <returns>签名</returns>
            public static byte[] HmacSHA256(string secret, string signKey, Encoding encoding = null)
            {
                encoding ??= Encoding.UTF8;
                var       keyByte      = encoding.GetBytes(secret);
                var       messageBytes = encoding.GetBytes(signKey);
                using var mac          = new HMACSHA256(keyByte);
                return mac.ComputeHash(messageBytes);
            }
        }

        #endregion
    }

    /// <summary>
    /// Encrypt 加密
    /// </summary>
    public partial class AEncrypt
    {
        public abstract class Encryption : IEncrypt
        {
            public string Key      { get; private set; }
            public string Original { get; private set; }

            void IEncrypt.Update(string key)
            {
                if (key.Equals(Key)) return;
                Key = key;
            }

            string IEncrypt.Encrypt(string original)             => string.IsNullOrEmpty(original) ? string.Empty : Encrypt(Key, original);
            string IEncrypt.Decrypt(string original)             => string.IsNullOrEmpty(original) ? string.Empty : Decrypt(Key, original);
            string IEncrypt.Encrypt(string key, string original) => string.IsNullOrEmpty(original) ? string.Empty : Encrypt(Key = key, original);
            string IEncrypt.Decrypt(string key, string original) => string.IsNullOrEmpty(original) ? string.Empty : Decrypt(Key = key, original);

            /// <summary>
            /// 加密
            /// </summary>
            /// <param name="key">密钥</param>
            /// <param name="original">原始内容</param>
            protected abstract string Encrypt(string key, string original);

            /// <summary>
            /// 解密
            /// </summary>
            /// <param name="key">密钥</param>
            /// <param name="original">原始内容</param>
            protected abstract string Decrypt(string key, string original);
        }
    }
}