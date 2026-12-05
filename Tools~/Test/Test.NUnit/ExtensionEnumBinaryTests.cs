using System;
using System.Collections.Generic;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    [TestFixture]
    public class ExtensionEnumBinaryTests
    {
        private enum Signed : int { Negative = -123456, Positive = 0x12345678 }
        private enum Unsigned : uint { High = 0xf2345678 }
        private enum Wide : long { Value = 1 }

        [TestCase(false)] [TestCase(true)]
        public void EnumRoundTripsFixedWidthWithOffset(bool reverse)
        {
            IList<byte> bytes = new byte[20];
            int write = 2;
            bytes.SetEnum(Signed.Negative, ref write, reverse);
            bytes.SetEnum(Unsigned.High, ref write, reverse);
            Assert.AreEqual(10, write);
            int read = 2;
            Assert.AreEqual(Signed.Negative, bytes.GetEnum<Signed>(ref read, reverse));
            Assert.AreEqual(Unsigned.High, bytes.GetEnum<Unsigned>(ref read, reverse));
            Assert.AreEqual(write, read);
        }

        [Test]
        public void DefaultAndLegacyReadersHaveExplicitFormats()
        {
            IList<byte> bytes = new byte[10];
            int write = 0; bytes.SetEnum(Signed.Positive, ref write);
            int read = 0; Assert.AreEqual(Signed.Positive, bytes.GetEnum<Signed>(ref read));
            write = 0; bytes.SetLen(ref write, 7);
            read = 0; Assert.AreEqual((Signed)7, bytes.GetEnumLegacyLength<Signed>(ref read));
        }

        [Test]
        public void WideEnumIsRejectedBeforeWriting()
        {
            IList<byte> bytes = new byte[8]; int index = 0;
            Assert.Throws<NotSupportedException>(() => bytes.SetEnum(Wide.Value, ref index));
            Assert.AreEqual(0, index);
        }

        [Test]
        public void ArrayInsertionCopiesSuffixAfterAllInsertedElements()
        {
            Array values = new[] { 2, 3 };
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, new[] { 1, 4 }.Insert(1, values));
        }
    }
}
