using System;
using System.IO;
using System.Text;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    [TestFixture]
    public class HashDigestTests
    {
        [TestCase(DigestAlgorithm.Md5, "900150983cd24fb0d6963f7d28e17f72")]
        [TestCase(DigestAlgorithm.Sha1, "a9993e364706816aba3e25717850c26c9cd0d89d")]
        [TestCase(DigestAlgorithm.Sha256, "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
        [TestCase(DigestAlgorithm.Sha384, "cb00753f45a35e8bb5a03d699ac65007272c32ab0eded1631a8b605a43ff5bed8086072ba1e7cc2358baeca134c825a7")]
        [TestCase(DigestAlgorithm.Sha512, "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f")]
        public void MatchesKnownAbcVectors(DigestAlgorithm algorithm, string expected)
        {
            Assert.AreEqual(expected, HashDigest.ComputeTextHex("abc", algorithm));
            Assert.AreEqual(expected, HashDigest.ComputeHex(Encoding.UTF8.GetBytes("abc"), algorithm));
        }

        [Test]
        public void StreamStartsAtCurrentPositionAndRemainsOpen()
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("xabc")))
            {
                stream.Position = 1;
                Assert.AreEqual(HashDigest.ComputeTextHex("abc"), HashDigest.ComputeStreamHex(stream));
                Assert.AreEqual(stream.Length, stream.Position);
                Assert.IsTrue(stream.CanRead);
            }
        }

        [Test]
        public void FilesAndTextEncodingAreConsistent()
        {
            string path = Path.GetTempFileName();
            try
            {
                var bytes = Encoding.Unicode.GetBytes("摘要");
                File.WriteAllBytes(path, bytes);
                Assert.AreEqual(HashDigest.ComputeHex(bytes), HashDigest.ComputeFileHex(path));
                Assert.AreEqual(HashDigest.ComputeHex(bytes), HashDigest.ComputeTextHex("摘要", encoding: Encoding.Unicode));
                File.Delete(path);
                Assert.IsFalse(File.Exists(path));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        [Test]
        public void EmptyInputAndInvalidArgumentsAreHandled()
        {
            Assert.AreEqual("d41d8cd98f00b204e9800998ecf8427e", HashDigest.ComputeTextHex("", DigestAlgorithm.Md5));
            Assert.Throws<ArgumentNullException>(() => HashDigest.Compute(null));
            Assert.Throws<ArgumentNullException>(() => HashDigest.ComputeText(null));
            Assert.Throws<ArgumentNullException>(() => HashDigest.ComputeStream(null));
            Assert.Throws<ArgumentNullException>(() => HashDigest.ComputeFile(null));
            Assert.Throws<ArgumentNullException>(() => HashDigest.ToHex(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => HashDigest.Compute(new byte[0], (DigestAlgorithm)99));
        }
    }
}
