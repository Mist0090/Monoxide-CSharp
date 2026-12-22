using System;
using System.Drawing;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using static Monoxide.API;
using static Monoxide.color;
using static Monoxide.main;
using static Monoxide.math;
using static Monoxide.rdtsc;

namespace Monoxide
{
    public unsafe static class payloads
    {
        public const int TIMER_DELAY = 100;
        public const int PAYLOAD_MS = 10000;
        public const int PAYLOAD_TIME = PAYLOAD_MS / TIMER_DELAY;
        public const int SYNTH_LENGTH = 16;
        public delegate void GDI_SHADER(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst);
        public delegate void GDI_SHADER_OPERATION(int t, int w, int h, Rectangle rcBounds, IntPtr hdcDst, IntPtr hdcTemp);
        public struct GDI_SHADER_PARAMS
        {
            public GDI_SHADER pGdiShader;
            public GDI_SHADER_OPERATION pPreGdiShader;
            public GDI_SHADER_OPERATION pPostGdiShader;
            public GDI_SHADER_PARAMS(GDI_SHADER pGdiShader, GDI_SHADER_OPERATION pPreGdiShader = null, GDI_SHADER_OPERATION pPostGdiShader = null)
            {
                this.pGdiShader = pGdiShader;
                this.pPreGdiShader = pPreGdiShader;
                this.pPostGdiShader = pPostGdiShader;
            }
        }
        public delegate void AUDIO_SEQUENCE(int nSamplesPerSec, int nSampleCount, short[] psSamples);
        public delegate void AUDIO_SEQUENCE_OPERATION(int nSamplesPerSec);

        public struct AUDIO_SEQUENCE_PARAMS
        {
            public int nSamplesPerSec;
            public int nSampleCount;
            public AUDIO_SEQUENCE pAudioSequence;
            public AUDIO_SEQUENCE_OPERATION pPreAudioOp;
            public AUDIO_SEQUENCE_OPERATION pPostAudioOp;
            public AUDIO_SEQUENCE_PARAMS(int samplesPerSec, int sampleCount, AUDIO_SEQUENCE seq, AUDIO_SEQUENCE_OPERATION pre = null, AUDIO_SEQUENCE_OPERATION post = null)
            {
                nSamplesPerSec = samplesPerSec;
                nSampleCount = sampleCount;
                pAudioSequence = seq;
                pPreAudioOp = pre;
                pPostAudioOp = post;
            }
        }

        public static AUDIO_SEQUENCE_PARAMS[] pAudioSequences = new AUDIO_SEQUENCE_PARAMS[25];

        public static void AudioPayloadThread()
        {
            while (true)
            {
                int[] piOrder = new int[SYNTH_LENGTH];
                int nRandIndex;
                int nNumber;

                for (int i = 0; i < SYNTH_LENGTH; i++)
                {
                    piOrder[i] = i;
                }

                for (int i = 0; i < SYNTH_LENGTH; i++)
                {
                    nRandIndex = (int)(Xorshift32() % 16);
                    nNumber = piOrder[nRandIndex];
                    piOrder[nRandIndex] = piOrder[i];
                    piOrder[i] = nNumber;
                }

                for (int i = 0; i < SYNTH_LENGTH; i++)
                {
                    ExecuteAudioSequence(
                        pAudioSequences[i].nSamplesPerSec,
                        pAudioSequences[i].nSampleCount,
                        pAudioSequences[i].pAudioSequence,
                        pAudioSequences[i].pPreAudioOp,
                        pAudioSequences[i].pPostAudioOp);
                }
            }
        }

        public static void AudioSequenceThread(object pAudioParamsObj)
        {
            AUDIO_SEQUENCE_PARAMS pAudioParams = (AUDIO_SEQUENCE_PARAMS)pAudioParamsObj;
            ExecuteAudioSequence(
                pAudioParams.nSamplesPerSec,
                pAudioParams.nSampleCount,
                pAudioParams.pAudioSequence,
                pAudioParams.pPreAudioOp,
                pAudioParams.pPostAudioOp);
        }

        public static void ExecuteAudioSequence(int nSamplesPerSec, int nSampleCount, AUDIO_SEQUENCE pAudioSequence, AUDIO_SEQUENCE_OPERATION pPreAudioOp, AUDIO_SEQUENCE_OPERATION pPostAudioOp)
        {
            short[] psSamples = new short[nSampleCount * 2];

            if (pPreAudioOp != null)
            {
                pPreAudioOp(nSamplesPerSec);
            }

            pAudioSequence(nSamplesPerSec, nSampleCount, psSamples);

            if (pPostAudioOp != null)
            {
                pPostAudioOp(nSamplesPerSec);
            }

            int dataBytes = nSampleCount * 2;
            using (var ms = new MemoryStream(44 + dataBytes))
            using (var writer = new BinaryWriter(ms, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataBytes);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));

                // fmt チャンク (16bit モノラル PCM)
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);                     // fmtチャンクサイズ
                writer.Write((short)1);               // 1 = 非圧縮PCM
                writer.Write((short)1);               // チャンネル数 = 1 (モノラル)
                writer.Write(nSamplesPerSec);         // サンプリングレート
                writer.Write(nSamplesPerSec * 2);     // バイトレート
                writer.Write((short)2);               // ブロックアライン
                writer.Write((short)16);              // ビット深度 = 16bit

                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataBytes);

                byte[] rawBytes = new byte[dataBytes];
                Buffer.BlockCopy(psSamples, 0, rawBytes, 0, dataBytes);
                writer.Write(rawBytes);

                ms.Position = 0;

                using (var player = new SoundPlayer(ms))
                {
                    player.PlaySync();
                }
            }
        }

        public static void AudioSequence1(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount; t++)
            {
                int nFreq = (int)(FastSine((float)t / 10f) * 100f + 500f);
                float fSine = FastSine((float)t / 10f) * (float)nSamplesPerSec;
                psSamples[t] = (short)((short)(TriangleWave(t, nFreq, (float)nSamplesPerSec * 5f + fSine) * (float)short.MaxValue * .1f) +
                    (short)(SquareWave(t, nFreq, nSampleCount) * (float)short.MaxValue * .2f));
            }
        }

        public static void AudioSequence2(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount * 2; t++)
            {
                byte bFreq = (byte)((t | t % 255 | t % 257) + (t & t >> 8) + (t * (42 & t >> 10)) + ((t % ((t >> 8 | t >> 16) + 1)) ^ t));
                Buffer.SetByte(psSamples, t, bFreq);
            }
        }

        public static void AudioSequence3(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            int nCubeRoot = (int)FastCbrt((float)nSampleCount) + 1;

            for (int z = 0; z < nCubeRoot; z++)
            {
                for (int y = 0; y < nCubeRoot; y++)
                {
                    for (int x = 0; x < nCubeRoot; x++)
                    {
                        int nIndex = z * nCubeRoot * nCubeRoot + y * nCubeRoot + x;
                        if (nIndex >= nSampleCount)
                            continue;

                        int nFreq = (int)((float)(y & z & x) * FastSine((float)(z * y * x) / 100f));
                        psSamples[nIndex] = (short)(
                            (short)(SquareWave(y + z * x, (nFreq % 500) + 1000, nSamplesPerSec) * (float)short.MaxValue * .3f) +
                            (short)(SawtoothWave(x | z, (150 - (nFreq % 200) / 4) + 800, nSamplesPerSec) * (float)short.MaxValue * .3f) +
                            (short)(TriangleWave((float)(x & y & z) + (SquareWave(x + y, nFreq % 50, nSamplesPerSec) * nSamplesPerSec),
                                (nFreq % 50) / 10 + 50, nSamplesPerSec) * (float)short.MaxValue * .3f)
                        );
                    }
                }
            }
        }

        public static void AudioSequence4(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount; t++)
            {
                int nFreq = (int)(FastSine((float)t / (1000f - t / (nSampleCount / 1000))) * 100f + 500f);
                psSamples[t] = (short)(SquareWave(t, nFreq, nSampleCount) * (float)short.MaxValue * .1f);
            }
        }

        public static void AudioSequence5(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount; t++)
            {
                short sFreq = (short)(t * (t >> (t >> 13 & t)));
                psSamples[t] = sFreq;
            }
        }

        public static void AudioSequence6(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount * 2; t++)
            {
                byte bFreq = (byte)((t & ((t >> 18) + ((t >> 11) & t))) * t + (((t >> 8 & t) - (t >> 3 & t >> 8 | t >> 16)) & 128));
                Buffer.SetByte(psSamples, t, bFreq);
            }
        }

        public static void AudioSequence7(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount * 2; t++)
            {
                byte bFreq = (byte)(((t >> 12 & t >> 8) >> (t >> 20 & t >> 12)) * t);
                Buffer.SetByte(psSamples, t, bFreq);
            }
        }

        public static void AudioSequence8(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            short sRand = (short)Xorshift32();

            for (int t = 0; t < nSampleCount; t++)
            {
                int nRand = (nSampleCount - t * 2) / 512;
                if (nRand < 24)
                    nRand = 24;

                if (Xorshift32() % (uint)nRand == 0)
                {
                    sRand = (short)Xorshift32();
                }

                int partA = (short)(SawtoothWave(t, sRand, nSampleCount) * (float)short.MaxValue * 0.1f) & ~sRand;

                int partB = ((short)Xorshift32() >> 12)
                          + (short)(SineWave((int)(Xorshift32() % (uint)nSampleCount), nRand ^ sRand, nSampleCount) * (float)short.MaxValue * 0.1f)
                          + (short)(TriangleWave(t, 3000, nSampleCount) * (float)short.MaxValue);

                psSamples[t] = (short)(partA | partB);
            }
        }

        public static void AudioSequence9(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            int nSquareRoot = (int)Math.Sqrt(nSampleCount) + 1;
            for (int y = 0; y < nSquareRoot; y++)
            {
                for (int x = 0; x < nSquareRoot; x++)
                {
                    int nIndex = y * nSquareRoot + x;
                    if (nIndex >= nSampleCount)
                        continue;

                    int nFreq = (int)((float)(y | x) * FastSine((float)(y * x) / 1000f));
                    psSamples[nIndex] =
                        (short)(SquareWave(y & x, (nFreq % 500) + 1000, nSamplesPerSec) * (float)short.MaxValue * .3f);
                }
            }
        }

        public static void AudioSequence10(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount * 2; t++)
            {
                float w = (float)Math.Pow(2.0, (float)(t >> 8 & t >> 13));
                byte bFreq = (byte)((t << ((t >> 1 | t >> 8) ^ (t >> 13)) | (t >> 8 & t >> 16) * t >> 4) + ((t * (t >> 7 | t >> 10)) >> (t >> 18 & t)) + (t * t) / ((t ^ t >> 12) + 1) + ((128 / ((byte)w + 1) & t) > 1 ? (byte)w * t : -(byte)w * (t + 1)));
                Buffer.SetByte(psSamples, t, bFreq);
            }
        }

        public static void AudioSequence11(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount * 2; t++)
            {
                byte bFreq = (byte)((t * ((t >> 8 & t >> 3) >> (t >> 16 & t))) + ((t * (t >> 8 & t >> 3)) >> (t >> 16 & t)));
                Buffer.SetByte(psSamples, t, bFreq);
            }
        }

        public static void AudioSequence12(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount; t++)
            {
                psSamples[t] = (short)(
                    (short)(SawtoothWave(Timestamp() % 1500, 1500, nSampleCount) * (float)short.MaxValue * .3f) ^
                    ((short)(SawtoothWave(t % 10, t % 1000, nSampleCount) * (float)short.MaxValue * .1f) >> 8)
                );
            }
        }

        public static void AudioSequence13(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            for (int t = 0; t < nSampleCount; t++)
            {
                psSamples[t] = (short)((short)(SawtoothWave(Timestamp() % 1500, 1500, nSampleCount) * (float)short.MaxValue * .3f) ^
                    ((short)(SawtoothWave(t % 10, t % 1000, nSampleCount) * (float)short.MaxValue * .1f) >> 8));
            }
        }

        public static void AudioSequence14(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            int nSquareRoot = (int)Math.Sqrt(nSampleCount) + 1;
            for (int y = 0; y < nSquareRoot; y++)
            {
                for (int x = 0; x < nSquareRoot; x++)
                {
                    int nIndex = y * nSquareRoot + x;
                    if (nIndex >= nSampleCount)
                        continue;

                    int nFreq = (int)((float)(y | x) * FastCosine((float)(y & x) / 10f));
                    psSamples[nIndex] = (short)(SineWave(y + x, (nFreq % 1000) + 1000, nSamplesPerSec) * (float)short.MaxValue * .3f);
                }
            }
        }

        public static void AudioSequence15(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            int nSquareRoot = (int)Math.Sqrt(nSampleCount) + 1;
            for (int y = 0; y < nSquareRoot; y++)
            {
                for (int x = 0; x < nSquareRoot; x++)
                {
                    int nIndex = y * nSquareRoot + x;
                    if (nIndex >= nSampleCount)
                        continue;

                    int nFreq = (int)((float)(y - x) * FastCosine((float)(y * x) / 10f));
                    psSamples[nIndex] = (short)(SineWave(y % (x + 1), (nFreq % 100) + 100, nSamplesPerSec) * (float)short.MaxValue * .3f);
                }
            }
        }

        public static void AudioSequence16(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            int nSquareRoot = (int)Math.Sqrt(nSampleCount) + 1;
            for (int y = 0; y < nSquareRoot; y++)
            {
                for (int x = 0; x < nSquareRoot; x++)
                {
                    int nIndex = y * nSquareRoot + x;
                    if (nIndex >= nSampleCount)
                        continue;

                    int nFreq = (int)((float)(y ^ x) * FastExp(FastCosh(FastAtan((float)(y | x) / 10f))) * 2f);
                    psSamples[nIndex] = (short)(SineWave(y - (x % (y + 1)), (nFreq % 100) + 500, nSamplesPerSec) * (float)short.MaxValue * .3f);
                }
            }
        }

        public static void FinalAudioSequence(int nSamplesPerSec, int nSampleCount, short[] psSamples)
        {
            int nCubeRoot = (int)FastCbrt((float)nSampleCount) + 1;
            for (int z = 0; z < nCubeRoot; z++)
            {
                for (int y = 0; y < nCubeRoot; y++)
                {
                    for (int x = 0; x < nCubeRoot; x++)
                    {
                        int nIndex = z * nCubeRoot * nCubeRoot + y * nCubeRoot + x;
                        if (nIndex >= nSampleCount)
                            continue;

                        int nFreq = (int)((float)(y & x) * FastSine((float)z / (float)nCubeRoot + (float)x + (float)nCounter * (float)y) * 2f);
                        psSamples[nIndex] = (short)(SquareWave(nIndex, nFreq, nSamplesPerSec) * (float)(short.MaxValue) * .3f);
                    }
                }
            }
        }

        public static GDI_SHADER_PARAMS[] pGdiShaders = new GDI_SHADER_PARAMS[25];

        static int nShaderThreeSeed = 0;
        public static void GdiShaderThread(object pGdiShaderParamsObj)
        {
            GDI_SHADER_PARAMS pGdiShaderParams = (GDI_SHADER_PARAMS)pGdiShaderParamsObj;

            if (pGdiShaderParams.pGdiShader == GdiShader3)
            {
                nShaderThreeSeed = (int)Xorshift32();
            }

            ExecuteGdiShader(hdcDesktop, rcScrBounds, PAYLOAD_TIME, 5, pGdiShaderParams.pGdiShader,
                pGdiShaderParams.pPreGdiShader, pGdiShaderParams.pPostGdiShader);
        }

        static void ExecuteGdiShader(IntPtr hdcDst, Rectangle rcBounds, int nTime, int nDelay, GDI_SHADER pGdiShader, GDI_SHADER_OPERATION pPreGdiShader, GDI_SHADER_OPERATION pPostGdiShader)
        {
            int nWidth = rcBounds.Right - rcBounds.Left;
            int nHeight = rcBounds.Bottom - rcBounds.Top;
            int nSize = (int)(nWidth * nHeight * Marshal.SizeOf(typeof(RGBQUAD)));

            BITMAPINFO bmi = new BITMAPINFO();
            bmi.biSize = Marshal.SizeOf(typeof(BITMAPINFO));
            bmi.biBitCount = 32;
            bmi.biPlanes = 1;
            bmi.biWidth = nWidth;
            bmi.biHeight = nHeight;

            RGBQUAD* prgbSrc = (RGBQUAD*)Marshal.AllocHGlobal(nSize).ToPointer();
            RGBQUAD* prgbDst;

            IntPtr hdcTemp = CreateCompatibleDC(hdcDst);
            IntPtr hbmTemp = CreateDIBSection(hdcDst, ref bmi, 0, out prgbDst, IntPtr.Zero, 0);

            IntPtr hOldBitmap = SelectObject(hdcTemp, hbmTemp);
            try
            {
                for (int i = 0, j = nCounter; (j + nTime) > nCounter; i++)
                {
                    if (pPreGdiShader == null)
                    {
                        BitBlt(hdcTemp, 0, 0, nWidth, nHeight, hdcDst, rcBounds.Left, rcBounds.Top, SRCCOPY);
                    }
                    else
                    {
                        pPreGdiShader(i, nWidth, nHeight, rcBounds, hdcDst, hdcTemp);
                    }

                    CopyMemory((IntPtr)prgbSrc, (IntPtr)prgbDst, (uint)nSize);

                    pGdiShader(i, nWidth, nHeight, hdcDst, hbmTemp, prgbSrc, prgbDst);

                    if (pPostGdiShader == null)
                    {
                        BitBlt(hdcDst, rcBounds.Left, rcBounds.Top, nWidth, nHeight, hdcTemp, 0, 0, SRCCOPY);
                    }
                    else
                    {
                        pPostGdiShader(i, nWidth, nHeight, rcBounds, hdcDst, hdcTemp);
                    }

                    if (nDelay != 0)
                    {
                        Thread.Sleep(nDelay);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal((IntPtr)prgbSrc);
                SelectObject(hdcTemp, hOldBitmap);
                DeleteObject(hbmTemp);
                DeleteDC(hdcTemp);
            }
        }
        public static void GdiShader1(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            uint u;
            uint v;
            float div = (float)t / 30f;
            float a = FastSine(div) * 5f;
            float b = FastCosine(div) * 5f;
            int ia = (int)a;
            int ib = (int)b;
            RGBQUAD rgbDst;

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    u = unchecked((uint)(x + ia)) % (uint)w;
                    v = unchecked((uint)(y + ib)) % (uint)h;

                    int srcIndex = rowOffset + x;
                    rgbDst = prgbSrc[v * (uint)w + u];

                    rgbDst.r = (byte)(rgbDst.r + (~prgbSrc[srcIndex].r / 32));
                    rgbDst.g = (byte)(rgbDst.g + (~prgbSrc[srcIndex].g / 32));
                    rgbDst.b = (byte)(rgbDst.b + (~prgbSrc[srcIndex].b / 32));

                    prgbDst[srcIndex] = rgbDst;
                }
            }
        }

        public static void PostGdiShader1(int t, int w, int h, Rectangle rcBounds, IntPtr hdcDst, IntPtr hdcTemp)
        {
            if (t % 256 == 0)
            {
                RedrawWindow(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, RDW_ERASE | RDW_INVALIDATE | RDW_ALLCHILDREN);
            }
            else
            {
                BitBlt(hdcDst, rcBounds.Left, rcBounds.Top, w, h, hdcTemp, 0, 0, SRCCOPY);
            }
        }

        public static void GdiShader2(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            uint u;
            uint v;
            RGBQUAD rgbDst;
            float div = (float)t / 4f;

            for (int y = 0; y < h; y++)
            {
                float _y = (float)y / 20f;
                int rowOffset = y * w;

                for (int x = 0; x < w; x++)
                {
                    float a = FastSine(div + _y) * 10f;
                    float b = FastCosine(div + (float)x / 20f) * 40f;

                    u = unchecked((uint)(x + (int)a)) % (uint)w;
                    v = unchecked((uint)(y + (int)b)) % (uint)h;

                    rgbDst = prgbSrc[rowOffset + (int)u];

                    uint denom = unchecked((uint)((0x101010 | (t & y) | ((t & x) << 8) | (t << 16)) + 1));
                    uint rgb = denom != 0 ? (prgbSrc[(int)v * w + x].rgb / denom) : 0;
                    if (rgb == 0)
                    {
                        rgb = 2;
                    }

                    rgbDst.rgb /= rgb;
                    if (rgbDst.rgb == 0)
                    {
                        rgbDst.rgb = 0xFFFFFF;
                    }

                    prgbDst[rowOffset + x] = rgbDst;
                }
            }
        }

        public static void PostGdiShader2(int t, int w, int h, Rectangle rcBounds, IntPtr hdcDst, IntPtr hdcTemp)
        {
            if (t % 16 == 0)
            {
                RedrawWindow(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, RDW_ERASE | RDW_INVALIDATE | RDW_ALLCHILDREN);
            }
            else
            {
                BitBlt(hdcDst, rcBounds.Left, rcBounds.Top, w, h, hdcTemp, 0, 0, SRCCOPY);
            }
        }

        public static void GdiShader3(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            uint u;
            uint v;
            RGBQUAD rgbDst;
            HSLCOLOR hsl;
            float _t = (float)t / 10f;
            float invSum = 1f / (((float)w + (float)h) * 64f);

            for (int y = 0; y < h; y++)
            {
                float _y = (float)y / 25f;
                int rowOffset = y * w;

                for (int x = 0; x < w; x++)
                {
                    float a = FastCosine(_y + _t) * 16f;

                    u = unchecked((uint)(x + (int)a)) % (uint)w;
                    v = unchecked((uint)y) % (uint)h;

                    int srcIndex = rowOffset + x;
                    rgbDst = prgbSrc[(int)v * w + (int)u];

                    const float f = 1f / 8f;
                    const float invF = 1f - f;
                    float r = (float)prgbSrc[srcIndex].r * f + (float)rgbDst.r * invF;
                    float g = (float)prgbSrc[srcIndex].g * f + (float)rgbDst.g * invF;
                    float b = (float)prgbSrc[srcIndex].b * f + (float)rgbDst.b * invF;

                    rgbDst.rgb = (uint)((byte)b | ((byte)g << 8) | ((byte)r << 16));
                    hsl = RGBToHSL(rgbDst);
                    hsl.h = (float)(((double)hsl.h + 1.0 / 45.0 + ((float)x + (float)y) * invSum) % 1.0);
                    prgbDst[srcIndex] = HSLToRGB(hsl);
                }
            }
        }

        public static void PostGdiShader3(int t, int w, int h, Rectangle rcBounds, IntPtr hdcDst, IntPtr hdcTemp)
        {
            BitBlt(hdcDst, rcBounds.Left, rcBounds.Top, w, h, hdcTemp, 0, 0, SRCCOPY);

            t += nShaderThreeSeed;
            int x = t * 16;
            int y = t * 16;

            for (int i = 64; i > 8; i -= 8)
            {
                IntPtr hbrBall = CreateSolidBrush(0x0000FF);
                IntPtr hpenBall = CreatePen(PS_SOLID, 2, 0xFFFFFF);

                IntPtr hOldBrush = SelectObject(hdcDst, hbrBall);
                IntPtr hOldPen = SelectObject(hdcDst, hpenBall);

                Reflect2D(ref x, ref y, w, h);
                Ellipse(hdcDst, x + rcBounds.Left - i, y + rcBounds.Top - i, x + rcBounds.Left + i, y + rcBounds.Top + i);

                SelectObject(hdcDst, hOldBrush);
                SelectObject(hdcDst, hOldPen);
                DeleteObject(hbrBall);
                DeleteObject(hpenBall);
            }
        }

        public static void PostGdiShader4(int t, int w, int h, Rectangle rcBounds, IntPtr hdcDst, IntPtr hdcTemp)
        {
            BitBlt(hdcDst, rcBounds.Left, rcBounds.Top, w, h, hdcTemp, 0, 0, SRCCOPY);

            if (t % 8 == 0)
            {
                RedrawWindow(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, RDW_ERASE | RDW_INVALIDATE | RDW_ALLCHILDREN);
            }
        }

        public static void GdiShader4(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            float _t = (float)t / 5000f;
            float a = (float)t / 50f;
            float b = FastSine(a) * _t;
            float c = FastCosine(a) * _t;
            float centerX = (float)w / 2f;
            float centerY = (float)h / 2f;

            while (b < 0f) b += PI * 2f;
            while (c < 0f) c += PI * 2f;

            float cosB = FastCosine(b);
            float sinC = FastSine(c);
            bool invert = ((t / 32) % 2) != 0;

            for (int y = 0; y < h; y++)
            {
                float dy = y - centerY;
                int rowOffset = y * w;

                for (int x = 0; x < w; x++)
                {
                    float dx = x - centerX;
                    int u = unchecked((int)(dx * cosB - dy * sinC + centerX));
                    int v = unchecked((int)(dx * sinC + dy * cosB + centerY));

                    Reflect2D(ref u, ref v, w, h);

                    int srcIndex = rowOffset + x;
                    RGBQUAD rgbDst = prgbSrc[v * w + u];
                    rgbDst.rgb ^= prgbSrc[srcIndex].rgb;

                    if (invert)
                    {
                        rgbDst.rgb = ~rgbDst.rgb;
                    }

                    prgbDst[srcIndex] = rgbDst;
                }
            }
        }

        public static void GdiShader5(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    uint u = unchecked((uint)~((x + t) & y)) % (uint)w;
                    uint v = unchecked((uint)~((y + t) & x)) % (uint)h;

                    int srcIndex = rowOffset + x;
                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    rgbDst.rgb ^= prgbSrc[srcIndex].rgb;

                    prgbDst[srcIndex] = rgbDst;
                }
            }
        }

        public static void GdiShader6(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            float div = (float)t / 20f;
            float a = FastCosine(div) * 2f * PI;
            int ia = (int)a;
            bool bShiftDir = (Xorshift32() & 1) != 0;
            uint bChannels = Xorshift32() & 7;

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    float b = (float)(x + y + t * 32) / 100f;
                    float c = FastSine(a + b) * 10f;

                    int u = x + ia;
                    int v = y + (int)c;
                    Reflect2D(ref u, ref v, w, h);

                    int srcIndex = v * w + x;
                    RGBQUAD rgbDst = prgbSrc[srcIndex];

                    if (bShiftDir)
                        rgbDst.rgb <<= 1;
                    else
                        rgbDst.rgb >>= 1;

                    RGBQUAD rgbSrc = prgbSrc[srcIndex];
                    rgbDst.rgb ^= rgbSrc.rgb;

                    if ((bChannels & 1) != 0) rgbDst.b |= rgbSrc.b;
                    if ((bChannels & 2) != 0) rgbDst.g |= rgbSrc.g;
                    if ((bChannels & 4) != 0) rgbDst.r |= rgbSrc.r;

                    prgbDst[rowOffset + u] = rgbDst;
                }
            }
        }

        public static void GdiShader7(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            bool bOperation = (Xorshift32() % 3) != 0;

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    uint u = unchecked((uint)((x + t * 2) ^ (y + t * 8) ^ t)) % (uint)w;
                    uint v = unchecked((uint)(((x + t * 8) + (y + t * 2)) ^ t)) % (uint)h;

                    int srcIndex = rowOffset + x;
                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    RGBQUAD rgbSrc = prgbSrc[srcIndex];

                    if (bOperation)
                    {
                        rgbDst.rgb |= rgbSrc.rgb;
                    }
                    else
                    {
                        rgbDst.rgb &= rgbSrc.rgb;
                    }

                    prgbDst[srcIndex] = rgbDst;
                }
            }
        }

        public static void PostGdiShader5(int t, int w, int h, Rectangle rcBounds, IntPtr hdcDst, IntPtr hdcTemp)
        {
            if (t % 4 == 0)
            {
                RedrawWindow(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, RDW_ERASE | RDW_INVALIDATE | RDW_ALLCHILDREN);
            }
            else
            {
                BitBlt(hdcDst, rcBounds.Left, rcBounds.Top, w, h, hdcTemp, 0, 0, NOTSRCCOPY);
            }
        }

        public static void PreGdiShader1(int t, int w, int h, Rectangle rcBounds, IntPtr hdcDst, IntPtr hdcTemp)
        {
            BitBlt(hdcTemp, 0, 0, w, h, hdcDst, rcBounds.Left, rcBounds.Top, SRCCOPY);

            for (int i = 0; i < 5; i++)
            {
                int nBlockSize = (int)(Xorshift32() % 129) + 128;
                int nNewBlockSize = nBlockSize + (int)(Xorshift32() % 17) + 16;

                int maxW = Math.Max(1, w - nBlockSize);
                int maxH = Math.Max(1, h - nBlockSize);
                int x = (int)(Xorshift32() % (uint)maxW);
                int y = (int)(Xorshift32() % (uint)maxH);

                int offset = (nNewBlockSize - nBlockSize) / 2;
                StretchBlt(hdcTemp, x - offset, y - offset,
                    nNewBlockSize, nNewBlockSize, hdcTemp, x, y, nBlockSize, nBlockSize, SRCCOPY);
            }
        }

        public static void GdiShader8(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            float div = (float)t / 10f;
            float a = FastSine(div) * 32f;
            float b = FastCosine(div) * 32f;
            const float f = 1f / 4f;
            const float invF = 1f - f;
            int ia = (int)a;
            int ib = (int)b;

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                int yTerm = (int)(h * 16f);

                for (int x = 0; x < w; x++)
                {
                    int u = x + ia + yTerm;
                    int v = y + ib;

                    Reflect2D(ref u, ref v, w, h);

                    int srcIndex = rowOffset + x;
                    RGBQUAD rgbDst = prgbSrc[v * w + u];
                    RGBQUAD rgbSrc = prgbSrc[srcIndex];

                    if (rgbSrc.rgb == 0)
                    {
                        rgbSrc.rgb = 1;
                    }

                    uint modDenom = (rgbSrc.rgb << 8) + 1;
                    if (modDenom != 0)
                    {
                        rgbDst.rgb &= rgbDst.rgb % modDenom;
                    }

                    float _r = (float)rgbDst.r * f + (float)rgbSrc.r * invF;
                    float _g = (float)rgbDst.g * f + (float)rgbSrc.g * invF;
                    float _b = (float)rgbDst.b * f + (float)rgbSrc.b * invF;
                    rgbDst.rgb = (uint)((byte)_b | ((byte)_g << 8) | ((byte)_r << 16));

                    HSLCOLOR hsl = RGBToHSL(rgbDst);
                    hsl.h = (float)(((double)hsl.h + (double)(x + y) / 100000.0 + 0.05) % 1.0);
                    hsl.s = 1f;

                    if (hsl.l < .2f)
                    {
                        hsl.l += .2f;
                    }

                    prgbDst[srcIndex] = HSLToRGB(hsl);
                }
            }
        }

        public static void PostGdiShader6(int t, int w, int h, Rectangle rcBounds, IntPtr hdcDst, IntPtr hdcTemp)
        {
            if (t % 32 == 0)
            {
                RedrawWindow(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, RDW_ERASE | RDW_INVALIDATE | RDW_ALLCHILDREN);
            }
            else
            {
                BitBlt(hdcDst, rcBounds.Left, rcBounds.Top, w, h, hdcTemp, 0, 0, SRCCOPY);
            }
        }

        public static void GdiShader9(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            float div = (float)t / 10f;
            float a = FastSine(div) * 32f;
            float b = FastCosine(div) * 32f;
            const float f = 1f / 32f;
            const float invF = 1f - f;
            int ia = (int)a;
            int ib = (int)b;
            int yTerm = (int)(h * 16f);

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    int u = x + ia + yTerm;
                    int v = y + ib;

                    Reflect2D(ref u, ref v, w, h);

                    int srcIndex = rowOffset + x;
                    RGBQUAD rgbDst = prgbSrc[v * w + u];
                    RGBQUAD rgbSrc = prgbSrc[srcIndex];

                    if (rgbSrc.rgb == 0)
                    {
                        rgbSrc.rgb = 1;
                    }

                    uint modDenom = (rgbSrc.rgb << 8) + 1;
                    if (modDenom != 0)
                    {
                        rgbDst.rgb &= rgbDst.rgb % modDenom;
                    }

                    float _r = (float)rgbDst.r * f + (float)rgbSrc.r * invF;
                    float _g = (float)rgbDst.g * f + (float)rgbSrc.g * invF;
                    float _b = (float)rgbDst.b * f + (float)rgbSrc.b * invF;
                    rgbDst.rgb = (uint)((byte)_b | ((byte)_g << 8) | ((byte)_r << 16));

                    HSLCOLOR hsl = RGBToHSL(rgbDst);
                    hsl.h /= 1.0125f;
                    hsl.s /= 1.0125f;
                    hsl.l /= 1.0125f;

                    prgbDst[srcIndex] = HSLToRGB(hsl);
                }
            }
        }

        public static void GdiShader10(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            const float f = 1f / 64f;
            const float invF = 1f - f;

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                int uShift = ((t + y) % 64) * -1;

                for (int x = 0; x < w; x++)
                {
                    uint u = unchecked((uint)(x + uShift)) % (uint)w;
                    uint v = unchecked((uint)(y + ((t + x) % 64))) % (uint)h;

                    int srcIndex = rowOffset + x;
                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    RGBQUAD rgbSrc = prgbSrc[srcIndex];

                    float _r = (float)rgbDst.r * f + (float)rgbSrc.r * invF;
                    float _g = (float)rgbDst.g * f + (float)rgbSrc.g * invF;
                    float _b = (float)rgbDst.b * f + (float)rgbSrc.b * invF;
                    rgbDst.rgb = (uint)((byte)_b | ((byte)_g << 8) | ((byte)_r << 16));

                    HSLCOLOR hsl = RGBToHSL(rgbDst);
                    hsl.s = .5f;
                    hsl.l *= 1.125f;

                    if (hsl.l > .5f)
                    {
                        hsl.l -= .5f;
                    }

                    if (hsl.l < .25f)
                    {
                        hsl.l += .25f;
                    }

                    prgbDst[srcIndex] = HSLToRGB(hsl);
                }
            }
        }

        public static void GdiShader11(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            const float f = 1f / 4f;
            const float invF = 1f - f;
            int divH = Math.Max(1, h / 16);
            int divW = Math.Max(1, w / 16);

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    uint u = unchecked((uint)(x + y / divH));
                    uint v = unchecked((uint)(y + (int)u / divW));
                    u = unchecked((uint)(x + (int)v / divH));

                    u %= (uint)w;
                    v %= (uint)h;

                    int srcIndex = rowOffset + x;
                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    RGBQUAD rgbSrc = prgbSrc[srcIndex];

                    float _r = (float)rgbDst.r * f + (float)rgbSrc.r * invF;
                    float _g = (float)rgbDst.g * f + (float)rgbSrc.g * invF;
                    float _b = (float)rgbDst.b * f + (float)rgbSrc.b * invF;
                    rgbDst.rgb = (uint)((byte)_b | ((byte)_g << 8) | ((byte)_r << 16));

                    HSLCOLOR hsl = RGBToHSL(rgbDst);

                    if (hsl.s < .5f)
                    {
                        hsl.s = .5f;
                    }

                    float randH = (float)((Xorshift32() + (uint)t) % 257) / 256f;
                    if ((Math.Round(hsl.h * 10f) / 10f) != (Math.Round(randH * 10f) / 10f))
                    {
                        hsl.h = (float)(((double)hsl.h + .1) % 1.0);
                    }
                    else
                    {
                        hsl.h = (float)(((double)hsl.h + .5) % 1.0);
                    }

                    prgbDst[srcIndex] = HSLToRGB(hsl);
                }
            }
        }

        public static void GdiShader12(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            int ia = (int)(h * 10f);

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                uint v = unchecked((uint)y) % (uint)h;

                for (int x = 0; x < w; x++)
                {
                    uint u = unchecked((uint)(x + ia)) % (uint)w;

                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    rgbDst.rgb = unchecked((uint)((rgbDst.b - 1) | ((rgbDst.g + 1) << 8) | ((rgbDst.r - 2) << 16)));
                    prgbDst[rowOffset + x] = rgbDst;
                }
            }
        }

        public static void GdiShader13(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            int ia = (int)(h * 10f);

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                uint v = unchecked((uint)y) % (uint)h;

                for (int x = 0; x < w; x++)
                {
                    uint u = unchecked((uint)(x + ia)) % (uint)w;

                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    rgbDst.rgb = unchecked((uint)((rgbDst.b + 1) | ((rgbDst.g + 1) << 8) | ((rgbDst.r + 1) << 16)));
                    prgbDst[rowOffset + x] = rgbDst;
                }
            }
        }

        public static void GdiShader14(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            int ia = (int)(h * h * 10f);

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                uint v = unchecked((uint)y) % (uint)h;

                for (int x = 0; x < w; x++)
                {
                    uint u = unchecked((uint)(x + ia)) % (uint)w;
                    int xy = x & y;

                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    rgbDst.rgb = unchecked((uint)((rgbDst.b + xy) | ((rgbDst.g + xy) << 8) | ((rgbDst.r + xy) << 16)));
                    prgbDst[rowOffset + x] = rgbDst;
                }
            }
        }

        public static void GdiShader15(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            float logVal = (float)Math.Log10(t | 64) * 32f;
            double acosVal = Math.Acos((double)t / 10.0);

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                int yt = (y * 32) & t;

                for (int x = 0; x < w; x++)
                {
                    float a = (float)Math.Cosh(Math.Atan2(yt, (x * 32) & t)) * logVal;
                    float b = (float)Math.Exp(acosVal + x);

                    uint u = unchecked((uint)(x + (int)a)) % (uint)w;
                    uint v = unchecked((uint)(y + (int)b)) % (uint)h;

                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    rgbDst.rgb = (uint)((rgbDst.b ^ rgbDst.g) | ((rgbDst.g ^ rgbDst.r) << 8) | ((rgbDst.r ^ rgbDst.b) << 16));
                    prgbDst[rowOffset + x] = rgbDst;
                }
            }
        }

        public static void GdiShader16(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            float logVal = (float)Math.Log(t | 256) * 32f;
            double asinVal = Math.Asin((double)t / Math.Tanh(10.0));

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    float a = (float)Math.Sinh(Math.Atan(((t + x) * 32) & t)) * logVal;
                    float b = (float)Math.Exp(asinVal + (float)(x + y));

                    uint u = unchecked((uint)(x + (int)a)) % (uint)w;
                    uint v = unchecked((uint)(y - (int)b)) % (uint)h;

                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    rgbDst.rgb = (uint)((rgbDst.b | rgbDst.g) | ((rgbDst.g | rgbDst.r) << 8) | ((rgbDst.r | rgbDst.b) << 16));
                    prgbDst[rowOffset + x] = rgbDst;
                }
            }
        }

        public static void GdiShader17(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            float hypotVal = (float)Hypot(10.0, (float)(t % 20));

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    float a = (float)Ldexp((float)Math.Atan(((t + x) * 16) & t), t + y) * (float)Ldexp(t | 256, x & (y * 24)) * 32f;
                    float b = (float)Expm1((float)Math.Sqrt(t * (float)hypotVal) + (x | y));

                    uint u = unchecked((uint)(x + (int)b)) % (uint)w;
                    uint v = unchecked((uint)(y + (int)a)) % (uint)h;

                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    HSLCOLOR hsl = RGBToHSL(rgbDst);
                    hsl.h = (float)((rgbDst.r / 255.0 + t / 128.0) % 1.0);
                    hsl.s = (float)rgbDst.g / 255f;
                    hsl.l = (float)rgbDst.b / 255f;
                    prgbDst[rowOffset + x] = HSLToRGB(hsl);
                }
            }
        }

        public static void GdiShader18(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            const float c = 1f / 8f;
            const float invC = 1f - c;

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                float a = (float)w * (float)h * 4f;

                for (int x = 0; x < w; x++)
                {
                    float b = (float)w * (float)h * 4f;

                    uint u = unchecked((uint)(x + (int)a)) % (uint)w;
                    uint v = unchecked((uint)(y + (int)b)) % (uint)h;

                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    rgbDst.r = (byte)((float)rgbDst.r * c + (a * b) * invC);
                    rgbDst.g = (byte)(rgbDst.g + (rgbDst.r / 16));

                    byte d = rgbDst.b;
                    if (d == 0)
                    {
                        d = 1;
                    }

                    rgbDst.b = (byte)(rgbDst.b + (rgbDst.r / d));

                    HSLCOLOR hsl = RGBToHSL(rgbDst);
                    hsl.h = (float)(((double)hsl.h + .01) % 1.0);
                    hsl.s = (float)(((double)(hsl.s + hsl.h) + .01) % 1.0);
                    hsl.l = (float)(((double)(hsl.l + hsl.h) + .01) % 1.0);

                    prgbDst[rowOffset + x] = HSLToRGB(hsl);
                }
            }
        }

        public static void GdiShader19(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            const uint mask = 0x00808080; // 0b100000001000000010000000

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                float a = FastSine((float)t / 8f + (float)y / 64f) * 4f;
                int ia = (int)a;
                uint v = unchecked((uint)y) % (uint)h;

                for (int x = 0; x < w; x++)
                {
                    uint u = unchecked((uint)(x + t + ia)) % (uint)w;

                    RGBQUAD rgbDst = prgbSrc[(int)v * w + (int)u];
                    rgbDst.rgb += (uint)((Timestamp() & mask) & (Timestamp() & mask));
                    prgbDst[rowOffset + x] = rgbDst;
                }
            }
        }

        public static void GdiShader20(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            HSLCOLOR hsl = new HSLCOLOR();
            hsl.h = (float)(((double)t / 512.0) % 1.0);
            hsl.s = 1f;
            hsl.l = .5f;
            uint crRainbow = HSLToRGB(hsl).rgb;

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                float a = FastSine((float)t / 16f + (float)y / 64f) * 8f;
                int ia = (int)a;
                int modVal = Math.Abs(unchecked((int)(a * a))) + 1;

                for (int x = 0; x < w; x++)
                {
                    int u = x + ia;
                    int v = y ^ (y % modVal);

                    Reflect2D(ref u, ref v, w, h);

                    RGBQUAD rgbDst = prgbSrc[v * w + u];
                    rgbDst.rgb &= crRainbow;

                    prgbDst[rowOffset + x] = rgbDst;
                }
            }
        }

        public static void GdiShader21(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;

                HSLCOLOR hsl = new HSLCOLOR();
                hsl.h = (float)(((double)t / 16.0 + (double)y / (double)h * 2.0) % 1.0);
                hsl.s = 1f;
                hsl.l = .5f;
                uint crRainbow = HSLToRGB(hsl).rgb;

                float a = FastSine((float)t / 16f + (float)y / 64f) * 8f;
                int a2 = unchecked((int)(a * a));
                float scale = (float)Math.Abs(((double)a - (double)a2) % 1.0);

                for (int x = 0; x < w; x++)
                {
                    int u = unchecked((int)(x * scale)) + x;
                    int v = y + a2;

                    Reflect2D(ref u, ref v, w, h);

                    RGBQUAD rgbDst = prgbSrc[v * w + u];
                    rgbDst.rgb = (rgbDst.rgb & 0xAAAAAA) | crRainbow;
                    prgbDst[rowOffset + x] = rgbDst;
                }
            }
        }

        public static void FinalGdiShader(int t, int w, int h, IntPtr hdcTemp, IntPtr hbmTemp, RGBQUAD* prgbSrc, RGBQUAD* prgbDst)
        {
            RGBQUAD rgbDst = new RGBQUAD();

            for (int i = 0; i < w * h; i += w)
            {
                rgbDst.rgb = (Xorshift32() % 256) * 0x010101;

                for (int j = 0; j < w; j++)
                {
                    prgbDst[i + j] = rgbDst;
                }
            }
        }
    }
}