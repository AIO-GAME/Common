namespace AIO
{
    /// <summary>
    /// Encrypt 加密/解密
    /// </summary>
    public interface IEncrypt
    {
        /// <summary>
        /// 加密/解密的key
        /// </summary>
        public string Key { get; }

        /// <summary>
        /// 原始字符串
        /// </summary>
        public string Original { get; }

        /// <summary>
        /// 更新加密/解密的key和原始字符串
        /// </summary>
        /// <param name="key">密钥</param>
        public void Update(string key);

        /// <summary>
        /// 加密
        /// </summary>
        /// <param name="original">原始内容</param>
        public string Encrypt(string original);

        /// <summary>
        /// 解密
        /// </summary>
        /// <param name="original">原始内容</param>
        public string Decrypt(string original);

        /// <summary>
        /// 加密
        /// </summary>
        /// <param name="key">密钥</param>
        /// <param name="original">原始内容</param>
        string Encrypt(string key, string original);

        /// <summary>
        /// 解密
        /// </summary>
        /// <param name="key">密钥</param>
        /// <param name="original">原始内容</param>
        string Decrypt(string key, string original);
    }
}