using System;
using System.Text;

namespace AIO
{
    public partial class AEncrypt
    {
        /// <summary>
        /// XOR 加密/解密
        /// </summary>
        public class RC4 : Encryption
        {
            /// <summary>
            /// RC4 密钥调度算法 (KSA)
            /// </summary>
            private static void KSA(byte[] key, byte[] S)
            {
                for (int i = 0; i < 256; i++)
                    S[i] = (byte)i;

                int j = 0;
                for (int i = 0; i < 256; i++)
                {
                    j            = (j + S[i] + key[i % key.Length]) % 256;
                    (S[i], S[j]) = (S[j], S[i]);
                }
            }

            /// <summary>
            /// RC4 伪随机生成算法 (PRGA)
            /// </summary>
            private static byte[] PRGA(byte[] S, int length)
            {
                byte[] keystream = new byte[length];
                int    i         = 0, j = 0;

                for (int k = 0; k < length; k++)
                {
                    i = (i + 1) % 256;
                    j = (j + S[i]) % 256;

                    (S[i], S[j]) = (S[j], S[i]);

                    int K = S[(S[i] + S[j]) % 256];
                    keystream[k] = (byte)K;
                }

                return keystream;
            }

            /// <summary>
            /// RC4 加密/解密 (RC4 对称，加密和解密相同)
            /// </summary>
            public static byte[] RC4Crypt(byte[] data, byte[] key)
            {
                byte[] S = new byte[256];
                KSA(key, S);

                byte[] keystream = PRGA(S, data.Length);

                byte[] result = new byte[data.Length];
                for (int i = 0; i < data.Length; i++)
                {
                    result[i] = (byte)(data[i] ^ keystream[i]);
                }

                return result;
            }

            protected override string Encrypt(string key, string original)
            {
                byte[] data      = Encoding.UTF8.GetBytes(original);
                byte[] keyBytes  = Encoding.UTF8.GetBytes(key);
                byte[] encrypted = RC4Crypt(data, keyBytes);
                return Convert.ToBase64String(encrypted);
            }

            protected override string Decrypt(string key, string original)
            {
                byte[] data      = Convert.FromBase64String(original);
                byte[] keyBytes  = Encoding.UTF8.GetBytes(key);
                byte[] decrypted = RC4Crypt(data, keyBytes);
                return Encoding.UTF8.GetString(decrypted);
            }
        }
    }
}