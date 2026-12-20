namespace CheeseCat
{
    // Keep acceptance criteria independent of the gameplay and of the current device.
    public static class Acceptance
    {
        public const double MinTextContrast = 4.5;
        public const int MinTouchPoints = 44;
        public const int ReferenceHeight = 1080;
        public const int MinTextPixels = 30;
        public const int MaxLayoutViolations = 0;
        // "Overlap 0": two boxes overlap when they share more than this much in both directions,
        // in pixels. Boxes laid out edge to edge come out of the layout as floats that can differ
        // in their last digits; they cover no pixel together and are not an overlap.
        public const float SharedEdgePixels = .01f;
        public const int MaxHeadingErrorDegrees = 45;
        public const float MaxArrivalErrorExclusive = .01f;

        public const int CompactWidth = 640, CompactHeight = 360;
        public const int WideWidth = 852, WideHeight = 393;
        // Insets use screen coordinates. A 44px cutout is independent of the 44pt touch minimum.
        public const int CompactCutout = 44, WideCutout = 59, BottomInset = 21;

        public const int ViewsPerSize = 12;
        public const int MaxMissingShaderPixels = 0;
        public const int MinRedLevels = 36;

        public const int SkinnedParts = 3;
        public const int JointCount = 27;
        public const int ClipCount = 8;
        public const int SamplesPerClip = 12;
        public const float MinClipSecondsExclusive = .45f;
        public const float MinJointTravelExclusive = .01f;

        public static bool HeadingMatches(float errorDegrees) =>
            System.Math.Abs(errorDegrees) <= MaxHeadingErrorDegrees;
        public static bool Readable(double ratio) => ratio >= MinTextContrast;
        public static bool FitsTouch(float pixels, float density) =>
            density >= 1 && pixels >= density * MinTouchPoints;
        public static bool FitsText(float pixels, float height) =>
            height > 0 && pixels * ReferenceHeight >= MinTextPixels * height;
        // One rule for every check that asks whether two boxes of the paper overlap.
        public static bool Overlap(float left, float bottom, float right, float top,
            float otherLeft, float otherBottom, float otherRight, float otherTop) =>
            System.Math.Min(right, otherRight) - System.Math.Max(left, otherLeft) > SharedEdgePixels &&
            System.Math.Min(top, otherTop) - System.Math.Max(bottom, otherBottom) > SharedEdgePixels;
    }
}
