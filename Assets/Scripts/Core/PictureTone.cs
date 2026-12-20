using System;

namespace CheeseCat
{
    // A reviewed picture that is too pale for the paper it lies on, deepened without redrawing it. Every
    // pixel keeps its place and its transparency; only its colour is raised to a power, so white stays
    // white and nothing gets lighter. The power follows the pixel's own lightness: the pale filling is
    // deepened a little (Fill), the lines the artist drew are deepened more (Line), with a smooth step
    // between them. Tools/Art/tone_picture.py writes the copy with the same rule, and an editor test
    // compares that copy with the reviewed file pixel by pixel.
    public static class PictureTone
    {
        // The power for the pale filling and for the drawn lines.
        public const double Fill = 1.5, Line = 3.5;
        // Relative luminance (0..1) at and above which a pixel is filling, and at and below which it is
        // a drawn line.
        public const double Pale = .8, Drawn = .45;

        static double Linear(double value) =>
            value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);

        // Relative luminance of an sRGB colour, as the contrast rules use it.
        public static double Luminance(byte r, byte g, byte b) =>
            .2126 * Linear(r / 255.0) + .7152 * Linear(g / 255.0) + .0722 * Linear(b / 255.0);

        // Contrast between two luminances, 1..21.
        public static double Contrast(double a, double b) =>
            (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);

        public static double Power(double luminance)
        {
            double t = (Pale - luminance) / (Pale - Drawn);
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            t = t * t * (3 - 2 * t);
            return Fill + (Line - Fill) * t;
        }

        public static byte Deepen(byte channel, double power) =>
            (byte)Math.Floor(255 * Math.Pow(channel / 255.0, power) + .5);

        public static void Deepen(ref byte r, ref byte g, ref byte b)
        {
            double power = Power(Luminance(r, g, b));
            r = Deepen(r, power);
            g = Deepen(g, power);
            b = Deepen(b, power);
        }
    }
}
