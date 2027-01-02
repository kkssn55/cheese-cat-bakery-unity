using System;

namespace CheeseCat
{
    // Both outdoor views accept the same gestures in screen pixels, y down.
    public interface ITownLens
    {
        void Grab();
        void Drag(float dx, float dy, float dt);
        void Release();
        void PinchStart(float middleX, float middleY, float span);
        void Pinch(float middleX, float middleY, float span);
        void Wheel(float x, float y, float factor);
    }

    // Where the town camera looks and how far it is zoomed. The screen centre stays inside an ellipse
    // along the screen axes; past it the camera follows the finger less and less, and springs back
    // when released. Positions are kept in the screen axes of TownMap, relative to the island centre.
    public sealed class TownCamera : ITownLens
    {
        // Past the boundary the camera never shows more than Soft ground units of overshoot.
        public const float Soft = 1.6f;
        // Per second: return to the boundary, glide inside it, glide past it (plus Gain at full overshoot).
        public const float Spring = 9, Friction = 6, EdgeFriction = 10, EdgeGain = 40;
        // The glide is integrated in fixed steps so that every frame rate arrives at the same place.
        public const float Step = 1f / 240;
        public const float SettleDistance = .001f, SettleSpeed = .02f;
        public const float FlingSeconds = .06f, MaxSpeed = 240;
        public const float HomeZoom = 1;
        const float Ceiling = .999f;
        // The boundary keeps the screen centre PanPad inside the island outline.
        public const float RadiusA = TownPlan.PanA, RadiusB = TownPlan.PanB;

        float rawA, rawB, speedA, speedB, carry;
        float pinchZoom, pinchSpan, anchorA, anchorB;
        float width = Acceptance.WideWidth, height = Acceptance.WideHeight;
        float centreX = Acceptance.WideWidth * .5f, centreY = Acceptance.WideHeight * .5f;

        public float Zoom { get; private set; } = HomeZoom;
        public bool Held { get; private set; }
        // Reduce motion: no glide, no rubber band, no spring. The camera stops at the boundary.
        public bool Reduced { get; private set; }
        public bool Settled => !Held && speedA == 0 && speedB == 0 && Past(rawA, rawB) == 0;

        // The shown position: the finger's position, softened past the boundary.
        public float A { get { Shown(out float a, out _); return a; } }
        public float B { get { Shown(out _, out float b); return b; } }
        public float Over { get { Shown(out float a, out float b); return Past(a, b); } }
        public float Speed => (float)Math.Sqrt(speedA * speedA + speedB * speedB);
        public float PixelsPerUnit => TownMap.PixelsPerUnit(height, Zoom);

        public float FocusX
        {
            get { Shown(out float a, out float b); TownMap.FromView(a, b, out float dx, out _); return TownPlan.IsleX + dx; }
        }
        public float FocusZ
        {
            get { Shown(out float a, out float b); TownMap.FromView(a, b, out _, out float dz); return TownPlan.IsleZ + dz; }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static float Limit(float x, float low, float high) => Math.Min(Math.Max(x, low), high);
        static float Length(float a, float b) => (float)Math.Sqrt(a * a + b * b);

        // Ground distance past the boundary, measured along the line from the centre.
        static float Past(float a, float b)
        {
            float reach = TownMap.Reach(a, b, RadiusA, RadiusB);
            return reach <= 1 ? 0 : Length(a, b) * (1 - 1 / reach);
        }

        // Shown overshoot for a finger this far past the boundary. It stops a hair short of Soft, so
        // that rounding far from the island cannot carry it over.
        public static float Soften(float past) =>
            past <= 0 ? 0 : Math.Min(Soft * Ceiling, Soft * (1 - (float)Math.Exp(-past / Soft)));

        // The finger distance that shows this overshoot.
        public static float Harden(float shown)
        {
            if (shown <= 0) return 0;
            float share = Math.Min(shown / Soft, Ceiling);
            return -Soft * (float)Math.Log(1 - share);
        }

        // Onto the boundary itself. Rounding differs between runtimes, so the point is stepped in
        // until it measures as a hair inside: a camera resting at the boundary reports no overshoot at all.
        static void Onto(ref float a, ref float b)
        {
            float reach = TownMap.Reach(a, b, RadiusA, RadiusB);
            if (reach <= 1) return;
            a /= reach;
            b /= reach;
            for (int i = 0; i < 64 && TownMap.Reach(a, b, RadiusA, RadiusB) > .9999995f; i++)
            {
                a *= .999999f;
                b *= .999999f;
            }
        }

        static void Along(ref float a, ref float b, float past)
        {
            if (past <= 0)
            {
                Onto(ref a, ref b);
                return;
            }
            float length = Length(a, b), now = Past(a, b);
            if (length <= 0) return;
            float k = (length - now + past) / length;
            a *= k;
            b *= k;
        }

        void Shown(out float a, out float b)
        {
            a = rawA;
            b = rawB;
            float past = Past(a, b);
            if (past > 0) Along(ref a, ref b, Reduced ? 0 : Soften(past));
        }

        void Halt()
        {
            speedA = speedB = carry = 0;
        }

        // The whole screen in pixels and the point that the camera centres on (the middle of the
        // safe area). Pixel y runs down.
        public void Screen(float w, float h, float cx, float cy)
        {
            if (!Finite(w) || !Finite(h) || w < 1 || h < 1 || !Finite(cx) || !Finite(cy)) return;
            width = w; height = h; centreX = cx; centreY = cy;
        }

        public void Motion(bool reduced)
        {
            Reduced = reduced;
            if (!reduced) return;
            Along(ref rawA, ref rawB, 0);
            Halt();
        }

        public void Home() => Place(TownPlan.IsleX, TownPlan.IsleZ, HomeZoom);

        // Jump to a ground point (web axes). A point past the boundary lands on it.
        public void Place(float x, float z, float zoom)
        {
            if (!Finite(x) || !Finite(z) || !Finite(zoom)) return;
            TownMap.ToView(x - TownPlan.IsleX, z - TownPlan.IsleZ, out rawA, out rawB);
            Along(ref rawA, ref rawB, 0);
            Zoom = Limit(zoom, TownPlan.ZoomMin, TownPlan.ZoomMax);
            Held = false;
            Halt();
        }

        // A finger lands. The finger's own position is taken back from the shown one, so that
        // catching the camera on its way back does not make it jump.
        public void Grab()
        {
            Shown(out float a, out float b);
            float shown = Past(a, b);
            rawA = a;
            rawB = b;
            if (shown > 0) Along(ref rawA, ref rawB, Reduced ? 0 : Harden(shown));
            Held = true;
            Halt();
        }

        // The finger moved by this many pixels (y down) during the last dt seconds.
        public void Drag(float dx, float dy, float dt)
        {
            if (!Held || !Finite(dx) || !Finite(dy)) return;
            float scale = PixelsPerUnit;
            float da = -dx / scale, db = -dy / (scale * TownMap.SinPitch);
            rawA += da;
            rawB += db;
            if (Reduced)
            {
                Along(ref rawA, ref rawB, 0);
                return;
            }
            if (!Finite(dt) || dt <= 0) return;
            float follow = 1 - (float)Math.Exp(-dt / FlingSeconds);
            speedA += (da / dt - speedA) * follow;
            speedB += (db / dt - speedB) * follow;
        }

        // The finger lifts: the camera glides on and returns to the boundary by itself.
        public void Release()
        {
            if (!Held) return;
            Held = false;
            carry = 0;
            if (Reduced)
            {
                Along(ref rawA, ref rawB, 0);
                Halt();
                return;
            }
            float speed = Speed;
            if (speed > MaxSpeed)
            {
                speedA *= MaxSpeed / speed;
                speedB *= MaxSpeed / speed;
            }
        }

        // Two fingers land: the ground point under their middle stays under it while they move.
        public void PinchStart(float middleX, float middleY, float span)
        {
            Grab();
            pinchZoom = Zoom;
            pinchSpan = Math.Max(1, span);
            Offset(middleX, middleY, out float a, out float b);
            anchorA = rawA + a;
            anchorB = rawB + b;
        }

        public void Pinch(float middleX, float middleY, float span)
        {
            if (!Held || !Finite(span) || !Finite(middleX) || !Finite(middleY)) return;
            Zoom = Limit(pinchZoom * Math.Max(1, span) / pinchSpan, TownPlan.ZoomMin, TownPlan.ZoomMax);
            Offset(middleX, middleY, out float a, out float b);
            rawA = anchorA - a;
            rawB = anchorB - b;
            if (Reduced) Along(ref rawA, ref rawB, 0);
            speedA = speedB = 0;
        }

        // A wheel notch or a zoom key: zoom by a factor about a screen point, then let go.
        public void Wheel(float x, float y, float factor)
        {
            if (!Finite(factor) || factor <= 0) return;
            PinchStart(x, y, 1000);
            Pinch(x, y, 1000 * factor);
            Release();
            Halt();
        }

        void Offset(float x, float y, out float a, out float b)
        {
            float scale = PixelsPerUnit;
            a = (x - centreX) / scale;
            b = (y - centreY) / (scale * TownMap.SinPitch);
        }

        public void Advance(float dt)
        {
            if (Held || Reduced || !Finite(dt) || dt <= 0) return;
            carry += Math.Min(dt, .25f);
            // A frame of 1/30 s is eight steps, not seven and a rounding error.
            while (carry > Step * .99f)
            {
                carry -= Step;
                if (Settled)
                {
                    carry = 0;
                    return;
                }
                Glide();
            }
        }

        void Glide()
        {
            float shown = Soften(Past(rawA, rawB));
            float drag = shown > 0 ? EdgeFriction + EdgeGain * shown / Soft : Friction;
            float decay = (float)Math.Exp(-drag * Step), travel = (1 - decay) / drag;
            rawA += speedA * travel;
            rawB += speedB * travel;
            speedA *= decay;
            speedB *= decay;

            float past = Past(rawA, rawB);
            if (past > 0)
            {
                shown = Soften(past) * (float)Math.Exp(-Spring * Step);
                Along(ref rawA, ref rawB, Harden(shown));
            }
            if (Speed >= SettleSpeed) return;
            speedA = speedB = 0;
            if (past > 0 && shown < SettleDistance) Along(ref rawA, ref rawB, 0);
        }

        // Web ground point to pixels (y down).
        public void Project(float x, float y, float z, out float px, out float py)
        {
            float scale = PixelsPerUnit;
            TownMap.ToView(x - FocusX, z - FocusZ, out float a, out float b);
            px = centreX + a * scale;
            py = centreY + (b * TownMap.SinPitch - y * TownMap.CosPitch) * scale;
        }

        // Pixels to the ground point under them.
        public void Unproject(float px, float py, out float x, out float z)
        {
            Offset(px, py, out float a, out float b);
            TownMap.FromView(a, b, out float dx, out float dz);
            x = FocusX + dx;
            z = FocusZ + dz;
        }
    }
}
