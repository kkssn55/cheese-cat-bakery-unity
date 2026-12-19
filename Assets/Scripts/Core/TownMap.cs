using System;

namespace CheeseCat
{
    // The fixed town camera looks down from the south-east. Screen axes on the ground: a runs to the
    // right of the screen, b runs towards the viewer. Web axes: x east, z south.
    public static class TownMap
    {
        static readonly float CosYaw = (float)Math.Cos(TownPlan.ViewYaw / TownPlan.Degrees);
        static readonly float SinYaw = (float)Math.Sin(TownPlan.ViewYaw / TownPlan.Degrees);
        public static readonly float SinPitch = (float)Math.Sin(TownPlan.ViewPitch / TownPlan.Degrees);
        public static readonly float CosPitch = (float)Math.Cos(TownPlan.ViewPitch / TownPlan.Degrees);

        public static void ToView(float dx, float dz, out float a, out float b)
        {
            a = dx * CosYaw - dz * SinYaw;
            b = dx * SinYaw + dz * CosYaw;
        }

        public static void FromView(float a, float b, out float dx, out float dz)
        {
            dx = a * CosYaw + b * SinYaw;
            dz = -a * SinYaw + b * CosYaw;
        }

        public static float PixelsPerUnit(float height, float zoom) => height / TownPlan.ViewUnits * zoom;

        public static bool IsTap(float dx, float dy, float seconds) =>
            Math.Sqrt(dx * dx + dy * dy) <= TownPlan.TapSlop && seconds <= TownPlan.TapSeconds;

        // 1 on the outline of an ellipse with these radii, less inside.
        public static float Reach(float a, float b, float radiusA, float radiusB)
        {
            float u = a / radiusA, v = b / radiusB;
            return (float)Math.Sqrt(u * u + v * v);
        }

        // How far inside the island outline a ground point lies, negative outside. First order in the
        // distance, which is what the fog shader evaluates per pixel; exact on the outline.
        public static float Depth(float x, float z)
        {
            ToView(x - TownPlan.IsleX, z - TownPlan.IsleZ, out float a, out float b);
            return DepthInView(a, b);
        }

        public static float DepthInView(float a, float b)
        {
            float q = Reach(a, b, TownPlan.IsleA, TownPlan.IsleB);
            if (q < 1e-5f) return Math.Min(TownPlan.IsleA, TownPlan.IsleB);
            float ga = a / (TownPlan.IsleA * TownPlan.IsleA), gb = b / (TownPlan.IsleB * TownPlan.IsleB);
            return (1 - q) * q / (float)Math.Sqrt(ga * ga + gb * gb);
        }

        // 1 where the picture stays sharp, 0 where the fog is thickest.
        public static float Clear(float depth)
        {
            float t = (depth + TownPlan.FogOuter) / (TownPlan.FogClear + TownPlan.FogOuter);
            t = Math.Min(1, Math.Max(0, t));
            return t * t * (3 - 2 * t);
        }
    }
}
