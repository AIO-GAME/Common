using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AIO
{
    /// <summary>支持的数据摘要算法。</summary>
    public enum DigestAlgorithm
    {
        /// <summary>MD5，仅用于兼容性和非安全校验。</summary>
        Md5,

        /// <summary>SHA-1，仅用于兼容性和非安全校验。</summary>
        Sha1,

        /// <summary>SHA-256。</summary>
        Sha256,

        /// <summary>SHA-384。</summary>
        Sha384,

        /// <summary>SHA-512。</summary>
        Sha512
    }

    /// <summary>字节、文本、流及文件的摘要计算。摘要不提供加密或身份认证。</summary>
    public static class HashDigest
    {
        /// <summary>计算字节数组的原始摘要。</summary>
        public static byte[] Compute(byte[] data, DigestAlgorithm algorithm = DigestAlgorithm.Sha256)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            using (var hash = Create(algorithm)) return hash.ComputeHash(data);
        }

        /// <summary>计算文本的原始摘要，默认使用 UTF-8，编码时不添加字节顺序标记。</summary>
        public static byte[] ComputeText(string text, DigestAlgorithm algorithm = DigestAlgorithm.Sha256,
            Encoding encoding = null)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            return Compute((encoding ?? Encoding.UTF8).GetBytes(text), algorithm);
        }

        /// <summary>从当前位置读取到末尾；不关闭流，也不还原位置。</summary>
        public static byte[] ComputeStream(Stream stream, DigestAlgorithm algorithm = DigestAlgorithm.Sha256)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            using (var hash = Create(algorithm)) return hash.ComputeHash(stream);
        }

        /// <summary>以只读方式打开文件并计算摘要。</summary>
        public static byte[] ComputeFile(string path, DigestAlgorithm algorithm = DigestAlgorithm.Sha256)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            using (var stream = File.OpenRead(path)) return ComputeStream(stream, algorithm);
        }

        /// <summary>将原始摘要转换为无分隔符的小写十六进制字符串。</summary>
        public static string ToHex(byte[] digest)
        {
            if (digest == null) throw new ArgumentNullException(nameof(digest));
            const string digits = "0123456789abcdef";
            var chars = new char[checked(digest.Length * 2)];
            for (int i = 0; i < digest.Length; i++)
            {
                chars[i * 2] = digits[digest[i] >> 4];
                chars[i * 2 + 1] = digits[digest[i] & 15];
            }

            return new string(chars);
        }

        /// <summary>计算字节数组摘要并返回小写十六进制字符串。</summary>
        public static string ComputeHex(byte[] data, DigestAlgorithm algorithm = DigestAlgorithm.Sha256) =>
            ToHex(Compute(data, algorithm));

        /// <summary>计算文本摘要并返回小写十六进制字符串。</summary>
        public static string ComputeTextHex(string text, DigestAlgorithm algorithm = DigestAlgorithm.Sha256,
            Encoding encoding = null) => ToHex(ComputeText(text, algorithm, encoding));

        /// <summary>计算流摘要并返回小写十六进制字符串。</summary>
        public static string ComputeStreamHex(Stream stream, DigestAlgorithm algorithm = DigestAlgorithm.Sha256) =>
            ToHex(ComputeStream(stream, algorithm));

        /// <summary>计算文件摘要并返回小写十六进制字符串。</summary>
        public static string ComputeFileHex(string path, DigestAlgorithm algorithm = DigestAlgorithm.Sha256) =>
            ToHex(ComputeFile(path, algorithm));

        private static HashAlgorithm Create(DigestAlgorithm algorithm)
        {
            switch (algorithm)
            {
                case DigestAlgorithm.Md5: return MD5.Create();
                case DigestAlgorithm.Sha1: return SHA1.Create();
                case DigestAlgorithm.Sha256: return SHA256.Create();
                case DigestAlgorithm.Sha384: return SHA384.Create();
                case DigestAlgorithm.Sha512: return SHA512.Create();
                default: throw new ArgumentOutOfRangeException(nameof(algorithm));
            }
        }
    }
}