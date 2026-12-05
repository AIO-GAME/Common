namespace AIO.Net
{
    /// <summary>
    /// TCP client setting 
    /// </summary>
    public class NetSettingClient : NetSetting
    {
        /// <summary>
        /// Maximum asynchronous TCP read buffer size. A positive limit is reused for subsequent reads when full.
        /// </summary>
        public int ReceiveBufferLimit { get; set; } = 0;

        /// <summary>
        /// Option: send buffer limit/选项：发送缓冲区限制
        /// </summary>
        public int SendBufferLimit { get; set; } = 0;
    }
}