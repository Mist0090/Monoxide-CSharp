using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Monoxide
{
    public static class color
    {
        [StructLayout(LayoutKind.Explicit)]
        public struct RGBQUAD
        {
            [FieldOffset(0)]
            public uint rgb;
            [FieldOffset(0)]
            public byte b;
            [FieldOffset(1)]
            public byte g;
            [FieldOffset(2)]
            public byte r;
            [FieldOffset(3)]
            public byte unused;
        }

        public struct HSLCOLOR
        {
            public float h;
            public float s;
            public float l;
        }

        public static HSLCOLOR RGBToHSL(RGBQUAD rgb)
        {
            HSLCOLOR hsl = new HSLCOLOR();

            byte r = rgb.r;
            byte g = rgb.g;
            byte b = rgb.b;

            float _r = (float)r / 255f;
            float _g = (float)g / 255f;
            float _b = (float)b / 255f;

            float rgbMin = Math.Min(Math.Min(_r, _g), _b);
            float rgbMax = Math.Max(Math.Max(_r, _g), _b);

            float fDelta = rgbMax - rgbMin;
            float deltaR;
            float deltaG;
            float deltaB;

            float h = 0f;
            float s = 0f;
            float l = (rgbMax + rgbMin) / 2f;

            if (fDelta != 0f)
            {
                s = l < .5f ? (fDelta / (rgbMax + rgbMin)) : (fDelta / (2f - rgbMax - rgbMin));
                deltaR = (((rgbMax - _r) / 6f + (fDelta / 2f)) / fDelta);
                deltaG = (((rgbMax - _g) / 6f + (fDelta / 2f)) / fDelta);
                deltaB = (((rgbMax - _b) / 6f + (fDelta / 2f)) / fDelta);

                if (_r == rgbMax)
                {
                    h = deltaB - deltaG;
                }
                else if (_g == rgbMax)
                {
                    h = (1f / 3f) + deltaR - deltaB;
                }
                else if (_b == rgbMax)
                {
                    h = (2f / 3f) + deltaG - deltaR;
                }

                if (h < 0f)
                {
                    h += 1f;
                }
                if (h > 1f)
                {
                    h -= 1f;
                }
            }

            hsl.h = h;
            hsl.s = s;
            hsl.l = l;
            return hsl;
        }

        public static RGBQUAD HSLToRGB(HSLCOLOR hsl)
        {
            RGBQUAD rgb = new RGBQUAD();

            float r = hsl.l;
            float g = hsl.l;
            float b = hsl.l;

            float h = hsl.h;
            float sl = hsl.s;
            float l = hsl.l;
            float v = (l <= .5f) ? (l * (1f + sl)) : (l + sl - l * sl);

            float m;
            float sv;
            float fract;
            float vsf;
            float mid1;
            float mid2;

            int sextant;

            if (v > 0f)
            {
                m = l + l - v;
                sv = (v - m) / v;
                h *= 6f;
                sextant = (int)h;
                fract = h - sextant;
                vsf = v * sv * fract;
                mid1 = m + vsf;
                mid2 = v - vsf;

                switch (sextant)
                {
                    case 0:
                        r = v;
                        g = mid1;
                        b = m;
                        break;
                    case 1:
                        r = mid2;
                        g = v;
                        b = m;
                        break;
                    case 2:
                        r = m;
                        g = v;
                        b = mid1;
                        break;
                    case 3:
                        r = m;
                        g = mid2;
                        b = v;
                        break;
                    case 4:
                        r = mid1;
                        g = m;
                        b = v;
                        break;
                    case 5:
                        r = v;
                        g = m;
                        b = mid2;
                        break;
                }
            }

            rgb.r = (byte)(r * 255f);
            rgb.g = (byte)(g * 255f);
            rgb.b = (byte)(b * 255f);

            return rgb;
        }
    }
}
