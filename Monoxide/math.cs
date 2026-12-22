using System;
using System.Runtime.InteropServices;

namespace Monoxide
{
    public static class math
    {
        public const float PI = 3.141592f;
        private const int SineTableLength = 4096;
        private const int SineTableIndexMask = SineTableLength - 1;
        private const float HalfPi = 1.57079637f;
        private const float ExpFloatScale = 12102203.16f;
        private const int ExpFloatBias = 1064866805;
        private const int SignBitMask = unchecked((int)0x80000000);
        private const int MagnitudeMask = 0x7FFFFFFF;
        private const int CubeRootMagic = 0x2A517D47;
        private const float OneThird = 0.33333334f;

        private static uint xorshiftState = 0x9E3779B9u;
        private static readonly float[] sineLookupTable = new float[SineTableLength];

        public static void SeedXorshift32(uint seed) => xorshiftState = seed;

        public static uint Xorshift32()
        {
            xorshiftState ^= xorshiftState << 13;
            xorshiftState ^= xorshiftState >> 17;
            xorshiftState ^= xorshiftState << 5;
            return xorshiftState;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct FloatBits
        {
            [FieldOffset(0)] public float asFloat;
            [FieldOffset(0)] public int asInt;
        }

        public static float FastExp(float exponent)
        {
            if (exponent < -87.3f) return 0f;
            if (exponent > 88.7f) return float.MaxValue;

            FloatBits bits = new FloatBits
            {
                asInt = (int)(ExpFloatScale * exponent) + ExpFloatBias
            };
            return bits.asFloat;
        }

        public static float FastCosh(float value)
        {
            float magnitude = Math.Abs(value);
            if (magnitude > 88.7f) return float.MaxValue;

            float expPositive = FastExp(magnitude);
            float expNegative = 1.0f / expPositive;
            return 0.5f * (expPositive + expNegative);
        }

        public static float FastAtan(float value)
        {
            float absValue = Math.Abs(value);
            bool useReciprocal = absValue > 1.0f;
            float reduced = useReciprocal ? (1.0f / absValue) : absValue;

            float reducedSquared = reduced * reduced;
            float polynomial = reduced * (
                0.9998660f + reducedSquared * (
                    -0.3302995f + reducedSquared * (
                        0.1801410f + reducedSquared * (
                            -0.0851330f + reducedSquared * 0.0208351f))));

            float angle = useReciprocal ? (HalfPi - polynomial) : polynomial;
            return value < 0f ? -angle : angle;
        }

        public static float FastCbrt(float value)
        {
            if (value == 0f) return 0f;

            FloatBits bits = new FloatBits { asFloat = value };
            int signBit = bits.asInt & SignBitMask;
            bits.asInt = ((bits.asInt & MagnitudeMask) / 3) + CubeRootMagic;
            bits.asInt |= signBit;

            float estimate = bits.asFloat;
            estimate = RefineCubeRoot(value, estimate);
            estimate = RefineCubeRoot(value, estimate);
            return estimate;
        }

        private static float RefineCubeRoot(float target, float estimate)
            => (2f * estimate + target / (estimate * estimate)) * OneThird;

        private static int ReflectCoordinate(int coordinate, int maxCoordinate)
        {
            if (maxCoordinate <= 0) return 0;

            int absCoordinate = Math.Abs(coordinate);
            int remainder = absCoordinate % maxCoordinate;
            bool isOddFold = (absCoordinate / maxCoordinate) % 2 != 0;
            return isOddFold ? maxCoordinate - remainder : remainder;
        }

        public static void Reflect2D(ref int x, ref int y, int width, int height)
        {
            x = ReflectCoordinate(x, width - 1);
            y = ReflectCoordinate(y, height - 1);
        }

        public static float FastSine(float radians)
        {
            int tableIndex = (int)(radians / (2.0f * PI) * SineTableLength);
            return sineLookupTable[tableIndex & SineTableIndexMask];
        }

        public static float FastCosine(float radians)
            => FastSine(radians + PI * 0.5f);

        public static void InitializeSine()
        {
            for (int i = 0; i < SineTableLength; i++)
            {
                float phase = (float)i / SineTableLength * PI * 2.0f;
                sineLookupTable[i] = (float)Math.Sin(phase);
            }
        }

        public static float SineWave(float sampleIndex, float frequency, float sampleCount)
        {
            float cycles = frequency * sampleIndex / sampleCount;
            return FastSine(2.0f * PI * cycles);
        }

        public static double Ldexp(double significand, int exponent)
            => significand * Math.Pow(2.0, exponent);

        public static double Expm1(double exponent)
            => Math.Exp(exponent) - 1.0;

        public static double Hypot(double x, double y)
            => Math.Sqrt(x * x + y * y);

        public static float SquareWave(float sampleIndex, float frequency, float sampleCount)
        {
            int halfCycleIndex = (int)(2.0f * frequency * (sampleIndex / sampleCount));
            return (halfCycleIndex % 2 == 0) ? 1.0f : -1.0f;
        }

        public static float TriangleWave(float sampleIndex, float frequency, float sampleCount)
        {
            double periodInSamples = sampleCount / frequency;
            double phase = sampleIndex / periodInSamples;
            return 4.0f * (float)Math.Abs(phase - Math.Floor(phase) - 0.5) - 1.0f;
        }

        public static float SawtoothWave(float sampleIndex, float frequency, float sampleCount)
        {
            double normalizedTime = sampleIndex / sampleCount;
            double periodInCycles = 1.0 / frequency;
            return (float)(normalizedTime % periodInCycles) * frequency * 2.0f - 1.0f;
        }
    }
}