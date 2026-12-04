using System;
using System.Security.Cryptography;
using System.Text;

namespace AIO
{
    public partial class AEncrypt
    {
        public class AES : Encryption
        {
            protected override string Encrypt(string key, string original)
            {
                using var aes = Aes.Create();
                // 设置密钥 (密钥长度必须是 16, 24, 或 32 字节)
                byte[] keyBytes = Encoding.UTF8.GetBytes(key);
                Array.Resize(ref keyBytes, 32); // 填充到 32 字节 (256-bit)
                aes.Key = keyBytes;

                // 设置 IV (初始化向量，长度必须是 16 字节)
                // if (string.IsNullOrEmpty(iv))
                {
                    aes.GenerateIV();
                }
                // else
                // {
                //     byte[] ivBytes = Encoding.UTF8.GetBytes(iv);
                //     Array.Resize(ref ivBytes, 16);
                //     aes.IV = ivBytes;
                // }

                using var encryptor  = aes.CreateEncryptor(aes.Key, aes.IV);
                byte[]    plainBytes = Encoding.UTF8.GetBytes(original);
                byte[]    encrypted  = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

                // 将 IV + 加密数据 一起返回
                byte[] result = new byte[aes.IV.Length + encrypted.Length];
                System.Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);
                System.Buffer.BlockCopy(encrypted, 0, result, aes.IV.Length, encrypted.Length);
                return Convert.ToBase64String(result);
            }

            protected override string Decrypt(string key, string original)
            {
                using var aes      = Aes.Create();
                var       keyBytes = Encoding.UTF8.GetBytes(key);
                Array.Resize(ref keyBytes, 32);
                aes.Key = keyBytes;

                var buffer = Convert.FromBase64String(original);

                // 提取 IV (前 16 字节)
                var iv = new byte[16];
                System.Buffer.BlockCopy(buffer, 0, iv, 0, 16);
                aes.IV = iv;

                using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
                var       encrypted = new byte[buffer.Length - 16];
                System.Buffer.BlockCopy(buffer, 16, encrypted, 0, buffer.Length - 16);

                var decrypted = decryptor.TransformFinalBlock(encrypted, 0, encrypted.Length);
                return Encoding.UTF8.GetString(decrypted);
            }
        }
    }
}