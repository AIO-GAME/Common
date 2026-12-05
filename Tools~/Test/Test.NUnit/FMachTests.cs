using System;
using AIO.FMach;
using NUnit.Framework;

namespace ALL.Test
{
    public class FMachTests
    {
        [Test]
        public void FixedPointBoundariesAndRounding()
        {
            Assert.That(FP.CountLeadingZeroes(0), Is.EqualTo(64));
            Assert.That(FP.CountLeadingZeroes(1), Is.EqualTo(63));
            Assert.That(FP.CountLeadingZeroes(1UL << 63), Is.EqualTo(0));
            Assert.That(FP.One / FP.Zero, Is.EqualTo(FP.PositiveInfinity));
            Assert.That(TSMath.Ceiling((FP)1.25m), Is.EqualTo((FP)2));
            Assert.That(TSMath.Ceiling((FP)(-1.25m)), Is.EqualTo((FP)(-1)));
            Assert.That(FP.Round((FP)2.5m), Is.EqualTo((FP)2));
            Assert.That(FP.Round((FP)3.5m), Is.EqualTo((FP)4));
        }

        [Test]
        public void ArithmeticMatchesIntegerReferenceWithinSafeRange()
        {
            var random = new Random(12345);
            for (int i = 0; i < 3000; i++)
            {
                long a = (long)random.Next(-1000000, 1000000) * 4096;
                long b = (long)random.Next(-1000000, 1000000) * 4096;
                if (b == 0) b = 4096;
                FP x = FP.FromRaw(a), y = FP.FromRaw(b);
                var product = ((System.Numerics.BigInteger)a * b) >> 32;
                Assert.That((x * y).RawValue, Is.EqualTo((long)product));
                var numerator = (System.Numerics.BigInteger)System.Math.Abs(a) << 32;
                var denominator = System.Math.Abs(b);
                var quotient = (numerator + denominator / 2) / denominator;
                if ((a < 0) != (b < 0)) quotient = -quotient;
                Assert.That((x / y).RawValue, Is.EqualTo((long)quotient));
            }
        }

        [Test]
        public void SinInterpolatesAcrossQuadrants()
        {
            for (int i = -1000; i <= 1000; i++)
            {
                double x = i * 0.01317;
                Assert.That((double)FP.Sin((FP)x), Is.EqualTo(Math.Sin(x)).Within(0.00000003), "x=" + x);
            }
        }

        [Test]
        public void ClampMagnitudeKeepsShortVectorsAndLimitsLongOnes()
        {
            var v2 = new TSVector2(3, 4);
            var v3 = new TSVector(3, 4, 0);
            var v4 = new TSVector4(3, 4, 0, 0);
            Assert.That(TSVector2.ClampMagnitude(v2, 10), Is.EqualTo(v2));
            Assert.That(TSVector.ClampMagnitude(v3, 10), Is.EqualTo(v3));
            Assert.That(TSVector.ClampMagnitude(v3, 50000), Is.EqualTo(v3));
            Assert.That(TSVector4.ClampMagnitude(v4, 10), Is.EqualTo(v4));
            Assert.That((double)TSVector2.ClampMagnitude(v2, 2).magnitude, Is.EqualTo(2).Within(0.00001));
            Assert.That((double)TSVector.ClampMagnitude(v3, 2).magnitude, Is.EqualTo(2).Within(0.00001));
            Assert.That((double)TSVector4.ClampMagnitude(v4, 2).magnitude, Is.EqualTo(2).Within(0.00001));
            Assert.That(TSVector2.Normalize(default(TSVector2)), Is.EqualTo(default(TSVector2)));
            Assert.That(TSVector.Normalize(default(TSVector)), Is.EqualTo(default(TSVector)));
            Assert.That(TSVector4.Normalize(default(TSVector4)), Is.EqualTo(default(TSVector4)));
        }

        [Test]
        public void QuaternionInterpolationHandlesSameAndOppositeRepresentations()
        {
            var q = TSQuaternion.identity;
            var minusQ = new TSQuaternion(0, 0, 0, -1);
            Assert.That(TSQuaternion.Slerp(q, q, FP.Half).w, Is.EqualTo(FP.One));
            Assert.That(TSQuaternion.Slerp(q, minusQ, FP.Half).w, Is.EqualTo(FP.One));
            Assert.That(TSQuaternion.Lerp(q, minusQ, FP.Half).w, Is.EqualTo(FP.One));
        }

        [Test]
        public void SaturatingArithmeticAgreesWithWideIntegerReference()
        {
            var rng = new Random(429);
            var bytes = new byte[8];
            for (int i = 0; i < 5000; i++)
            {
                rng.NextBytes(bytes); long a = BitConverter.ToInt64(bytes, 0);
                rng.NextBytes(bytes); long b = BitConverter.ToInt64(bytes, 0);
                var product = ((System.Numerics.BigInteger)a * b) >> 32;
                product = System.Numerics.BigInteger.Max(FP.MinValue.RawValue, System.Numerics.BigInteger.Min(FP.MaxValue.RawValue, product));
                Assert.That(FP.OverflowMul(FP.FromRaw(a), FP.FromRaw(b)).RawValue, Is.EqualTo((long)product));
            }
            Assert.That(FP.OverflowAdd(FP.MaxValue, FP.One), Is.EqualTo(FP.MaxValue));
            Assert.That(FP.OverflowAdd(FP.MaxValue, FP.FromRaw(1)), Is.EqualTo(FP.MaxValue));
            Assert.That(FP.OverflowSub(FP.MinValue, FP.FromRaw(1)), Is.EqualTo(FP.MinValue));
            Assert.That(FP.OverflowSub(FP.MinValue, FP.One), Is.EqualTo(FP.MinValue));
            Assert.That(FP.MaxValue / FP.Half, Is.EqualTo(FP.MaxValue));
            Assert.That(FP.MinValue / FP.Half, Is.EqualTo(FP.MinValue));
        }

        [Test]
        public void SaturatingMultiplyMatchesWideReferenceAcrossScales()
        {
            var rng = new Random(771);
            var bytes = new byte[8];
            for (int i = 0; i < 20000; i++)
            {
                rng.NextBytes(bytes); long a = BitConverter.ToInt64(bytes, 0) >> rng.Next(0, 48);
                rng.NextBytes(bytes); long b = BitConverter.ToInt64(bytes, 0) >> rng.Next(0, 48);
                var expected = ((System.Numerics.BigInteger)a * b) >> 32;
                expected = System.Numerics.BigInteger.Max(FP.MinValue.RawValue, System.Numerics.BigInteger.Min(FP.MaxValue.RawValue, expected));
                Assert.That(FP.OverflowMul(FP.FromRaw(a), FP.FromRaw(b)).RawValue, Is.EqualTo((long)expected), "a="+a+" b="+b);
            }
        }

        [Test]
        public void DivisionMatchesWideIntegerReferenceAtExtremeValues()
        {
            var rng = new Random(978);
            var bytes = new byte[8];
            for (int i = 0; i < 10000; i++)
            {
                rng.NextBytes(bytes); long a = BitConverter.ToInt64(bytes, 0);
                rng.NextBytes(bytes); long b = BitConverter.ToInt64(bytes, 0);
                if (i % 3 == 0) b = (b >> 32) | 1;
                if (b == 0) b = 1;
                var aa = System.Numerics.BigInteger.Abs((System.Numerics.BigInteger)a) << 32;
                var bb = System.Numerics.BigInteger.Abs((System.Numerics.BigInteger)b);
                var v = (aa + bb / 2) / bb;
                if ((a < 0) != (b < 0)) v = -v;
                v = System.Numerics.BigInteger.Max(FP.MinValue.RawValue, System.Numerics.BigInteger.Min(FP.MaxValue.RawValue, v));
                Assert.That((FP.FromRaw(a) / FP.FromRaw(b)).RawValue, Is.EqualTo((long)v), "a=" + a + " b=" + b);
            }
        }

        [Test]
        public void MatrixInverseHandlesRegularAndSingularMatrices()
        {
            var m = new TSMatrix(200, 0, 0, 0, 200, 0, 0, 0, 200);
            var inv = TSMatrix.Inverse(m);
            Assert.That((double)inv.M11, Is.EqualTo(0.005).Within(0.000000001));
            var product = m * inv;
            Assert.That((double)product.M11, Is.EqualTo(1).Within(0.000001));
            Assert.That((double)product.M22, Is.EqualTo(1).Within(0.000001));
            var singular = new TSMatrix(1, 2, 3, 2, 4, 6, 0, 0, 1);
            TSMatrix.Invert(ref singular, out var inv1);
            var inv2 = TSMatrix.Inverse(singular);
            Assert.That(inv1.M11, Is.EqualTo(FP.PositiveInfinity));
            Assert.That(inv2.M33, Is.EqualTo(FP.PositiveInfinity));
            var a = TSMatrix4x4.Identity;
            a.M11 = 2; a.M22 = 4; a.M33 = 5; a.M41 = 3;
            var b = TSMatrix4x4.Inverse(a);
            var identity = a * b;
            Assert.That((double)identity.M11, Is.EqualTo(1).Within(0.000001));
            Assert.That((double)identity.M41, Is.EqualTo(0).Within(0.000001));
            Assert.That(TSMatrix4x4.Inverse(TSMatrix4x4.Zero).M11, Is.EqualTo(FP.PositiveInfinity));
        }

        [Test]
        public void PowersAndAtan2CoverExtremesAndQuadrants()
        {
            Assert.That(TSMath.Pow(2, -32).RawValue, Is.EqualTo(1));
            Assert.That((double)TSMath.Pow(-2, 3), Is.EqualTo(-8).Within(0.00001));
            Assert.That((double)TSMath.Pow(-2, -3), Is.EqualTo(-0.125).Within(0.00001));
            Assert.Throws<ArgumentOutOfRangeException>(() => TSMath.Pow(-2, FP.Half));
            Assert.That(FP.Ceiling(FP.MaxValue), Is.EqualTo(FP.MaxValue));
            Assert.That(FP.Round(FP.MaxValue), Is.EqualTo(FP.MaxValue));
            Assert.That(TSMath.Pow(2, -34), Is.EqualTo(FP.Zero));
            Assert.That(TSMath.Pow(2, 31), Is.EqualTo(FP.MaxValue));
            Assert.That(TSMath.Pow(2, 1000000000), Is.EqualTo(FP.MaxValue));
            Assert.That(TSMath.Pow((FP)0.5m, 1000000000), Is.EqualTo(FP.Zero));
            foreach (double x in new[] {-1000000d, -1d, -0.001d, 0.001d, 1d, 1000000d})
            foreach (double y in new[] {-1000000d, -1d, -0.001d, 0d, 0.001d, 1d, 1000000d})
                Assert.That((double)FP.Atan2((FP)y, (FP)x), Is.EqualTo(Math.Atan2(y, x)).Within(0.000001), "x=" + x + ", y=" + y);
        }

        [Test]
        public void ElementaryFunctionsMatchReferenceInTheirRegularDomains()
        {
            for (int i = 1; i <= 1000; i++)
            {
                double x = i / 100.0;
                Assert.That((double)FP.Sqrt((FP)x), Is.EqualTo(Math.Sqrt(x)).Within(0.00000001));
                Assert.That((double)TSMath.Ln((FP)x), Is.EqualTo(Math.Log(x)).Within(0.0000001));
                double angle = (i - 500) / 500.0;
                Assert.That((double)FP.Tan((FP)angle), Is.EqualTo(Math.Tan(angle)).Within(0.0000001));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => FP.Sqrt(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => TSMath.Ln(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => FP.Acos(2));
        }

        [Test]
        public void MatrixInverseWorksForNonDiagonalMatricesAndAliasing()
        {
            var m = new TSMatrix(1, 2, 3, 0, 1, 4, 5, 6, 0);
            var inverse = TSMatrix.Inverse(m);
            var product = m * inverse;
            Assert.That(product.M11, Is.EqualTo(FP.One));
            Assert.That(product.M22, Is.EqualTo(FP.One));
            Assert.That(product.M33, Is.EqualTo(FP.One));
            Assert.That(product.M12, Is.EqualTo(FP.Zero));
            TSMatrix.Invert(ref m, out m);
            Assert.That(m, Is.EqualTo(inverse));
            var m4 = new TSMatrix4x4(1, 2, 3, 0, 0, 1, 4, 0, 5, 6, 0, 0, 3, 1, 2, 1);
            var inv4 = TSMatrix4x4.Inverse(m4);
            var prod4 = m4 * inv4;
            Assert.That(prod4.M11, Is.EqualTo(FP.One));
            Assert.That(prod4.M22, Is.EqualTo(FP.One));
            Assert.That(prod4.M33, Is.EqualTo(FP.One));
            Assert.That(prod4.M44, Is.EqualTo(FP.One));
            Assert.That(prod4.M41, Is.EqualTo(FP.Zero));
            TSMatrix4x4.Inverse(ref m4, out m4);
            Assert.That(m4, Is.EqualTo(inv4));
        }

        [Test]
        public void SpecialFloatValuesRoundTripAndFiniteOverflowIsRejected()
        {
            Assert.That(FP.IsNaN((FP)double.NaN));
            Assert.That((double)FP.NaN, Is.NaN);
            Assert.That((double)(FP)double.PositiveInfinity, Is.EqualTo(double.PositiveInfinity));
            Assert.That((float)(FP)float.NegativeInfinity, Is.EqualTo(float.NegativeInfinity));
            Assert.Throws<OverflowException>(() => { FP value = (FP)2147483648d; GC.KeepAlive(value); });
            Assert.Throws<OverflowException>(() => { FP value = (FP)(-2147483648d); GC.KeepAlive(value); });
        }

        [Test]
        public void QuaternionHandlesOppositeAndMissingDirections()
        {
            var q = TSQuaternion.FromToRotation(TSVector.right, new TSVector(-1, 0, 0));
            var v = q * TSVector.right;
            Assert.That((double)v.x, Is.EqualTo(-1).Within(0.00001));
            Assert.That((double)v.y, Is.EqualTo(0).Within(0.00001));
            Assert.That(TSQuaternion.FromToRotation(TSVector.zero, TSVector.right).w, Is.EqualTo(FP.One));
            var zero = new TSQuaternion(); zero.Normalize();
            Assert.That(zero.w, Is.EqualTo(FP.One));
        }

        [Test]
        public void FourByFourInverseHandlesSmallDeterminant()
        {
            var m = TSMatrix4x4.Identity;
            m.M11 = (FP)0.001m; m.M22 = (FP)0.001m; m.M33 = (FP)0.001m;
            var inverse = TSMatrix4x4.Inverse(m);
            Assert.That((double)inverse.M11, Is.EqualTo(1000d).Within(0.001)); // exact wide determinant avoids early quantization
        }

        [Test]
        public void SpecialValuesPropagateThroughArithmeticAndMath()
        {
            FP nan = FP.NaN, pos = FP.PositiveInfinity, neg = FP.NegativeInfinity;
            Assert.That(FP.IsNaN(nan + FP.One));
            Assert.That(FP.IsNaN(pos + neg));
            Assert.That(FP.IsNaN(pos - pos));
            Assert.That(FP.IsNaN(pos * FP.Zero));
            Assert.That(FP.IsNaN(pos / pos));
            Assert.That(FP.IsNaN(FP.Zero / FP.Zero));
            Assert.That(FP.IsNaN(FP.One % FP.Zero));
            Assert.That(FP.IsNaN(FP.Sin(pos)));
            Assert.That(FP.IsNaN(FP.Tan(neg)));
            Assert.That(FP.IsNaN(TSMath.Ln(nan)));
            Assert.That(TSMath.Ln(pos), Is.EqualTo(pos));
            Assert.That(TSMath.Pow(0, -1), Is.EqualTo(pos));
            Assert.That(FP.One / FP.Zero, Is.EqualTo(pos));
            Assert.That((FP)(-1) / FP.Zero, Is.EqualTo(neg));
            Assert.That(pos * (FP)(-2), Is.EqualTo(neg));
            Assert.That(FP.One / pos, Is.EqualTo(FP.Zero));
            Assert.That(FP.Abs(neg), Is.EqualTo(pos));
            Assert.That(FP.IsNaN(-nan));
            FP otherNan = FP.NaN;
            Assert.That(nan == otherNan, Is.False);
            Assert.That(nan != otherNan, Is.True);
            Assert.That(nan < FP.Zero, Is.False);
            Assert.That(nan >= FP.Zero, Is.False);
            Assert.That(nan.Equals(nan), Is.True);
        }

        [Test]
        public void SpecialArithmeticMatchesDocumentedIeeeCases()
        {
            FP[] inputs = { FP.NaN, FP.NegativeInfinity, (FP)(-2), FP.Zero, (FP)3, FP.PositiveInfinity };
            foreach (FP x in inputs) foreach (FP y in inputs)
            {
                double dx = (double)x, dy = (double)y;
                FP[] actual = { x + y, x - y, x * y, x / y, x % y };
                double[] expected = { dx + dy, dx - dy, dx * dy, dx / dy, dx % dy };
                for (int i = 0; i < actual.Length; i++)
                {
                    double result = (double)actual[i];
                    if (double.IsNaN(expected[i])) Assert.That(double.IsNaN(result), Is.True, "op=" + i);
                    else if (double.IsInfinity(expected[i])) Assert.That(result, Is.EqualTo(expected[i]), "op=" + i);
                    else Assert.That(result, Is.EqualTo(expected[i]).Within(0.000000001), "op=" + i);
                }
            }
        }

        [Test]
        public void NumericConversionAndRoundingDoNotCreateSpecialMarkers()
        {
            Assert.Throws<OverflowException>(() => { FP x = (FP)int.MinValue; GC.KeepAlive(x); });
            Assert.Throws<OverflowException>(() => { FP x = (FP)long.MaxValue; GC.KeepAlive(x); });
            Assert.Throws<OverflowException>(() => { decimal x = (decimal)FP.NaN; GC.KeepAlive(x); });
            Assert.Throws<OverflowException>(() => { long x = (long)FP.PositiveInfinity; GC.KeepAlive(x); });
            Assert.That(FP.Floor(FP.MinValue), Is.EqualTo(FP.MinValue));
            Assert.That(FP.Ceiling(FP.MinValue), Is.EqualTo((FP)(-2147483647)));
            Assert.That(FP.Round(FP.MinValue), Is.EqualTo(FP.MinValue));
            Assert.That(FP.IsNaN(TSMath.Max(FP.One, FP.NaN)));
        }

        [Test]
        public void ExactMatrixInverseHandlesTinyDeterminantsAndRejectsInvalidResults()
        {
            var m = TSMatrix.Identity; m.M11 = FP.FromRaw(4); // inverse is 2^30
            Assert.That(TSMatrix.TryInverse(m, out var inverse), Is.True);
            Assert.That(inverse.M11, Is.EqualTo((FP)1073741824));
            m.M11 = FP.FromRaw(1); // exact inverse exceeds the finite Q31.32 range
            Assert.That(TSMatrix.TryInverse(m, out inverse), Is.False);
            Assert.That(TSMatrix.Inverse(m).M11, Is.EqualTo(FP.PositiveInfinity));
            m.M11 = FP.NaN;
            Assert.That(TSMatrix.TryInverse(m, out inverse), Is.False);
            var m4 = TSMatrix4x4.Identity;
            m4.M11 = (FP)0.001m; m4.M22 = (FP)0.001m; m4.M33 = (FP)0.001m;
            Assert.That(TSMatrix4x4.TryInverse(m4, out var inverse4), Is.True);
            Assert.That((double)inverse4.M11, Is.EqualTo(1000).Within(0.001));
            m4.M44 = FP.Zero;
            Assert.That(TSMatrix4x4.TryInverse(m4, out inverse4), Is.False);
        }

        [Test]
        public void ExtremeVectorNormalizationAndLengthRemainStable()
        {
            FP tiny = FP.FromRaw(1);
            var v2 = TSVector2.Normalize(new TSVector2(tiny, tiny));
            Assert.That((double)v2.x, Is.EqualTo(Math.Sqrt(0.5)).Within(0.00000001));
            var v3 = TSVector.Normalize(new TSVector(FP.MaxValue, FP.MaxValue, FP.Zero));
            Assert.That((double)v3.x, Is.EqualTo(Math.Sqrt(0.5)).Within(0.00000001));
            Assert.That((double)v3.y, Is.EqualTo(Math.Sqrt(0.5)).Within(0.00000001));
            var v4 = TSVector4.Normalize(new TSVector4(tiny, tiny, tiny, tiny));
            Assert.That((double)v4.w, Is.EqualTo(0.5).Within(0.00000001));
            Assert.That(new TSVector(FP.MaxValue, FP.MaxValue, FP.Zero).magnitude, Is.EqualTo(FP.MaxValue));
            Assert.That(new TSVector(FP.MaxValue, FP.One, FP.Zero).sqrMagnitude, Is.EqualTo(FP.MaxValue));
            Assert.That(FP.IsNaN(TSVector.Normalize(new TSVector(FP.PositiveInfinity, 0, 0)).x));
            var huge = new TSVector(FP.MaxValue, FP.MaxValue, FP.Zero);
            var clamped = TSVector.ClampMagnitude(huge, FP.MaxValue);
            Assert.That((double)(clamped.x / FP.MaxValue), Is.EqualTo(Math.Sqrt(0.5)).Within(0.000001));
            Assert.That(TSVector.Distance(new TSVector(FP.MaxValue, 0, 0), new TSVector(FP.MinValue, 0, 0)), Is.EqualTo(FP.MaxValue));
            Assert.That(TSVector2.Distance(new TSVector2(FP.FromRaw(3), FP.FromRaw(4)), TSVector2.zero), Is.EqualTo(FP.FromRaw(5)));
            Assert.That(TSVector4.Distance(new TSVector4(3,4,0,0), TSVector4.zero), Is.EqualTo((FP)5));
            Assert.That(TSVector4.Abs(new TSVector4(1, 2, -3, -4)).w, Is.EqualTo((FP)4));
        }

        [Test]
        public void TangentTracksBothSidesOfQuantizedPole()
        {
            Assert.That(FP.Tan(FP.PiOver2), Is.EqualTo(FP.PositiveInfinity));
            Assert.That(FP.Tan(-FP.PiOver2), Is.EqualTo(FP.NegativeInfinity));
            foreach (long raw in new long[] { 10, 100, 1000, 10000, 1000000, 10000000 })
            {
                FP d = FP.FromRaw(raw);
                double expected = 1.0 / ((double)raw / FP.ONE);
                double below = (double)FP.Tan(FP.PiOver2 - d);
                double above = (double)FP.Tan(FP.PiOver2 + d);
                Assert.That(below, Is.EqualTo(expected).Within(expected * 0.00001), "below " + raw);
                Assert.That(above, Is.EqualTo(-expected).Within(expected * 0.00001), "above " + raw);
            }
            Assert.That(FP.Tan(FP.PiOver2 - FP.FromRaw(1)), Is.EqualTo(FP.MaxValue));
        }

        private static System.Numerics.BigInteger ReferenceSqrt(System.Numerics.BigInteger n)
        {
            if (n.IsZero) return n;
            var low = System.Numerics.BigInteger.Zero;
            var high = System.Numerics.BigInteger.One << 66;
            while (high - low > 1)
            {
                var mid = (low + high) >> 1;
                if (mid * mid <= n) low = mid; else high = mid;
            }
            return n - low * low > low ? low + 1 : low;
        }

        [Test]
        public void WideDistanceMatchesBigIntegerReferenceAcrossRanges()
        {
            var rng = new Random(1776);
            var bytes = new byte[8];
            for (int i = 0; i < 5000; i++)
            {
                long[] raw = new long[6];
                for (int j = 0; j < raw.Length; j++)
                {
                    rng.NextBytes(bytes);
                    raw[j] = BitConverter.ToInt64(bytes, 0) >> (i % 5 == 0 ? 0 : rng.Next(1, 35));
                    if (raw[j] == long.MinValue || raw[j] == long.MinValue + 1 || raw[j] == long.MaxValue) raw[j] = 0;
                }
                var dx = (System.Numerics.BigInteger)raw[0] - raw[3];
                var dy = (System.Numerics.BigInteger)raw[1] - raw[4];
                var dz = (System.Numerics.BigInteger)raw[2] - raw[5];
                var expected = ReferenceSqrt(dx * dx + dy * dy + dz * dz);
                expected = System.Numerics.BigInteger.Min(expected, FP.MaxValue.RawValue);
                var x = new TSVector(FP.FromRaw(raw[0]), FP.FromRaw(raw[1]), FP.FromRaw(raw[2]));
                var y = new TSVector(FP.FromRaw(raw[3]), FP.FromRaw(raw[4]), FP.FromRaw(raw[5]));
                Assert.That(TSVector.Distance(x, y).RawValue, Is.EqualTo((long)expected), "iteration=" + i);
                var expectedSquared = (dx * dx + dy * dy) >> 32;
                expectedSquared = System.Numerics.BigInteger.Min(expectedSquared, FP.MaxValue.RawValue);
                var a2 = new TSVector2(FP.FromRaw(raw[0]), FP.FromRaw(raw[1]));
                var b2 = new TSVector2(FP.FromRaw(raw[3]), FP.FromRaw(raw[4]));
                Assert.That(TSVector2.DistanceSquared(a2, b2).RawValue, Is.EqualTo((long)expectedSquared), "squared iteration=" + i);
            }
        }

        private static System.Numerics.BigInteger RefDet(System.Numerics.BigInteger[,] matrix)
        {
            int n = matrix.GetLength(0);
            if (n == 1) return matrix[0, 0];
            System.Numerics.BigInteger sum = 0;
            for (int c = 0; c < n; c++)
            {
                var minor = new System.Numerics.BigInteger[n-1, n-1];
                for (int i = 1; i < n; i++) for (int j = 0, k = 0; j < n; j++)
                    if (j != c) minor[i-1, k++] = matrix[i,j];
                var term = matrix[0,c] * RefDet(minor);
                sum += (c & 1) == 0 ? term : -term;
            }
            return sum;
        }

        private static long RefInverseCell(System.Numerics.BigInteger[,] matrix, int row, int col)
        {
            int n = matrix.GetLength(0);
            var minor = new System.Numerics.BigInteger[n-1, n-1];
            for (int r = 0, rr = 0; r < n; r++)
            {
                if (r == col) continue;
                for (int c = 0, cc = 0; c < n; c++) if (c != row) minor[rr,cc++] = matrix[r,c];
                rr++;
            }
            var numerator = RefDet(minor) << 32;
            if (((row + col) & 1) != 0) numerator = -numerator;
            var denominator = RefDet(matrix);
            var value = System.Numerics.BigInteger.DivRem(numerator, denominator, out var remainder);
            if (System.Numerics.BigInteger.Abs(remainder) * 2 >= System.Numerics.BigInteger.Abs(denominator))
                value += numerator.Sign == denominator.Sign ? 1 : -1;
            return (long)value;
        }

        [Test]
        public void IntegerFastMatrixInversesMatchExactReference()
        {
            var rng = new Random(249);
            for (int k = 0; k < 500; k++)
            {
                var a = new int[4,4]; var wide = new System.Numerics.BigInteger[4,4];
                for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) wide[i,j] = a[i,j] = rng.Next(-4, 5);
                var m = new TSMatrix4x4(a[0,0],a[0,1],a[0,2],a[0,3],a[1,0],a[1,1],a[1,2],a[1,3],
                    a[2,0],a[2,1],a[2,2],a[2,3],a[3,0],a[3,1],a[3,2],a[3,3]);
                bool success = TSMatrix4x4.TryInverse(m, out var inv);
                Assert.That(success, Is.EqualTo(!RefDet(wide).IsZero));
                if (!success) continue;
                long[] actual = {inv.M11.RawValue,inv.M12.RawValue,inv.M13.RawValue,inv.M14.RawValue,
                    inv.M21.RawValue,inv.M22.RawValue,inv.M23.RawValue,inv.M24.RawValue,
                    inv.M31.RawValue,inv.M32.RawValue,inv.M33.RawValue,inv.M34.RawValue,
                    inv.M41.RawValue,inv.M42.RawValue,inv.M43.RawValue,inv.M44.RawValue};
                for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++)
                    Assert.That(actual[r*4+c], Is.EqualTo(RefInverseCell(wide,r,c)), "case="+k+" row="+r+" col="+c);
            }
        }

        [Test]
        public void DiagonalInverseMatchesWideReferenceAtRepresentableBoundaries()
        {
            foreach (long raw in new long[] {-4294967297L, -4294967296L, -7, -4, -3, 3, 4, 7, 4294967296L, 4294967297L})
            {
                var m = TSMatrix4x4.Identity; m.M11 = FP.FromRaw(raw);
                Assert.That(TSMatrix4x4.TryInverse(m, out var inverse), Is.True);
                var numerator = System.Numerics.BigInteger.One << 64;
                var denominator = System.Numerics.BigInteger.Abs(new System.Numerics.BigInteger(raw));
                var q = System.Numerics.BigInteger.DivRem(numerator, denominator, out var remainder);
                if (remainder * 2 >= denominator) q++;
                if (raw < 0) q = -q;
                Assert.That(inverse.M11.RawValue, Is.EqualTo((long)q), "raw="+raw);
            }
            foreach (long raw in new long[] {-2, -1, 0, 1, 2})
            {
                var m = TSMatrix4x4.Identity; m.M11 = FP.FromRaw(raw);
                Assert.That(TSMatrix4x4.TryInverse(m, out var inverse), Is.False, "raw=" + raw);
            }
        }

        [Test]
        public void ThreeByThreeFastInverseMatchesExactReference()
        {
            var rng = new Random(192);
            for (int k = 0; k < 500; k++)
            {
                var a = new int[3,3]; var wide = new System.Numerics.BigInteger[3,3];
                for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) wide[r,c] = a[r,c] = rng.Next(-10, 11);
                var m = new TSMatrix(a[0,0],a[0,1],a[0,2],a[1,0],a[1,1],a[1,2],a[2,0],a[2,1],a[2,2]);
                bool success = TSMatrix.TryInverse(m, out var inv);
                Assert.That(success, Is.EqualTo(!RefDet(wide).IsZero));
                if (!success) continue;
                long[] actual = {inv.M11.RawValue,inv.M12.RawValue,inv.M13.RawValue,inv.M21.RawValue,
                    inv.M22.RawValue,inv.M23.RawValue,inv.M31.RawValue,inv.M32.RawValue,inv.M33.RawValue};
                for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++)
                    Assert.That(actual[r*3+c], Is.EqualTo(RefInverseCell(wide,r,c)), "case="+k+" row="+r+" col="+c);
            }
        }

        [Test]
        public void FractionalWideMatrixInversesMatchExactReference()
        {
            var rng = new Random(369);
            for (int k = 0; k < 120; k++)
            {
                var raw = new long[4,4]; var wide = new System.Numerics.BigInteger[4,4];
                for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++)
                    wide[r,c] = raw[r,c] = (r == c ? 4L * FP.ONE : 0) + (long)rng.Next(-1000000000, 1000000000);
                var m = new TSMatrix4x4(FP.FromRaw(raw[0,0]),FP.FromRaw(raw[0,1]),FP.FromRaw(raw[0,2]),FP.FromRaw(raw[0,3]),
                    FP.FromRaw(raw[1,0]),FP.FromRaw(raw[1,1]),FP.FromRaw(raw[1,2]),FP.FromRaw(raw[1,3]),
                    FP.FromRaw(raw[2,0]),FP.FromRaw(raw[2,1]),FP.FromRaw(raw[2,2]),FP.FromRaw(raw[2,3]),
                    FP.FromRaw(raw[3,0]),FP.FromRaw(raw[3,1]),FP.FromRaw(raw[3,2]),FP.FromRaw(raw[3,3]));
                Assert.That(TSMatrix4x4.TryInverse(m, out var inv), Is.True);
                long[] actual = { inv.M11.RawValue,inv.M12.RawValue,inv.M13.RawValue,inv.M14.RawValue,
                    inv.M21.RawValue,inv.M22.RawValue,inv.M23.RawValue,inv.M24.RawValue,
                    inv.M31.RawValue,inv.M32.RawValue,inv.M33.RawValue,inv.M34.RawValue,
                    inv.M41.RawValue,inv.M42.RawValue,inv.M43.RawValue,inv.M44.RawValue };
                var determinant = RefDet(wide);
                for (int row = 0; row < 4; row++) for (int col = 0; col < 4; col++)
                {
                    var minor = new System.Numerics.BigInteger[3,3];
                    for (int r = 0, rr = 0; r < 4; r++)
                    {
                        if (r == col) continue;
                        for (int c = 0, cc = 0; c < 4; c++) if (c != row) minor[rr,cc++] = wide[r,c];
                        rr++;
                    }
                    var numerator = RefDet(minor) << 64;
                    if (((row + col) & 1) != 0) numerator = -numerator;
                    var expected = System.Numerics.BigInteger.DivRem(numerator, determinant, out var remainder);
                    if (System.Numerics.BigInteger.Abs(remainder) * 2 >= System.Numerics.BigInteger.Abs(determinant))
                        expected += numerator.Sign == determinant.Sign ? 1 : -1;
                    Assert.That(actual[row*4+col], Is.EqualTo((long)expected), "case="+k+" row="+row+" col="+col);
                }
            }
        }

        private static bool RefRawInverse(System.Numerics.BigInteger[,] a, out long[] result)
        {
            int n = a.GetLength(0);
            result = new long[n*n];
            var determinant = RefDet(a);
            if (determinant.IsZero) return false;
            for (int row = 0; row < n; row++) for (int col = 0; col < n; col++)
            {
                var minor = new System.Numerics.BigInteger[n-1,n-1];
                for (int r = 0, rr = 0; r < n; r++)
                {
                    if (r == col) continue;
                    for (int c = 0, cc = 0; c < n; c++) if (c != row) minor[rr,cc++] = a[r,c];
                    rr++;
                }
                var numerator = RefDet(minor) << 64;
                if (((row + col) & 1) != 0) numerator = -numerator;
                var value = System.Numerics.BigInteger.DivRem(numerator, determinant, out var rem);
                if (System.Numerics.BigInteger.Abs(rem) * 2 >= System.Numerics.BigInteger.Abs(determinant))
                    value += numerator.Sign == determinant.Sign ? 1 : -1;
                if (value > FP.MaxValue.RawValue || value < FP.MinValue.RawValue) return false;
                result[row*n+col] = (long)value;
            }
            return true;
        }

        [Test]
        public void FractionalInversesMatchReferenceAcrossSharedBitScales()
        {
            var rng = new Random(8027);
            foreach (int shift in new[] { 0, 1, 8, 16, 24, 30, 32, 45, 59 })
            foreach (int n in new[] { 3, 4 })
            for (int iteration = 0; iteration < 45; iteration++)
            {
                var a = new System.Numerics.BigInteger[n,n]; var f = new FP[n,n];
                for (int r = 0; r < n; r++) for (int c = 0; c < n; c++)
                {
                    long raw = ((long)rng.Next(-5, 6)) << shift;
                    a[r,c] = raw; f[r,c] = FP.FromRaw(raw);
                }
                bool expected = RefRawInverse(a, out long[] want);
                bool actual; long[] got;
                if (n == 3)
                {
                    var m = new TSMatrix(f[0,0],f[0,1],f[0,2],f[1,0],f[1,1],f[1,2],f[2,0],f[2,1],f[2,2]);
                    actual = TSMatrix.TryInverse(m, out var x);
                    got = new[] {x.M11.RawValue,x.M12.RawValue,x.M13.RawValue,x.M21.RawValue,x.M22.RawValue,x.M23.RawValue,x.M31.RawValue,x.M32.RawValue,x.M33.RawValue};
                }
                else
                {
                    var m = new TSMatrix4x4(f[0,0],f[0,1],f[0,2],f[0,3],f[1,0],f[1,1],f[1,2],f[1,3],f[2,0],f[2,1],f[2,2],f[2,3],f[3,0],f[3,1],f[3,2],f[3,3]);
                    actual = TSMatrix4x4.TryInverse(m, out var x);
                    got = new[] {x.M11.RawValue,x.M12.RawValue,x.M13.RawValue,x.M14.RawValue,x.M21.RawValue,x.M22.RawValue,x.M23.RawValue,x.M24.RawValue,x.M31.RawValue,x.M32.RawValue,x.M33.RawValue,x.M34.RawValue,x.M41.RawValue,x.M42.RawValue,x.M43.RawValue,x.M44.RawValue};
                }
                Assert.That(actual, Is.EqualTo(expected), "n="+n+" shift="+shift+" case="+iteration);
                if (actual) Assert.That(got, Is.EqualTo(want), "n="+n+" shift="+shift+" case="+iteration);
            }
        }

        [Test]
        public void SmoothDampDefaultSpeedMovesTowardTarget()
        {
            FP velocity = FP.Zero;
            FP result = TSMath.SmoothDamp(0, 10, ref velocity, 1);
            Assert.That(result, Is.GreaterThan(FP.Zero).And.LessThan((FP)10));
            Assert.That(velocity, Is.GreaterThan(FP.Zero));
        }
    }
}
