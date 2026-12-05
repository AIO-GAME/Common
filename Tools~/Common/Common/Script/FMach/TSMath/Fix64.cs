using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace AIO.FMach
{
    /// <summary>
    /// Q31.32 fixed-point value. Three raw patterns represent NaN and infinities.
    /// Arithmetic propagates those patterns, while finite +, - and * wrap on overflow.
    /// NaN compares unordered via operators; Equals remains reflexive for collections.
    /// </summary>
    [Serializable]
    public partial struct FP : IEquatable<FP>, IComparable<FP>
    {
        public long _serializedValue;

        // Special raw values are reserved; this helper intentionally avoids FP equality.
        private static int SpecialKind(FP value)
        {
            long raw = value._serializedValue;
            return raw == MIN_VALUE ? 2 : raw == MIN_VALUE + 1 ? -1 : raw == MAX_VALUE ? 1 : 0;
        }

        private static bool TrySpecial(FP x, FP y, char operation, out FP result)
        {
            int a = SpecialKind(x), b = SpecialKind(y);
            result = Zero;
            if (a == 0 && b == 0 && !(operation == '/' && y.RawValue == 0) && !(operation == '%' && y.RawValue == 0)) return false;
            if (a == 2 || b == 2) { result = NaN; return true; }
            if (operation == '+' || operation == '-')
            {
                if (operation == '-') b = -b;
                result = a != 0 && b != 0 && a != b ? NaN : (a != 0 ? a : b) > 0 ? PositiveInfinity : NegativeInfinity;
                return true;
            }
            if (operation == '%')
            {
                result = a != 0 || y.RawValue == 0 ? NaN : x;
                return true;
            }
            if (operation == '*')
            {
                if ((a != 0 && y.RawValue == 0) || (b != 0 && x.RawValue == 0)) { result = NaN; return true; }
            }
            else if (operation == '/')
            {
                if ((a != 0 && b != 0) || (x.RawValue == 0 && y.RawValue == 0)) { result = NaN; return true; }
                if (b != 0) { result = Zero; return true; }
            }
            int signX = a != 0 ? a : (x.RawValue < 0 ? -1 : 1);
            int signY = b != 0 ? b : (y.RawValue < 0 ? -1 : 1);
            result = signX == signY ? PositiveInfinity : NegativeInfinity;
            return true;
        }


        /// <summary>
        /// Returns a number indicating the sign of a Fix64 number.
        /// Returns 1 if the value is positive, 0 if is 0, and -1 if it is negative.
        /// </summary>
        public static int Sign(FP value)
        {
            if (IsNaN(value)) throw new ArithmeticException("NaN has no sign.");
            return value._serializedValue < 0 ? -1 : value._serializedValue > 0 ? 1 : 0;
        }

        /// <summary>
        /// Returns the absolute value of a Fix64 number.
        /// Note: Abs(Fix64.MinValue) == Fix64.MaxValue.
        /// </summary>
        public static FP Abs(FP value)
        {
            if (IsNaN(value)) return NaN;
            if (IsInfinity(value)) return PositiveInfinity;
            if (value._serializedValue == MIN_VALUE) return MaxValue;

            // branchless implementation, see http://www.strchr.com/optimized_abs_function
            var mask = value._serializedValue >> 63;
            FP result;
            result._serializedValue = (value._serializedValue + mask) ^ mask;
            return result;
            //return new FP((value._serializedValue + mask) ^ mask);
        }

        /// <summary>
        /// Returns the absolute value of a Fix64 number.
        /// FastAbs(Fix64.MinValue) is undefined.
        /// </summary>
        public static FP FastAbs(FP value)
        {
            if (IsNaN(value)) return NaN;
            if (IsInfinity(value)) return PositiveInfinity;
            // branchless implementation, see http://www.strchr.com/optimized_abs_function
            var mask = value._serializedValue >> 63;
            FP result;
            result._serializedValue = (value._serializedValue + mask) ^ mask;
            return result;
            //return new FP((value._serializedValue + mask) ^ mask);
        }

        /// <summary>
        /// Returns the largest integer less than or equal to the specified number.
        /// </summary>
        public static FP Floor(FP value)
        {
            if (SpecialKind(value) != 0) return value;
            // Just zero out the fractional part
            FP result;
            result._serializedValue = (long)((ulong)value._serializedValue & 0xFFFFFFFF00000000);
            return result._serializedValue == MIN_VALUE ? MinValue : result;
            //return new FP((long)((ulong)value._serializedValue & 0xFFFFFFFF00000000));
        }

        /// <summary>
        /// Returns the smallest integral value that is greater than or equal to the specified number.
        /// </summary>
        public static FP Ceiling(FP value)
        {
            if (SpecialKind(value) != 0) return value;
            var hasFractionalPart = (value._serializedValue & 0x00000000FFFFFFFF) != 0;
            if (!hasFractionalPart) return value;
            long integral = (long)((ulong)value.RawValue & 0xFFFFFFFF00000000UL);
            return integral > MAX_VALUE - ONE ? MaxValue : FromRaw(integral + ONE);
        }

        /// <summary>
        /// Rounds a value to the nearest integral value.
        /// If the value is halfway between an even and an uneven value, returns the even value.
        /// </summary>
        public static FP Round(FP value)
        {
            if (SpecialKind(value) != 0) return value;
            var fractionalPart = value._serializedValue & 0x00000000FFFFFFFF;
            var integralPart = Floor(value);
            if (fractionalPart < 0x80000000)
            {
                return integralPart;
            }

            if (fractionalPart > 0x80000000)
            {
                return Ceiling(value);
            }

            // if number is halfway between two values, round to the nearest even number
            // this is the method used by System.Math.Round().
            return (integralPart._serializedValue & ONE) == 0
                ? integralPart
                : Ceiling(value);
        }

        /// <summary>
        /// Adds x and y without overflow checking; the raw result wraps.
        /// </summary>
        public static FP operator +(FP x, FP y)
        {
            if (TrySpecial(x, y, '+', out FP special)) return special;
            FP result;
            result._serializedValue = x._serializedValue + y._serializedValue;
            return result;
            //return new FP(x._serializedValue + y._serializedValue);
        }

        /// <summary>
        /// Adds x and y performing overflow checking. Should be inlined by the CLR.
        /// </summary>
        public static FP OverflowAdd(FP x, FP y)
        {
            if (TrySpecial(x, y, '+', out FP special)) return special;
            var xl = x._serializedValue;
            var yl = y._serializedValue;
            var sum = xl + yl;
            // if signs of operands are equal and signs of sum and x are different
            if (((~(xl ^ yl) & (xl ^ sum)) & MIN_VALUE) != 0)
            {
                sum = xl > 0 ? MaxValue.RawValue : MinValue.RawValue;
            }
            else if (sum > MaxValue.RawValue) sum = MaxValue.RawValue;
            else if (sum < MinValue.RawValue) sum = MinValue.RawValue;

            FP result;
            result._serializedValue = sum;
            return result;
            //return new FP(sum);
        }

        /// <summary>
        /// Adds x and y without performing overflow checking. Should be inlined by the CLR.
        /// </summary>
        public static FP FastAdd(FP x, FP y)
        {
            if (TrySpecial(x, y, '+', out FP special)) return special;
            FP result;
            result._serializedValue = x._serializedValue + y._serializedValue;
            return result;
            //return new FP(x._serializedValue + y._serializedValue);
        }

        /// <summary>
        /// Subtracts y from x without overflow checking; the raw result wraps.
        /// </summary>
        public static FP operator -(FP x, FP y)
        {
            if (TrySpecial(x, y, '-', out FP special)) return special;
            FP result;
            result._serializedValue = x._serializedValue - y._serializedValue;
            return result;
            //return new FP(x._serializedValue - y._serializedValue);
        }

        /// <summary>
        /// Subtracts y from x with saturation on overflow.
        /// </summary>
        public static FP OverflowSub(FP x, FP y)
        {
            if (TrySpecial(x, y, '-', out FP special)) return special;
            var xl = x._serializedValue;
            var yl = y._serializedValue;
            var diff = xl - yl;
            // if signs of operands are different and signs of sum and x are different
            if ((((xl ^ yl) & (xl ^ diff)) & MIN_VALUE) != 0)
            {
                diff = xl < 0 ? MinValue.RawValue : MaxValue.RawValue;
            }
            else if (diff > MaxValue.RawValue) diff = MaxValue.RawValue;
            else if (diff < MinValue.RawValue) diff = MinValue.RawValue;

            FP result;
            result._serializedValue = diff;
            return result;
            //return new FP(diff);
        }

        /// <summary>
        /// Subtracts y from x witout performing overflow checking. Should be inlined by the CLR.
        /// </summary>
        public static FP FastSub(FP x, FP y)
        {
            if (TrySpecial(x, y, '-', out FP special)) return special;
            return new FP(x._serializedValue - y._serializedValue);
        }

        static long AddOverflowHelper(long x, long y, ref bool overflow)
        {
            var sum = x + y;
            // x + y overflows if sign(x) ^ sign(y) != sign(sum)
            overflow |= ((x ^ y ^ sum) & MIN_VALUE) != 0;
            return sum;
        }

        public static FP operator *(FP x, FP y)
        {
            if (TrySpecial(x, y, '*', out FP special)) return special;
            var xl = x._serializedValue;
            var yl = y._serializedValue;

            var xlo = (ulong)(xl & 0x00000000FFFFFFFF);
            var xhi = xl >> FRACTIONAL_PLACES;
            var ylo = (ulong)(yl & 0x00000000FFFFFFFF);
            var yhi = yl >> FRACTIONAL_PLACES;

            var lolo = xlo * ylo;
            var lohi = (long)xlo * yhi;
            var hilo = xhi * (long)ylo;
            var hihi = xhi * yhi;

            var loResult = lolo >> FRACTIONAL_PLACES;
            var midResult1 = lohi;
            var midResult2 = hilo;
            var hiResult = hihi << FRACTIONAL_PLACES;

            var sum = (long)loResult + midResult1 + midResult2 + hiResult;
            FP result; // = default(FP);
            result._serializedValue = sum;
            return result;
        }

        /// <summary>
        /// Performs multiplication with saturation on overflow.
        /// </summary>
        public static FP OverflowMul(FP x, FP y)
        {
            if (TrySpecial(x, y, '*', out FP special)) return special;
            // Unsigned 64x64 -> 128 bit product, then arithmetic shift by 32.
            // This avoids BigInteger allocations in a frequently used primitive.
            unchecked
            {
                long xr = x.RawValue, yr = y.RawValue;
                ulong ux = (ulong)(xr < 0 ? -xr : xr), uy = (ulong)(yr < 0 ? -yr : yr);
                ulong x0 = ux & 0xFFFFFFFFUL, x1 = ux >> 32;
                ulong y0 = uy & 0xFFFFFFFFUL, y1 = uy >> 32;
                ulong p00 = x0 * y0, p01 = x0 * y1, p10 = x1 * y0;
                ulong lo = p00, part = p01 << 32;
                lo += part; ulong carry = lo < part ? 1UL : 0UL;
                part = p10 << 32; ulong previous = lo;
                lo += part; if (lo < previous) carry++;
                ulong hi = x1 * y1 + (p01 >> 32) + (p10 >> 32) + carry;
                bool negative = (xr < 0) != (yr < 0);
                if ((hi >> 32) != 0) return negative ? MinValue : MaxValue;
                ulong magnitude = (hi << 32) | (lo >> 32);
                if (magnitude > (ulong)MaxValue.RawValue) return negative ? MinValue : MaxValue;
                if (negative && (lo & 0xFFFFFFFFUL) != 0) magnitude++;
                if (magnitude > (ulong)MaxValue.RawValue) return negative ? MinValue : MaxValue;
                return FromRaw(negative ? -(long)magnitude : (long)magnitude);
            }
        }

        /// <summary>
        /// Performs multiplication without checking for overflow.
        /// Useful for performance-critical code where the values are guaranteed not to cause overflow
        /// </summary>
        public static FP FastMul(FP x, FP y)
        {
            if (TrySpecial(x, y, '*', out FP special)) return special;
            var xl = x._serializedValue;
            var yl = y._serializedValue;

            var xlo = (ulong)(xl & 0x00000000FFFFFFFF);
            var xhi = xl >> FRACTIONAL_PLACES;
            var ylo = (ulong)(yl & 0x00000000FFFFFFFF);
            var yhi = yl >> FRACTIONAL_PLACES;

            var lolo = xlo * ylo;
            var lohi = (long)xlo * yhi;
            var hilo = xhi * (long)ylo;
            var hihi = xhi * yhi;

            var loResult = lolo >> FRACTIONAL_PLACES;
            var midResult1 = lohi;
            var midResult2 = hilo;
            var hiResult = hihi << FRACTIONAL_PLACES;

            var sum = (long)loResult + midResult1 + midResult2 + hiResult;
            FP result; // = default(FP);
            result._serializedValue = sum;
            return result;
            //return new FP(sum);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int CountLeadingZeroes(ulong x)
        {
            if (x == 0) return 64;
            int result = 0;
            while ((x & 0xF000000000000000) == 0)
            {
                result += 4;
                x <<= 4;
            }

            while ((x & 0x8000000000000000) == 0)
            {
                result += 1;
                x <<= 1;
            }

            return result;
        }

        #region 运算符号

        /// <summary>Divides with rounding and finite overflow saturation. Division by zero yields
        /// signed infinity, except zero divided by zero, which yields NaN.</summary>
        public static FP operator /(FP x, FP y)
        {
            if (TrySpecial(x, y, '/', out FP special)) return special;
            var xl = x._serializedValue;
            var yl = y._serializedValue;

            if (yl == 0)
            {
                return PositiveInfinity;
            }

            var remainder = (ulong)(xl >= 0 ? xl : -xl);
            var divider = (ulong)(yl >= 0 ? yl : -yl);
            var quotient = 0UL;
            var bitPos = NUM_BITS / 2 + 1;


            // If the divider is divisible by 2^n, take advantage of it.
            while ((divider & 0xF) == 0 && bitPos >= 4)
            {
                divider >>= 4;
                bitPos -= 4;
            }

            while (remainder != 0 && bitPos >= 0)
            {
                int shift = CountLeadingZeroes(remainder);
                if (shift > bitPos)
                {
                    shift = bitPos;
                }

                remainder <<= shift;
                bitPos -= shift;

                var div = remainder / divider;
                remainder = remainder % divider;
                quotient += div << bitPos;

                // Detect overflow
                if ((div & ~(0xFFFFFFFFFFFFFFFF >> bitPos)) != 0)
                {
                    return ((xl ^ yl) & MIN_VALUE) == 0 ? MaxValue : MinValue;
                }

                remainder <<= 1;
                --bitPos;
            }

            // rounding
            if (quotient == ulong.MaxValue)
                return ((xl ^ yl) & MIN_VALUE) == 0 ? MaxValue : MinValue;
            ++quotient;
            if ((quotient >> 1) > (ulong)MaxValue.RawValue)
                return ((xl ^ yl) & MIN_VALUE) == 0 ? MaxValue : MinValue;
            var result = (long)(quotient >> 1);
            if (((xl ^ yl) & MIN_VALUE) != 0)
            {
                result = -result;
            }

            FP r;
            r._serializedValue = result;
            return r;
            //return new FP(result);
        }

        /// <summary>Returns the remainder; zero divisor or infinite dividend yields NaN.</summary>
        public static FP operator %(FP x, FP y)
        {
            if (TrySpecial(x, y, '%', out FP special)) return special;
            FP result;
            result._serializedValue = x._serializedValue == MIN_VALUE & y._serializedValue == -1
                ? 0
                : x._serializedValue % y._serializedValue;
            return result;
            //return new FP(
            //    x._serializedValue == MIN_VALUE & y._serializedValue == -1 ?
            //    0 :
            //    x._serializedValue % y._serializedValue);
        }

        public static FP operator -(FP x)
        {
            if (IsNaN(x)) return NaN;
            if (x.RawValue == MAX_VALUE) return NegativeInfinity;
            if (x.RawValue == MIN_VALUE + 1) return PositiveInfinity;
            return new FP(-x._serializedValue);
        }

        public static bool operator ==(FP x, FP y)
        {
            return !IsNaN(x) && !IsNaN(y) && x._serializedValue == y._serializedValue;
        }

        public static bool operator !=(FP x, FP y)
        {
            return IsNaN(x) || IsNaN(y) || x._serializedValue != y._serializedValue;
        }

        public static bool operator >(FP x, FP y)
        {
            return !IsNaN(x) && !IsNaN(y) && x._serializedValue > y._serializedValue;
        }

        public static bool operator <(FP x, FP y)
        {
            return !IsNaN(x) && !IsNaN(y) && x._serializedValue < y._serializedValue;
        }

        public static bool operator >=(FP x, FP y)
        {
            return !IsNaN(x) && !IsNaN(y) && x._serializedValue >= y._serializedValue;
        }

        public static bool operator <=(FP x, FP y)
        {
            return !IsNaN(x) && !IsNaN(y) && x._serializedValue <= y._serializedValue;
        }

        #endregion

        /// <summary>
        /// Performs modulo as fast as possible; throws if x == MinValue and y == -1.
        /// Use the operator (%) for a more reliable but slower modulo.
        /// </summary>
        public static FP FastMod(FP x, FP y)
        {
            if (TrySpecial(x, y, '%', out FP special)) return special;
            FP result;
            result._serializedValue = x._serializedValue % y._serializedValue;
            return result;
            //return new FP(x._serializedValue % y._serializedValue);
        }

        /// <summary>
        /// Returns the square root of a specified number.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// The argument was negative.
        /// </exception>
        public static FP Sqrt(FP x)
        {
            if (IsNaN(x)) return NaN;
            if (x.RawValue == MAX_VALUE) return PositiveInfinity;
            var xl = x._serializedValue;
            if (xl < 0)
            {
                // We cannot represent infinities like Single and Double, and Sqrt is
                // mathematically undefined for x < 0. So we just throw an exception.
                throw new ArgumentOutOfRangeException("Negative value passed to Sqrt", "x");
            }

            var num = (ulong)xl;
            var result = 0UL;

            // second-to-top bit
            var bit = 1UL << (NUM_BITS - 2);

            while (bit > num)
            {
                bit >>= 2;
            }

            // The main part is executed twice, in order to avoid
            // using 128 bit values in computations.
            for (var i = 0; i < 2; ++i)
            {
                // First we get the top 48 bits of the answer.
                while (bit != 0)
                {
                    if (num >= result + bit)
                    {
                        num -= result + bit;
                        result = (result >> 1) + bit;
                    }
                    else
                    {
                        result = result >> 1;
                    }

                    bit >>= 2;
                }

                if (i == 0)
                {
                    // Then process it again to get the lowest 16 bits.
                    if (num > (1UL << (NUM_BITS / 2)) - 1)
                    {
                        // The remainder 'num' is too large to be shifted left
                        // by 32, so we have to add 1 to result manually and
                        // adjust 'num' accordingly.
                        // num = a - (result + 0.5)^2
                        //       = num + result^2 - (result + 0.5)^2
                        //       = num - result - 0.5
                        num -= result;
                        num = (num << (NUM_BITS / 2)) - 0x80000000UL;
                        result = (result << (NUM_BITS / 2)) + 0x80000000UL;
                    }
                    else
                    {
                        num <<= (NUM_BITS / 2);
                        result <<= (NUM_BITS / 2);
                    }

                    bit = 1UL << (NUM_BITS / 2 - 2);
                }
            }

            // Finally, if next bit would have been 1, round the result upwards.
            if (num > result)
            {
                ++result;
            }

            FP r;
            r._serializedValue = (long)result;
            return r;
            //return new FP((long)result);
        }

        /// <summary>
        /// Returns the Sine of x.
        /// This function has about 9 decimals of accuracy for small values of x.
        /// It may lose accuracy as the value of x grows.
        /// Performance: about 25% slower than Math.Sin() in x64, and 200% slower in x86.
        /// </summary>
        public static FP Sin(FP x)
        {
            if (SpecialKind(x) != 0) return NaN;
            bool flipHorizontal, flipVertical;
            var clampedL = ClampSinValue(x._serializedValue, out flipHorizontal, out flipVertical);
            var clamped = new FP(clampedL);

            // Find the two closest values in the LUT and perform linear interpolation
            // This is what kills the performance of this function on x86 - x64 is fine though
            var rawIndex = FastMul(clamped, LutInterval);
            var roundedIndex = Round(rawIndex);
            var indexError = FastSub(rawIndex, roundedIndex);

            var nearestValue =
                new FP(SinLut[flipHorizontal ? SinLut.Length - 1 - (int)roundedIndex : (int)roundedIndex]);
            var secondNearestValue =
                new FP(SinLut[
                    flipHorizontal
                        ? SinLut.Length - 1 - (int)roundedIndex - Sign(indexError)
                        : (int)roundedIndex + Sign(indexError)]);

            var delta = FastMul(indexError, FastAbs(FastSub(nearestValue, secondNearestValue)))._serializedValue;
            var interpolatedValue = nearestValue._serializedValue + (flipHorizontal ? -delta : delta);
            var finalValue = flipVertical ? -interpolatedValue : interpolatedValue;

            //FP a2 = new FP(finalValue);
            FP a2;
            a2._serializedValue = finalValue;
            return a2;
        }

        /// <summary>
        /// Returns a rough approximation of the Sine of x.
        /// This is at least 3 times faster than Sin() on x86 and slightly faster than Math.Sin(),
        /// however its accuracy is limited to 4-5 decimals, for small enough values of x.
        /// </summary>
        public static FP FastSin(FP x)
        {
            if (SpecialKind(x) != 0) return NaN;
            bool flipHorizontal, flipVertical;
            var clampedL = ClampSinValue(x._serializedValue, out flipHorizontal, out flipVertical);

            // Here we use the fact that the SinLut table has a number of entries
            // equal to (PI_OVER_2 >> 15) to use the angle to index directly into it
            var rawIndex = (uint)(clampedL >> 15);
            if (rawIndex >= LUT_SIZE)
            {
                rawIndex = LUT_SIZE - 1;
            }

            var nearestValue = SinLut[flipHorizontal ? SinLut.Length - 1 - (int)rawIndex : (int)rawIndex];

            FP result;
            result._serializedValue = flipVertical ? -nearestValue : nearestValue;
            return result;
            //return new FP(flipVertical ? -nearestValue : nearestValue);
        }

        //[MethodImplAttribute(MethodImplOptions.AggressiveInlining)]
        public static long ClampSinValue(long angle, out bool flipHorizontal, out bool flipVertical)
        {
            // Clamp value to 0 - 2*PI using modulo; this is very slow but there's no better way AFAIK
            var clamped2Pi = angle % PI_TIMES_2;
            if (clamped2Pi < 0)
            {
                clamped2Pi += PI_TIMES_2;
            }

            // The LUT contains values for 0 - PiOver2; every other value must be obtained by
            // vertical or horizontal mirroring
            flipVertical = clamped2Pi >= PI;
            // obtain (angle % PI) from (angle % 2PI) - much faster than doing another modulo
            var clampedPi = clamped2Pi;
            while (clampedPi >= PI)
            {
                clampedPi -= PI;
            }

            flipHorizontal = clampedPi >= PI_OVER_2;
            // obtain (angle % PI_OVER_2) from (angle % PI) - much faster than doing another modulo
            var clampedPiOver2 = clampedPi;
            if (clampedPiOver2 >= PI_OVER_2)
            {
                clampedPiOver2 -= PI_OVER_2;
            }

            return clampedPiOver2;
        }

        /// <summary>
        /// Returns the cosine of x.
        /// See Sin() for more details.
        /// </summary>
        public static FP Cos(FP x)
        {
            if (SpecialKind(x) != 0) return NaN;
            var xl = x._serializedValue;
            var rawAngle = xl + (xl > 0 ? -PI - PI_OVER_2 : PI_OVER_2);
            FP a2 = Sin(new FP(rawAngle));
            return a2;
        }

        /// <summary>
        /// Returns a rough approximation of the cosine of x.
        /// See FastSin for more details.
        /// </summary>
        public static FP FastCos(FP x)
        {
            if (SpecialKind(x) != 0) return NaN;
            var xl = x._serializedValue;
            var rawAngle = xl + (xl > 0 ? -PI - PI_OVER_2 : PI_OVER_2);
            return FastSin(new FP(rawAngle));
        }

        /// <summary>
        /// Returns the tangent of x.
        /// </summary>
        /// <remarks>
        /// Near an odd multiple of PiOver2, uses a cotangent series. Exact poles return
        /// signed infinity; values whose finite result exceeds the range saturate.
        /// </remarks>
        public static FP Tan(FP x)
        {
            if (SpecialKind(x) != 0) return NaN;
            long reduced = x.RawValue % PI;
            if (reduced > PI_OVER_2) reduced -= PI;
            if (reduced < -PI_OVER_2) reduced += PI;
            long distance = PI_OVER_2 - Math.Abs(reduced);
            if (distance == 0) return reduced < 0 ? NegativeInfinity : PositiveInfinity;
            if (distance < ONE / 20)
            {
                FP d = FromRaw(distance);
                FP d2 = d * d;
                FP cot = One / d - d / (FP)3 - (d * d2) / (FP)45;
                return reduced < 0 ? -cot : cot;
            }
            var clampedPi = x._serializedValue % PI;
            var flip = false;
            if (clampedPi < 0)
            {
                clampedPi = -clampedPi;
                flip = true;
            }

            if (clampedPi > PI_OVER_2)
            {
                flip = !flip;
                clampedPi = PI_OVER_2 - (clampedPi - PI_OVER_2);
            }

            var clamped = new FP(clampedPi);

            // Find the two closest values in the LUT and perform linear interpolation
            var rawIndex = FastMul(clamped, LutInterval);
            var roundedIndex = Round(rawIndex);
            var indexError = FastSub(rawIndex, roundedIndex);

            var nearestValue = new FP(TanLut[(int)roundedIndex]);
            var secondNearestValue = new FP(TanLut[(int)roundedIndex + Sign(indexError)]);

            var delta = FastMul(indexError, FastAbs(FastSub(nearestValue, secondNearestValue)))._serializedValue;
            var interpolatedValue = nearestValue._serializedValue + delta;
            var finalValue = flip ? -interpolatedValue : interpolatedValue;
            FP a2 = new FP(finalValue);
            return a2;
        }

        /// <summary>
        /// Returns the arctan of of the specified number, calculated using Euler series
        /// This function has at least 7 decimals of accuracy.
        /// </summary>
        public static FP Atan(FP z)
        {
            if (IsNaN(z)) return NaN;
            if (IsInfinity(z)) return z.RawValue < 0 ? -PiOver2 : PiOver2;
            if (z.RawValue == 0) return Zero;

            // Force positive values for argument
            // Atan(-z) = -Atan(z).
            var neg = z.RawValue < 0;
            if (neg)
            {
                z = -z;
            }

            FP result;
            var two = (FP)2;
            var three = (FP)3;

            bool invert = z > One;
            if (invert) z = One / z;

            result = One;
            var term = One;

            var zSq = z * z;
            var zSq2 = zSq * two;
            var zSqPlusOne = zSq + One;
            var zSq12 = zSqPlusOne * two;
            var dividend = zSq2;
            var divisor = zSqPlusOne * three;

            for (var i = 2; i < 30; ++i)
            {
                term *= dividend / divisor;
                result += term;

                dividend += zSq2;
                divisor += zSq12;

                if (term.RawValue == 0) break;
            }

            result = result * z / zSqPlusOne;

            if (invert)
            {
                result = PiOver2 - result;
            }

            if (neg)
            {
                result = -result;
            }

            return result;
        }

        public static FP Atan2(FP y, FP x)
        {
            if (IsNaN(x) || IsNaN(y)) return NaN;
            if (IsInfinity(x) && IsInfinity(y))
            {
                FP quarter = PiOver2 / (FP)2;
                return y.RawValue > 0 ? (x.RawValue > 0 ? quarter : Pi - quarter) : (x.RawValue > 0 ? -quarter : quarter - Pi);
            }
            if (IsInfinity(y)) return y.RawValue > 0 ? PiOver2 : -PiOver2;
            if (IsInfinity(x)) return x.RawValue > 0 ? Zero : (y.RawValue < 0 ? -Pi : Pi);
            if (x.RawValue == 0)
                return y.RawValue > 0 ? PiOver2 : y.RawValue < 0 ? -PiOver2 : Zero;
            // Divide the smaller magnitude by the larger; no squared large ratio can overflow.
            ulong ax = x.RawValue < 0 ? unchecked((ulong)(-(x.RawValue + 1))) + 1 : (ulong)x.RawValue;
            ulong ay = y.RawValue < 0 ? unchecked((ulong)(-(y.RawValue + 1))) + 1 : (ulong)y.RawValue;
            if (ay <= ax)
            {
                FP angle = Atan(y / x);
                if (x.RawValue < 0) angle += y.RawValue < 0 ? -Pi : Pi;
                return angle;
            }

            return (y.RawValue < 0 ? -PiOver2 : PiOver2) - Atan(x / y);
        }

        public static FP Asin(FP value)
        {
            return FastSub(PiOver2, Acos(value));
        }

        /// <summary>
        /// Returns the arccos of of the specified number, calculated using Atan and Sqrt
        /// This function has at least 7 decimals of accuracy.
        /// </summary>
        public static FP Acos(FP x)
        {
            if (IsNaN(x)) return NaN;
            if (x < -One || x > One)
            {
                throw new ArgumentOutOfRangeException("Must between -FP.One and FP.One", "x");
            }

            if (x.RawValue == 0) return PiOver2;

            var result = Atan(Sqrt(One - x * x) / x);
            return x.RawValue < 0 ? result + Pi : result;
        }

        /// <summary>Converts an integer; out-of-range values throw instead of creating a reserved marker.</summary>
        public static implicit operator FP(long value)
        {
            if (value < -2147483647L || value > 2147483647L) throw new OverflowException("Integer is outside the finite FP range.");
            return FromRaw(value * ONE);
        }

        public static explicit operator long(FP value)
        {
            if (SpecialKind(value) != 0) throw new OverflowException("A special FP value cannot be converted to an integer.");
            return value._serializedValue >> FRACTIONAL_PLACES;
        }

        public static implicit operator FP(float value)
        {
            return (FP)(double)value;
        }

        public static explicit operator float(FP value)
        {
            return (float)(double)value;
        }

        public static implicit operator FP(double value)
        {
            if (double.IsNaN(value)) return NaN;
            if (double.IsPositiveInfinity(value)) return PositiveInfinity;
            if (double.IsNegativeInfinity(value)) return NegativeInfinity;
            if (value >= 2147483648.0 || value <= -2147483648.0)
                throw new OverflowException("Value is outside the finite FP range.");
            return FromRaw((long)(value * ONE));
        }

        public static explicit operator double(FP value)
        {
            if (IsNaN(value)) return double.NaN;
            if (value == PositiveInfinity) return double.PositiveInfinity;
            if (value == NegativeInfinity) return double.NegativeInfinity;
            return (double)value._serializedValue / ONE;
        }

        public static explicit operator FP(decimal value)
        {
            decimal raw = decimal.Truncate(value * ONE);
            if (raw < MinValue.RawValue || raw > MaxValue.RawValue) throw new OverflowException("Decimal is outside the finite FP range.");
            return FromRaw((long)raw);
        }

        public static implicit operator FP(int value)
        {
            return (FP)(long)value;
        }

        public static explicit operator decimal(FP value)
        {
            if (SpecialKind(value) != 0) throw new OverflowException("A special FP value cannot be converted to decimal.");
            return (decimal)value._serializedValue / ONE;
        }

        public float AsFloat()
        {
            return (float)this;
        }

        public int AsInt()
        {
            return (int)this;
        }

        public long AsLong()
        {
            return (long)this;
        }

        public double AsDouble()
        {
            return (double)this;
        }

        public decimal AsDecimal()
        {
            return (decimal)this;
        }

        public static float ToFloat(FP value)
        {
            return (float)value;
        }

        public static int ToInt(FP value)
        {
            return (int)value;
        }

        public static FP FromFloat(float value)
        {
            return (FP)value;
        }

        public static bool IsInfinity(FP value)
        {
            return SpecialKind(value) == -1 || SpecialKind(value) == 1;
        }

        public static bool IsNaN(FP value)
        {
            return value._serializedValue == MIN_VALUE;
        }

        /// <summary>Raw-value equality; unlike operator ==, NaN equals itself for collection use.</summary>
        public override bool Equals(object obj)
        {
            return obj is FP && ((FP)obj)._serializedValue == _serializedValue;
        }

        public override int GetHashCode()
        {
            return _serializedValue.GetHashCode();
        }

        public bool Equals(FP other)
        {
            return _serializedValue == other._serializedValue;
        }

        public int CompareTo(FP other)
        {
            return _serializedValue.CompareTo(other._serializedValue);
        }

        public override string ToString()
        {
            return ((float)this).ToString();
        }

        public string ToString(IFormatProvider provider)
        {
            return ((float)this).ToString(provider);
        }

        public string ToString(string format)
        {
            return ((float)this).ToString(format);
        }

        public static FP FromRaw(long rawValue)
        {
            return new FP(rawValue);
        }

        internal static void GenerateAcosLut()
        {
            using (var writer = new StreamWriter("Fix64AcosLut.cs"))
            {
                writer.Write(
                    @"namespace TrueSync {
    partial struct FP {
        public static readonly long[] AcosLut = new[] {");
                int lineCounter = 0;
                for (int i = 0; i < LUT_SIZE; ++i)
                {
                    var angle = i / ((float)(LUT_SIZE - 1));
                    if (lineCounter++ % 8 == 0)
                    {
                        writer.WriteLine();
                        writer.Write("            ");
                    }

                    var acos = Math.Acos(angle);
                    var rawValue = ((FP)acos)._serializedValue;
                    writer.Write($"0x{rawValue:X}L, ");
                }

                writer.Write(
                    @"
        };
    }
}");
            }
        }

        internal static void GenerateSinLut()
        {
            using (var writer = new StreamWriter("Fix64SinLut.cs"))
            {
                writer.Write(
                    @"namespace FixMath.NET {
    partial struct Fix64 {
        public static readonly long[] SinLut = new[] {");
                int lineCounter = 0;
                for (int i = 0; i < LUT_SIZE; ++i)
                {
                    var angle = i * Math.PI * 0.5 / (LUT_SIZE - 1);
                    if (lineCounter++ % 8 == 0)
                    {
                        writer.WriteLine();
                        writer.Write("            ");
                    }

                    var sin = Math.Sin(angle);
                    var rawValue = ((FP)sin)._serializedValue;
                    writer.Write($"0x{rawValue:X}L, ");
                }

                writer.Write(
                    @"
        };
    }
}");
            }
        }

        internal static void GenerateTanLut()
        {
            using (var writer = new StreamWriter("Fix64TanLut.cs"))
            {
                writer.Write(
                    @"namespace FixMath.NET {
    partial struct Fix64 {
        public static readonly long[] TanLut = new[] {");
                int lineCounter = 0;
                for (int i = 0; i < LUT_SIZE; ++i)
                {
                    var angle = i * Math.PI * 0.5 / (LUT_SIZE - 1);
                    if (lineCounter++ % 8 == 0)
                    {
                        writer.WriteLine();
                        writer.Write("            ");
                    }

                    var tan = Math.Tan(angle);
                    if (tan > (double)MaxValue || tan < 0.0)
                    {
                        tan = (double)MaxValue;
                    }

                    var rawValue = (((decimal)tan > (decimal)MaxValue || tan < 0.0) ? MaxValue : (FP)tan)
                        ._serializedValue;
                    writer.Write($"0x{rawValue:X}L, ");
                }

                writer.Write(
                    @"
        };
    }
}");
            }
        }

        /// <summary>
        /// The underlying integer representation
        /// </summary>
        public long RawValue
        {
            get { return _serializedValue; }
        }

        /// <summary>
        /// This is the constructor from raw value; it can only be used interally.
        /// </summary>
        /// <param name="rawValue"></param>
        private FP(long rawValue)
        {
            _serializedValue = rawValue;
        }

        public FP(int value)
        {
            _serializedValue = ((FP)(long)value)._serializedValue;
        }
    }
}