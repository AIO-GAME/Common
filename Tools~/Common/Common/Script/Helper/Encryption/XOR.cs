using System;
using System.Text;

namespace AIO
{
    public partial class AEncrypt
    {
        /// <summary>
        /// XOR 加密/解密
        /// </summary>
        public class XOR : Encryption
        {
            /// <summary>
            /// XOR 加密/解密 (XOR 具有对称性，加密和解密使用同一方法)
            /// </summary>
            public static byte[] Crypt(byte[] data, byte[] key)
            {
                byte[] result = new byte[data.Length];
                for (int i = 0; i < data.Length; i++)
                {
                    result[i] = (byte)(data[i] ^ key[i % key.Length]);
                }

                return result;
            }

            protected override string Encrypt(string key, string original)
            {
                var data      = Encoding.UTF8.GetBytes(original);
                var keyBytes  = Encoding.UTF8.GetBytes(key);
                var encrypted = Crypt(data, keyBytes);
                return Convert.ToBase64String(encrypted);
            }

            protected override string Decrypt(string key, string original)
            {
                var data      = Convert.FromBase64String(original);
                var keyBytes  = Encoding.UTF8.GetBytes(key);
                var decrypted = Crypt(data, keyBytes);
                return Encoding.UTF8.GetString(decrypted);
            }
        }
    }
}