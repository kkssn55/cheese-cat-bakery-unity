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
        public const int TabletWidth = 1024, TabletHeight = 768;
        // The smallest iPhone in use: a home button, so no cutout and no home indicator.
        public const int SmallWidth = 667, SmallHeight = 375;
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

        // Issue #4 section 8: a motion is signed off on joints that move, sampled 30 times a second,
        // not on a still. The wave's forearm must swing from the elbow and turn round, the paw must
        // swing about the wrist, and neither may hold still for long while the paw is up.
        public const int MotionSamplesPerSecond = 30;
        public const float MinWaveElbowSwing = 45, MinWavePawSwing = 15, MotionSlackDegrees = 2;
        public const int MinWaveReversals = 3;
        public const float MaxWaveStillSeconds = .2f;
        // Farthest a planted hind paw may drift over the floor during one step of the walk, in floor units.
        // A paw counts as planted while it is within StanceLift of its lowest point.
        public const float MaxFootSlip = .1f, StanceLift = .006f;
        public const int WalkSamplesPerStep = 36;
        // The picture has to move too: share of a studio view that changes over any MaxWaveStillSeconds
        // while the paw is up, so bones that turn without moving the mesh are not signed off.
        public const float MinMovingPixelShare = .002f;

        // The bread picture in a guest's order bubble, measured on the frame the player sees. Its longer
        // and shorter side at the 1080-high reference (the lettering minimum is 30): 72 and 48, which
        // is 24 and 16 pixels on a 360-high screen.
        public const int MinOrderPictureLong = 72, MinOrderPictureShort = 48;
        // A pixel belongs to the picture where showing it changes the frame by at least this much, as the
        // sum of the three colour channels (0..765), so a crumb as pale as the paper is not counted.
        public const int OrderPictureContrast = 60;
        // Share of the picture's box those pixels fill. A baguette lies across its box and fills a little
        // over half of it, and the cake's white cream is as pale as the paper.
        public const float MinOrderPictureShown = .4f;
        // How far inside an edge of its box the picture's first pixel may lie: two pixels, or a twentieth
        // of that side of the box if that is more. A picture cut off on one side leaves a wider gap.
        public const int OrderPictureEdgePixels = 2;
        public const float OrderPictureEdgeShare = .05f;
        // How strongly the picture stands out from the paper: the mean change of the pixels counted
        // above (OrderPictureContrast..765). The palest picture that reads well, the cheese bread, is at
        // about 200; the melon bread's pale original was at 125 and read as a faint stain.
        public const int MinOrderPictureStrength = 180;
        // Contrast a part of a picture needs against what is next to it to count as an outline
        // (WCAG 2.1 non-text contrast). Reported for every order picture, not a pass mark: the cheese
        // bread's own outline is orange and reaches it on only a few pixels.
        public const double GraphicContrast = 3;

        public static bool FitsOrderPicture(float width, float height, float screenHeight) =>
            screenHeight > 0 &&
            System.Math.Max(width, height) * ReferenceHeight >= MinOrderPictureLong * screenHeight &&
            System.Math.Min(width, height) * ReferenceHeight >= MinOrderPictureShort * screenHeight;
        public static bool ReachesEdge(float gap, float side) =>
            gap <= System.Math.Max(OrderPictureEdgePixels, side * OrderPictureEdgeShare);
        public static bool StandsOut(float strength) => strength >= MinOrderPictureStrength;
        // Where a sliced paper keeps its ends at their own size and stretches only its middle: the
        // paper's own column (in its pixels) under a point `at` along a width of `width`, both in the
        // same unit, with ends of `left` and `right` pixels drawn `perUnit` pixels to the unit.
        public static float SlicedColumn(float at, float width, float pixels, float left, float right, float perUnit)
        {
            float a = left / perUnit, b = right / perUnit;
            // Ends longer than the paper are shrunk together, as the canvas does.
            if (a + b > width && a + b > 0)
            {
                float fit = width / (a + b);
                a *= fit;
                b *= fit;
            }
            if (at <= a) return a > 0 ? at / a * left : 0;
            if (at >= width - b) return b > 0 ? pixels - (width - at) / b * right : pixels;
            return left + (at - a) / (width - a - b) * (pixels - left - right);
        }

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
