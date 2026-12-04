using System;
using System.IO;
using System.Runtime.Serialization;
using System.Xml;

namespace AIO
{
    public partial class AHelper
    {
        /// <summary>Versioned binary XML for a caller-specified data contract.</summary>
        public class Binary
        {
            private static readonly byte[] Header = { (byte)'A', (byte)'I', (byte)'O', 1 };

            public static byte[] Serialize<T>(in T data)
            {
                using (var stream = new MemoryStream())
                {
                    stream.Write(Header, 0, Header.Length);
                    using (var writer = XmlDictionaryWriter.CreateBinaryWriter(stream, null, null, false))
                        new DataContractSerializer(typeof(T)).WriteObject(writer, data);
                    return stream.ToArray();
                }
            }

            /// <summary>Reads AIO version 1. Legacy or unsupported formats require offline migration.</summary>
            public static T Deserialize<T>(in byte[] data)
            {
                if (data == null) throw new ArgumentNullException(nameof(data));
                for (int i = 0; i < Header.Length; i++)
                    if (i >= data.Length || data[i] != Header[i])
                        throw new InvalidDataException("Expected AIO binary format version 1.");

                var quotas = new XmlDictionaryReaderQuotas
                {
                    MaxStringContentLength = data.Length,
                    MaxArrayLength = data.Length
                };
                using (var reader = XmlDictionaryReader.CreateBinaryReader(data, Header.Length,
                           data.Length - Header.Length, null, quotas))
                {
                    var result = (T)new DataContractSerializer(typeof(T)).ReadObject(reader);
                    if (reader.MoveToContent() != XmlNodeType.None)
                        throw new InvalidDataException("Unexpected trailing content.");
                    return result;
                }
            }
        }
    }
}
