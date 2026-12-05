using System.Numerics;

namespace AIO.FMach
{
    // Wide intermediates keep matrix determinants exact in raw integer units.
    internal static class FixedWide
    {
        // Diagonal matrices have exact reciprocal entries and need neither arrays nor BigInteger.
        private static bool TryReciprocal(FP value, out FP inverse)
        {
            inverse = FP.Zero;
            if (FP.IsNaN(value) || FP.IsInfinity(value)) return false;
            long raw = value.RawValue;
            // A raw magnitude of 1 or 2 has a reciprocal beyond the finite Q31.32 range.
            if (raw >= -2 && raw <= 2) return false;
            inverse = FP.One / value;
            return true;
        }

        internal static bool TryDiagonalInverse(TSMatrix m, out TSMatrix result, out bool handled)
        {
            result = default(TSMatrix);
            handled = m.M12.RawValue == 0 && m.M13.RawValue == 0 && m.M21.RawValue == 0 &&
                      m.M23.RawValue == 0 && m.M31.RawValue == 0 && m.M32.RawValue == 0;
            if (!handled) return false;
            if (!TryReciprocal(m.M11,out FP a) || !TryReciprocal(m.M22,out FP b) || !TryReciprocal(m.M33,out FP c)) return false;
            result = new TSMatrix(a,FP.Zero,FP.Zero, FP.Zero,b,FP.Zero, FP.Zero,FP.Zero,c);
            return true;
        }

        internal static bool TryDiagonalInverse(TSMatrix4x4 m, out TSMatrix4x4 result, out bool handled)
        {
            result = default(TSMatrix4x4);
            handled = m.M12.RawValue == 0 && m.M13.RawValue == 0 && m.M14.RawValue == 0 &&
                      m.M21.RawValue == 0 && m.M23.RawValue == 0 && m.M24.RawValue == 0 &&
                      m.M31.RawValue == 0 && m.M32.RawValue == 0 && m.M34.RawValue == 0 &&
                      m.M41.RawValue == 0 && m.M42.RawValue == 0 && m.M43.RawValue == 0;
            if (!handled) return false;
            if (!TryReciprocal(m.M11,out FP a) || !TryReciprocal(m.M22,out FP b) ||
                !TryReciprocal(m.M33,out FP c) || !TryReciprocal(m.M44,out FP d)) return false;
            result = new TSMatrix4x4(a,FP.Zero,FP.Zero,FP.Zero, FP.Zero,b,FP.Zero,FP.Zero,
                FP.Zero,FP.Zero,c,FP.Zero, FP.Zero,FP.Zero,FP.Zero,d);
            return true;
        }

        // Bounded integer matrices have exact 64-bit cofactors and require no arrays.
        private static bool TrySmall(FP value, int limit, out long raw)
        {
            long bits = value.RawValue;
            raw = bits >> FP.FRACTIONAL_PLACES;
            return (bits & 0xFFFFFFFFL) == 0 && raw >= -limit && raw <= limit;
        }
        private static long Det3(long a,long b,long c,long d,long e,long f,long g,long h,long i)
        { return a*(e*i-f*h)-b*(d*i-f*g)+c*(d*h-e*g); }
        internal static bool TrySmallInverse(TSMatrix matrix, out TSMatrix result, out bool handled)
        {
            result = default(TSMatrix);
            handled = false;
            if (!(TrySmall(matrix.M11, 512, out long v00) &&
                  TrySmall(matrix.M12, 512, out long v01) &&
                  TrySmall(matrix.M13, 512, out long v02) &&
                  TrySmall(matrix.M21, 512, out long v10) &&
                  TrySmall(matrix.M22, 512, out long v11) &&
                  TrySmall(matrix.M23, 512, out long v12) &&
                  TrySmall(matrix.M31, 512, out long v20) &&
                  TrySmall(matrix.M32, 512, out long v21) &&
                  TrySmall(matrix.M33, 512, out long v22))) return false;
            long c00 = v11*v22-v12*v21;
            long c01 = -(v10*v22-v12*v20);
            long c02 = v10*v21-v11*v20;
            long c10 = -(v01*v22-v02*v21);
            long c11 = v00*v22-v02*v20;
            long c12 = -(v00*v21-v01*v20);
            long c20 = v01*v12-v02*v11;
            long c21 = -(v00*v12-v02*v10);
            long c22 = v00*v11-v01*v10;
            long det = v00*c00 + v01*c01 + v02*c02;
            if (det > int.MaxValue || det < -int.MaxValue) return false;
            handled = true;
            if (det == 0) return false;
            FP d = (FP)(int)det;
            result = new TSMatrix(
                (FP)(int)c00 / d, (FP)(int)c10 / d, (FP)(int)c20 / d,
                (FP)(int)c01 / d, (FP)(int)c11 / d, (FP)(int)c21 / d,
                (FP)(int)c02 / d, (FP)(int)c12 / d, (FP)(int)c22 / d);
            return true;
        }

        internal static bool TrySmallInverse(TSMatrix4x4 matrix, out TSMatrix4x4 result, out bool handled)
        {
            result = default(TSMatrix4x4);
            handled = false;
            if (!(TrySmall(matrix.M11, 64, out long v00) &&
                  TrySmall(matrix.M12, 64, out long v01) &&
                  TrySmall(matrix.M13, 64, out long v02) &&
                  TrySmall(matrix.M14, 64, out long v03) &&
                  TrySmall(matrix.M21, 64, out long v10) &&
                  TrySmall(matrix.M22, 64, out long v11) &&
                  TrySmall(matrix.M23, 64, out long v12) &&
                  TrySmall(matrix.M24, 64, out long v13) &&
                  TrySmall(matrix.M31, 64, out long v20) &&
                  TrySmall(matrix.M32, 64, out long v21) &&
                  TrySmall(matrix.M33, 64, out long v22) &&
                  TrySmall(matrix.M34, 64, out long v23) &&
                  TrySmall(matrix.M41, 64, out long v30) &&
                  TrySmall(matrix.M42, 64, out long v31) &&
                  TrySmall(matrix.M43, 64, out long v32) &&
                  TrySmall(matrix.M44, 64, out long v33))) return false;
            long c00 = Det3(v11,v12,v13,v21,v22,v23,v31,v32,v33);
            long c01 = -(Det3(v10,v12,v13,v20,v22,v23,v30,v32,v33));
            long c02 = Det3(v10,v11,v13,v20,v21,v23,v30,v31,v33);
            long c03 = -(Det3(v10,v11,v12,v20,v21,v22,v30,v31,v32));
            long c10 = -(Det3(v01,v02,v03,v21,v22,v23,v31,v32,v33));
            long c11 = Det3(v00,v02,v03,v20,v22,v23,v30,v32,v33);
            long c12 = -(Det3(v00,v01,v03,v20,v21,v23,v30,v31,v33));
            long c13 = Det3(v00,v01,v02,v20,v21,v22,v30,v31,v32);
            long c20 = Det3(v01,v02,v03,v11,v12,v13,v31,v32,v33);
            long c21 = -(Det3(v00,v02,v03,v10,v12,v13,v30,v32,v33));
            long c22 = Det3(v00,v01,v03,v10,v11,v13,v30,v31,v33);
            long c23 = -(Det3(v00,v01,v02,v10,v11,v12,v30,v31,v32));
            long c30 = -(Det3(v01,v02,v03,v11,v12,v13,v21,v22,v23));
            long c31 = Det3(v00,v02,v03,v10,v12,v13,v20,v22,v23);
            long c32 = -(Det3(v00,v01,v03,v10,v11,v13,v20,v21,v23));
            long c33 = Det3(v00,v01,v02,v10,v11,v12,v20,v21,v22);
            long det = v00*c00 + v01*c01 + v02*c02 + v03*c03;
            if (det > int.MaxValue || det < -int.MaxValue) return false;
            handled = true;
            if (det == 0) return false;
            FP d = (FP)(int)det;
            result = new TSMatrix4x4(
                (FP)(int)c00 / d, (FP)(int)c10 / d, (FP)(int)c20 / d, (FP)(int)c30 / d,
                (FP)(int)c01 / d, (FP)(int)c11 / d, (FP)(int)c21 / d, (FP)(int)c31 / d,
                (FP)(int)c02 / d, (FP)(int)c12 / d, (FP)(int)c22 / d, (FP)(int)c32 / d,
                (FP)(int)c03 / d, (FP)(int)c13 / d, (FP)(int)c23 / d, (FP)(int)c33 / d);
            return true;
        }

        // Removing a shared binary factor keeps the exact integer problem smaller.
        private static int CommonShift(ulong bits)
        {
            if (bits == 0) return 0;
            int count = 0;
            while ((bits & 1UL) == 0) { bits >>= 1; count++; }
            return count;
        }

        private static bool Finite(long raw)
        {
            return raw != long.MinValue && raw != long.MinValue + 1 && raw != long.MaxValue;
        }

        private static BigInteger Det2(BigInteger a, BigInteger b, BigInteger c, BigInteger d)
        { return a * d - b * c; }

        private static BigInteger Det3(BigInteger a, BigInteger b, BigInteger c, BigInteger d, BigInteger e, BigInteger f, BigInteger g, BigInteger h, BigInteger i)
        { return a * (e*i-f*h) - b * (d*i-f*g) + c * (d*h-e*g); }

        // Rounds the exact rational result halfway away from zero and rejects reserved or overflowing values.
        private static bool TryRatio(BigInteger cofactor, BigInteger determinant, BigInteger absDeterminant, int shift, out FP result)
        {
            result = FP.Zero;
            if (cofactor.IsZero) return true;
            BigInteger numerator = cofactor << shift;
            BigInteger value = BigInteger.DivRem(numerator, determinant, out BigInteger remainder);
            if ((BigInteger.Abs(remainder) << 1) >= absDeterminant)
                value += numerator.Sign == determinant.Sign ? BigInteger.One : -BigInteger.One;
            if (value > FP.MaxValue.RawValue || value < FP.MinValue.RawValue) return false;
            result = FP.FromRaw((long)value);
            return true;
        }

        // The cofactors are computed once and reused for determinant and adjugate.
        internal static bool TryWideInverse(TSMatrix matrix, out TSMatrix result)
        {
            result = default(TSMatrix);
            long r00 = matrix.M11.RawValue;
            long r01 = matrix.M12.RawValue;
            long r02 = matrix.M13.RawValue;
            long r10 = matrix.M21.RawValue;
            long r11 = matrix.M22.RawValue;
            long r12 = matrix.M23.RawValue;
            long r20 = matrix.M31.RawValue;
            long r21 = matrix.M32.RawValue;
            long r22 = matrix.M33.RawValue;
            if (!Finite(r00) ||
                !Finite(r01) ||
                !Finite(r02) ||
                !Finite(r10) ||
                !Finite(r11) ||
                !Finite(r12) ||
                !Finite(r20) ||
                !Finite(r21) ||
                !Finite(r22)) return false;
            int common = CommonShift((ulong)r00 | (ulong)r01 | (ulong)r02 | (ulong)r10 | (ulong)r11 | (ulong)r12 | (ulong)r20 | (ulong)r21 | (ulong)r22);
            BigInteger v00 = r00 >> common;
            BigInteger v01 = r01 >> common;
            BigInteger v02 = r02 >> common;
            BigInteger v10 = r10 >> common;
            BigInteger v11 = r11 >> common;
            BigInteger v12 = r12 >> common;
            BigInteger v20 = r20 >> common;
            BigInteger v21 = r21 >> common;
            BigInteger v22 = r22 >> common;
            BigInteger c00 = Det2(v11,v12,v21,v22);
            BigInteger c01 = -Det2(v10,v12,v20,v22);
            BigInteger c02 = Det2(v10,v11,v20,v21);
            BigInteger c10 = -Det2(v01,v02,v21,v22);
            BigInteger c11 = Det2(v00,v02,v20,v22);
            BigInteger c12 = -Det2(v00,v01,v20,v21);
            BigInteger c20 = Det2(v01,v02,v11,v12);
            BigInteger c21 = -Det2(v00,v02,v10,v12);
            BigInteger c22 = Det2(v00,v01,v10,v11);
            BigInteger det = v00 * c00 + v01 * c01 + v02 * c02;
            if (det.IsZero) return false;
            BigInteger absDet = BigInteger.Abs(det);
            int resultShift = 64 - common;
            if (!TryRatio(c00, det, absDet, resultShift, out FP o00) ||
                !TryRatio(c10, det, absDet, resultShift, out FP o01) ||
                !TryRatio(c20, det, absDet, resultShift, out FP o02) ||
                !TryRatio(c01, det, absDet, resultShift, out FP o10) ||
                !TryRatio(c11, det, absDet, resultShift, out FP o11) ||
                !TryRatio(c21, det, absDet, resultShift, out FP o12) ||
                !TryRatio(c02, det, absDet, resultShift, out FP o20) ||
                !TryRatio(c12, det, absDet, resultShift, out FP o21) ||
                !TryRatio(c22, det, absDet, resultShift, out FP o22)) return false;
            result = new TSMatrix(
                o00, o01, o02,
                o10, o11, o12,
                o20, o21, o22);
            return true;
        }

        // The cofactors are computed once and reused for determinant and adjugate.
        internal static bool TryWideInverse(TSMatrix4x4 matrix, out TSMatrix4x4 result)
        {
            result = default(TSMatrix4x4);
            long r00 = matrix.M11.RawValue;
            long r01 = matrix.M12.RawValue;
            long r02 = matrix.M13.RawValue;
            long r03 = matrix.M14.RawValue;
            long r10 = matrix.M21.RawValue;
            long r11 = matrix.M22.RawValue;
            long r12 = matrix.M23.RawValue;
            long r13 = matrix.M24.RawValue;
            long r20 = matrix.M31.RawValue;
            long r21 = matrix.M32.RawValue;
            long r22 = matrix.M33.RawValue;
            long r23 = matrix.M34.RawValue;
            long r30 = matrix.M41.RawValue;
            long r31 = matrix.M42.RawValue;
            long r32 = matrix.M43.RawValue;
            long r33 = matrix.M44.RawValue;
            if (!Finite(r00) ||
                !Finite(r01) ||
                !Finite(r02) ||
                !Finite(r03) ||
                !Finite(r10) ||
                !Finite(r11) ||
                !Finite(r12) ||
                !Finite(r13) ||
                !Finite(r20) ||
                !Finite(r21) ||
                !Finite(r22) ||
                !Finite(r23) ||
                !Finite(r30) ||
                !Finite(r31) ||
                !Finite(r32) ||
                !Finite(r33)) return false;
            int common = CommonShift((ulong)r00 | (ulong)r01 | (ulong)r02 | (ulong)r03 | (ulong)r10 | (ulong)r11 | (ulong)r12 | (ulong)r13 | (ulong)r20 | (ulong)r21 | (ulong)r22 | (ulong)r23 | (ulong)r30 | (ulong)r31 | (ulong)r32 | (ulong)r33);
            BigInteger v00 = r00 >> common;
            BigInteger v01 = r01 >> common;
            BigInteger v02 = r02 >> common;
            BigInteger v03 = r03 >> common;
            BigInteger v10 = r10 >> common;
            BigInteger v11 = r11 >> common;
            BigInteger v12 = r12 >> common;
            BigInteger v13 = r13 >> common;
            BigInteger v20 = r20 >> common;
            BigInteger v21 = r21 >> common;
            BigInteger v22 = r22 >> common;
            BigInteger v23 = r23 >> common;
            BigInteger v30 = r30 >> common;
            BigInteger v31 = r31 >> common;
            BigInteger v32 = r32 >> common;
            BigInteger v33 = r33 >> common;
            BigInteger c00 = Det3(v11,v12,v13,v21,v22,v23,v31,v32,v33);
            BigInteger c01 = -Det3(v10,v12,v13,v20,v22,v23,v30,v32,v33);
            BigInteger c02 = Det3(v10,v11,v13,v20,v21,v23,v30,v31,v33);
            BigInteger c03 = -Det3(v10,v11,v12,v20,v21,v22,v30,v31,v32);
            BigInteger c10 = -Det3(v01,v02,v03,v21,v22,v23,v31,v32,v33);
            BigInteger c11 = Det3(v00,v02,v03,v20,v22,v23,v30,v32,v33);
            BigInteger c12 = -Det3(v00,v01,v03,v20,v21,v23,v30,v31,v33);
            BigInteger c13 = Det3(v00,v01,v02,v20,v21,v22,v30,v31,v32);
            BigInteger c20 = Det3(v01,v02,v03,v11,v12,v13,v31,v32,v33);
            BigInteger c21 = -Det3(v00,v02,v03,v10,v12,v13,v30,v32,v33);
            BigInteger c22 = Det3(v00,v01,v03,v10,v11,v13,v30,v31,v33);
            BigInteger c23 = -Det3(v00,v01,v02,v10,v11,v12,v30,v31,v32);
            BigInteger c30 = -Det3(v01,v02,v03,v11,v12,v13,v21,v22,v23);
            BigInteger c31 = Det3(v00,v02,v03,v10,v12,v13,v20,v22,v23);
            BigInteger c32 = -Det3(v00,v01,v03,v10,v11,v13,v20,v21,v23);
            BigInteger c33 = Det3(v00,v01,v02,v10,v11,v12,v20,v21,v22);
            BigInteger det = v00 * c00 + v01 * c01 + v02 * c02 + v03 * c03;
            if (det.IsZero) return false;
            BigInteger absDet = BigInteger.Abs(det);
            int resultShift = 64 - common;
            if (!TryRatio(c00, det, absDet, resultShift, out FP o00) ||
                !TryRatio(c10, det, absDet, resultShift, out FP o01) ||
                !TryRatio(c20, det, absDet, resultShift, out FP o02) ||
                !TryRatio(c30, det, absDet, resultShift, out FP o03) ||
                !TryRatio(c01, det, absDet, resultShift, out FP o10) ||
                !TryRatio(c11, det, absDet, resultShift, out FP o11) ||
                !TryRatio(c21, det, absDet, resultShift, out FP o12) ||
                !TryRatio(c31, det, absDet, resultShift, out FP o13) ||
                !TryRatio(c02, det, absDet, resultShift, out FP o20) ||
                !TryRatio(c12, det, absDet, resultShift, out FP o21) ||
                !TryRatio(c22, det, absDet, resultShift, out FP o22) ||
                !TryRatio(c32, det, absDet, resultShift, out FP o23) ||
                !TryRatio(c03, det, absDet, resultShift, out FP o30) ||
                !TryRatio(c13, det, absDet, resultShift, out FP o31) ||
                !TryRatio(c23, det, absDet, resultShift, out FP o32) ||
                !TryRatio(c33, det, absDet, resultShift, out FP o33)) return false;
            result = new TSMatrix4x4(
                o00, o01, o02, o03,
                o10, o11, o12, o13,
                o20, o21, o22, o23,
                o30, o31, o32, o33);
            return true;
        }

        // Scale by the largest component before squaring, keeping tiny and huge vectors in range.
        internal static FP Length(FP x, FP y, FP z, FP w)
        {
            if (FP.IsNaN(x) || FP.IsNaN(y) || FP.IsNaN(z) || FP.IsNaN(w)) return FP.NaN;
            if (FP.IsInfinity(x) || FP.IsInfinity(y) || FP.IsInfinity(z) || FP.IsInfinity(w)) return FP.PositiveInfinity;
            FP scale = TSMath.Max(TSMath.Max(FP.Abs(x), FP.Abs(y)), TSMath.Max(FP.Abs(z), FP.Abs(w)));
            if (scale.RawValue == 0) return FP.Zero;
            if (scale >= FP.Half && scale <= (FP)512)
                return FP.Sqrt(x * x + y * y + z * z + w * w);
            x /= scale; y /= scale; z /= scale; w /= scale;
            return FP.OverflowMul(scale, FP.Sqrt(x * x + y * y + z * z + w * w));
        }

        // Two-word unsigned arithmetic keeps distance exact without heap allocation.
        private struct Wide128
        {
            internal ulong Hi, Lo;
            internal Wide128(ulong hi, ulong lo) { Hi = hi; Lo = lo; }
        }

        private static Wide128 Square(ulong x)
        {
            unchecked
            {
                ulong lo = x & 0xFFFFFFFFUL, hi = x >> 32;
                ulong p00 = lo * lo, p01 = lo * hi, p11 = hi * hi;
                ulong low = p00, part = p01 << 32;
                low += part; ulong carry = low < part ? 1UL : 0UL;
                ulong prev = low; low += part; if (low < prev) carry++;
                return new Wide128(p11 + (p01 >> 32) * 2 + carry, low);
            }
        }

        private static bool AddSquare(ref Wide128 sum, ulong magnitude)
        {
            if (magnitude > (ulong)FP.MaxValue.RawValue) return false;
            unchecked
            {
                Wide128 square = Square(magnitude);
                ulong low = sum.Lo + square.Lo;
                ulong carry = low < sum.Lo ? 1UL : 0UL;
                ulong high = sum.Hi + square.Hi;
                if (high < sum.Hi || high + carry < high) return false;
                sum = new Wide128(high + carry, low);
                return true;
            }
        }

        private static ulong Difference(long a, long b)
        {
            unchecked { return a >= b ? (ulong)a - (ulong)b : (ulong)b - (ulong)a; }
        }

        // Restoring square root consumes two bits per iteration and rounds to nearest.
        private static ulong SqrtRounded(Wide128 value)
        {
            Wide128 remainder = new Wide128(0, 0);
            ulong root = 0;
            for (int i = 0; i < 64; i++)
            {
                ulong pair = value.Hi >> 62;
                value.Hi = (value.Hi << 2) | (value.Lo >> 62); value.Lo <<= 2;
                remainder.Hi = (remainder.Hi << 2) | (remainder.Lo >> 62);
                remainder.Lo = (remainder.Lo << 2) | pair;
                Wide128 trial = new Wide128(root >> 62, (root << 2) | 1UL);
                if (remainder.Hi > trial.Hi || (remainder.Hi == trial.Hi && remainder.Lo >= trial.Lo))
                {
                    ulong borrow = remainder.Lo < trial.Lo ? 1UL : 0UL;
                    remainder.Lo -= trial.Lo; remainder.Hi -= trial.Hi + borrow;
                    root = (root << 1) | 1UL;
                }
                else root <<= 1;
            }
            if (remainder.Hi != 0 || remainder.Lo > root) root++;
            return root;
        }

        // Differences are widened before subtraction; opposing large coordinates cannot wrap.
        internal static FP Distance(FP ax, FP ay, FP az, FP aw, FP bx, FP by, FP bz, FP bw, bool squared)
        {
            if (FP.IsNaN(ax) || FP.IsNaN(ay) || FP.IsNaN(az) || FP.IsNaN(aw) ||
                FP.IsNaN(bx) || FP.IsNaN(by) || FP.IsNaN(bz) || FP.IsNaN(bw)) return FP.NaN;
            if (FP.IsInfinity(ax) || FP.IsInfinity(ay) || FP.IsInfinity(az) || FP.IsInfinity(aw) ||
                FP.IsInfinity(bx) || FP.IsInfinity(by) || FP.IsInfinity(bz) || FP.IsInfinity(bw))
            {
                if ((FP.IsInfinity(ax) && ax == bx) || (FP.IsInfinity(ay) && ay == by) ||
                    (FP.IsInfinity(az) && az == bz) || (FP.IsInfinity(aw) && aw == bw)) return FP.NaN;
                return FP.PositiveInfinity;
            }
            Wide128 sum = new Wide128(0, 0);
            if (!AddSquare(ref sum, Difference(ax.RawValue, bx.RawValue)) ||
                !AddSquare(ref sum, Difference(ay.RawValue, by.RawValue)) ||
                !AddSquare(ref sum, Difference(az.RawValue, bz.RawValue)) ||
                !AddSquare(ref sum, Difference(aw.RawValue, bw.RawValue))) return FP.MaxValue;
            if (squared)
            {
                if (sum.Hi >= 0x80000000UL) return FP.MaxValue;
                ulong raw = (sum.Hi << 32) | (sum.Lo >> 32);
                return raw > (ulong)FP.MaxValue.RawValue ? FP.MaxValue : FP.FromRaw((long)raw);
            }
            Wide128 maxSquare = Square((ulong)FP.MaxValue.RawValue);
            if (sum.Hi > maxSquare.Hi || (sum.Hi == maxSquare.Hi && sum.Lo >= maxSquare.Lo)) return FP.MaxValue;
            return FP.FromRaw((long)SqrtRounded(sum));
        }

        // Compare squared raw integers without saturating the length first.
        internal static bool ExceedsLength(FP x, FP y, FP z, FP w, FP limit)
        {
            if (FP.IsInfinity(limit)) return false;
            if (FP.IsInfinity(x) || FP.IsInfinity(y) || FP.IsInfinity(z) || FP.IsInfinity(w)) return true;
            BigInteger sum = (BigInteger)x.RawValue * x.RawValue + (BigInteger)y.RawValue * y.RawValue +
                             (BigInteger)z.RawValue * z.RawValue + (BigInteger)w.RawValue * w.RawValue;
            return sum > (BigInteger)limit.RawValue * limit.RawValue;
        }

        internal static FP LengthSquared(FP x, FP y, FP z, FP w)
        {
            if (FP.IsNaN(x) || FP.IsNaN(y) || FP.IsNaN(z) || FP.IsNaN(w)) return FP.NaN;
            if (FP.IsInfinity(x) || FP.IsInfinity(y) || FP.IsInfinity(z) || FP.IsInfinity(w)) return FP.PositiveInfinity;
            BigInteger sum = (BigInteger)x.RawValue * x.RawValue + (BigInteger)y.RawValue * y.RawValue +
                             (BigInteger)z.RawValue * z.RawValue + (BigInteger)w.RawValue * w.RawValue;
            sum >>= FP.FRACTIONAL_PLACES;
            return sum > FP.MaxValue.RawValue ? FP.MaxValue : FP.FromRaw((long)sum);
        }

        internal static void Normalize(ref FP x, ref FP y, ref FP z, ref FP w)
        {
            if (FP.IsNaN(x) || FP.IsNaN(y) || FP.IsNaN(z) || FP.IsNaN(w) ||
                FP.IsInfinity(x) || FP.IsInfinity(y) || FP.IsInfinity(z) || FP.IsInfinity(w))
            { x = y = z = w = FP.NaN; return; }
            FP scale = TSMath.Max(TSMath.Max(FP.Abs(x), FP.Abs(y)), TSMath.Max(FP.Abs(z), FP.Abs(w)));
            if (scale.RawValue == 0) return;
            if (scale >= FP.Half && scale <= (FP)512)
            {
                FP factor = FP.One / FP.Sqrt(x * x + y * y + z * z + w * w);
                x *= factor; y *= factor; z *= factor; w *= factor;
                return;
            }
            x /= scale; y /= scale; z /= scale; w /= scale;
            FP length = FP.Sqrt(x * x + y * y + z * z + w * w);
            x /= length; y /= length; z /= length; w /= length;
        }
    }
}
