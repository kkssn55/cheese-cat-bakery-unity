using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class TownCoreTests
    {
        const float Pad = TownPlan.PanPad;
        static readonly int[] Rates = { 24, 30, 60, 120 };
        // Screens of 16:9, 19.5:9 and 21:9 with the cut-outs the player checks use, then a left-only notch.
        static readonly float[][] Screens =
        {
            new float[] { Acceptance.CompactWidth, Acceptance.CompactHeight, Acceptance.CompactCutout, Acceptance.CompactCutout },
            new float[] { Acceptance.WideWidth, Acceptance.WideHeight, Acceptance.WideCutout, Acceptance.WideCutout },
            new float[] { 2520, 1080, 132, 132 },
            new float[] { 2340, 1080, 132, 0 },
        };

        static TownCamera Camera(float[] screen = null)
        {
            screen = screen ?? Screens[1];
            var camera = new TownCamera();
            float safe = screen[0] - screen[2] - screen[3];
            camera.Screen(screen[0], screen[1], screen[2] + safe * .5f, (screen[1] - Acceptance.BottomInset) * .5f);
            camera.Home();
            return camera;
        }

        // True distance from a point in screen axes to the island outline, by search along the outline.
        static float OutlineDistance(float a, float b)
        {
            double best = double.MaxValue;
            for (int i = 0; i < 7200; i++)
            {
                double t = i * Math.PI / 3600;
                double da = TownPlan.IsleA * Math.Cos(t) - a, db = TownPlan.IsleB * Math.Sin(t) - b;
                best = Math.Min(best, Math.Sqrt(da * da + db * db));
            }
            return (float)best;
        }

        static void Pull(TownCamera camera, float pixelsX, float pixelsY, float seconds, int rate)
        {
            int frames = (int)Math.Round(seconds * rate);
            for (int i = 0; i < frames; i++) camera.Drag(pixelsX / frames, pixelsY / frames, 1f / rate);
        }

        static float Run(TownCamera camera, float seconds, int rate, Action each = null)
        {
            float peak = 0;
            int frames = (int)Math.Round(seconds * rate);
            for (int i = 0; i < frames; i++)
            {
                camera.Advance(1f / rate);
                peak = Math.Max(peak, camera.Over);
                each?.Invoke();
            }
            return peak;
        }

        [Test]
        public void PlanKeepsTheWebTownAndLeavesFacedFoodOut()
        {
            Assert.That(TownPlan.PieceCount, Is.EqualTo(161));
            Assert.That(TownPlan.ModelCount, Is.EqualTo(120));
            var kinds = new Dictionary<TownPieceKind, int>();
            for (int i = 0; i < TownPlan.PieceCount; i++)
            {
                var piece = TownPlan.Piece(i);
                Assert.That(piece.Model, Is.InRange(0, TownPlan.ModelCount - 1));
                kinds[piece.Kind] = kinds.TryGetValue(piece.Kind, out int n) ? n + 1 : 1;
                foreach (var value in new[] { piece.X, piece.Y, piece.Z, piece.Yaw, piece.Tilt })
                    Assert.That(float.IsNaN(value) || float.IsInfinity(value), Is.False);
                Assert.That(Math.Min(piece.ScaleX, Math.Min(piece.ScaleY, piece.ScaleZ)), Is.GreaterThan(0));
                // The fit keeps one scale; only the far hills are stretched, and those are never tilted.
                if (piece.Tilt != 0) Assert.That(piece.ScaleX == piece.ScaleY && piece.ScaleY == piece.ScaleZ);
            }
            Assert.That(kinds[TownPieceKind.Plot], Is.EqualTo(48));
            Assert.That(kinds[TownPieceKind.Sticker], Is.EqualTo(24));
            Assert.That(kinds[TownPieceKind.Base], Is.EqualTo(2));
            Assert.That(kinds[TownPieceKind.Prop], Is.EqualTo(66));
            Assert.That(kinds[TownPieceKind.Outskirt], Is.EqualTo(21));
            var names = new HashSet<string>();
            for (int i = 0; i < TownPlan.ModelCount; i++)
            {
                var model = TownPlan.Model(i);
                Assert.That(names.Add(model.Name), model.Name);
                Assert.That(model.Name, Does.StartWith("town_"));
                // "얼굴 있는 빵은 빼줘": the three faced foods of the web hamlet set never stand in the town.
                foreach (var faced in new[] { "macaron_ferris_wheel", "pudding_trampoline", "caramel_pudding" })
                    Assert.That(model.Name, Does.Not.Contain(faced));
                // The web's render review failed the cat lighthouse: it has no picture and shows as bare
                // white clay. No model stands in the town without a picture of its own.
                Assert.That(model.Name, Does.Not.Contain("cat_lighthouse"));
                Assert.That(model.Painted, model.Name);
                Assert.That(model.Triangles, Is.InRange(1, 20000));
                Assert.That(model.MaxX > model.MinX && model.MaxY > model.MinY && model.MaxZ > model.MinZ);
                Assert.That(Math.Min(model.TintR, Math.Min(model.TintG, model.TintB)), Is.GreaterThan(.5f));
            }
            Assert.That(TownPlan.Model(TownPlan.GroundModel).Name, Is.EqualTo("town_ground_hill_mound"));
            Assert.That(TownPlan.Model(TownPlan.GroundModel).Painted);
            Assert.That(TownPlan.Triangles, Is.EqualTo(1158025 + TownPlan.Model(TownPlan.GroundModel).Triangles));
        }

        [Test]
        public void EveryPieceOfTheTownStandsClearOfTheFog()
        {
            for (int i = 0; i < TownPlan.PieceCount; i++)
            {
                var piece = TownPlan.Piece(i);
                float depth = TownMap.Depth(piece.X, piece.Z);
                if (piece.Kind != TownPieceKind.Outskirt)
                    Assert.That(TownMap.Clear(depth), Is.EqualTo(1), TownPlan.Model(piece.Model).Name);
                else if (piece.Model != TownPlan.GroundModel)
                    Assert.That(depth, Is.GreaterThan(0), TownPlan.Model(piece.Model).Name);
            }
        }

        // The importer mirrors x. A corner of a model, placed the web's way and then mirrored, must be
        // where the scene puts the mirrored corner with the flipped yaw.
        [Test]
        public void ScenePoseIsTheWebPoseMirroredInX()
        {
            static void TurnY(float degrees, ref float x, ref float z)
            {
                double t = degrees / TownPlan.Degrees, c = Math.Cos(t), s = Math.Sin(t);
                (x, z) = ((float)(x * c + z * s), (float)(-x * s + z * c));
            }
            static void TurnX(float degrees, ref float y, ref float z)
            {
                double t = degrees / TownPlan.Degrees, c = Math.Cos(t), s = Math.Sin(t);
                (y, z) = ((float)(y * c - z * s), (float)(y * s + z * c));
            }
            for (int i = 0; i < TownPlan.PieceCount; i++)
            {
                var piece = TownPlan.Piece(i);
                var model = TownPlan.Model(piece.Model);
                foreach (var corner in new[] { new[] { model.MinX, model.MinY, model.MinZ }, new[] { model.MaxX, model.MaxY, model.MinZ },
                    new[] { model.MinX, model.MaxY, model.MaxZ } })
                {
                    float wx = corner[0] * piece.ScaleX, wy = corner[1] * piece.ScaleY, wz = corner[2] * piece.ScaleZ;
                    TurnX(piece.Tilt * TownPlan.Degrees, ref wy, ref wz);
                    TurnY(piece.Yaw * TownPlan.Degrees, ref wx, ref wz);
                    wx += piece.X; wy += piece.Y; wz += piece.Z;

                    float sx = -corner[0] * piece.ScaleX, sy = corner[1] * piece.ScaleY, sz = corner[2] * piece.ScaleZ;
                    TurnX(piece.SceneTiltDegrees, ref sy, ref sz);
                    TurnY(piece.SceneYawDegrees, ref sx, ref sz);
                    sx += piece.SceneX; sy += piece.Y; sz += piece.Z;

                    Assert.That(sx, Is.EqualTo(-wx).Within(1e-3f));
                    Assert.That(sy, Is.EqualTo(wy).Within(1e-3f));
                    Assert.That(sz, Is.EqualTo(wz).Within(1e-3f));
                }
            }
        }

        [Test]
        public void ScreenAxesFollowTheSouthEastCamera()
        {
            // East runs to the lower right of the screen, south to the lower left.
            TownMap.ToView(1, 0, out float a, out float b);
            Assert.That(a, Is.GreaterThan(0));
            Assert.That(b, Is.GreaterThan(0));
            TownMap.ToView(0, 1, out a, out b);
            Assert.That(a, Is.LessThan(0));
            Assert.That(b, Is.GreaterThan(0));
            TownMap.ToView(3.5f, -7.25f, out a, out b);
            TownMap.FromView(a, b, out float x, out float z);
            Assert.That(x, Is.EqualTo(3.5f).Within(1e-5f));
            Assert.That(z, Is.EqualTo(-7.25f).Within(1e-5f));
            Assert.That(TownMap.IsTap(6, 6, .3f));
            Assert.That(TownMap.IsTap(7, 7, .3f), Is.False);
            Assert.That(TownMap.IsTap(0, 0, .61f), Is.False);
        }

        [Test]
        public void BoundaryIsTallerThanWideAndStaysPadInsideTheIsland()
        {
            Assert.That(TownCamera.RadiusB / TownCamera.RadiusA, Is.EqualTo(TownPlan.PanVertical).Within(1e-4f));
            for (int i = 0; i < 360; i++)
            {
                double t = i * Math.PI / 180;
                float a = TownCamera.RadiusA * (float)Math.Cos(t), b = TownCamera.RadiusB * (float)Math.Sin(t);
                Assert.That(TownMap.Reach(a, b, TownPlan.IsleA, TownPlan.IsleB), Is.LessThan(1));
                Assert.That(OutlineDistance(a, b), Is.GreaterThanOrEqualTo(Pad - .01f));
            }
        }

        // The fog shader uses the first-order depth. Across the band where the fog changes it must
        // agree with the true distance, and the fog itself must be one smooth ramp.
        [Test]
        public void FogDepthMatchesTheOutlineAcrossTheFogBand()
        {
            for (int i = 0; i < 72; i++)
            for (float offset = -TownPlan.FogOuter; offset <= TownPlan.FogClear + .01f; offset += .775f)
            {
                double t = i * Math.PI / 36;
                // Step off the outline along its normal.
                double nx = Math.Cos(t) / TownPlan.IsleA, ny = Math.Sin(t) / TownPlan.IsleB, n = Math.Sqrt(nx * nx + ny * ny);
                float a = (float)(TownPlan.IsleA * Math.Cos(t) - offset * nx / n), b = (float)(TownPlan.IsleB * Math.Sin(t) - offset * ny / n);
                Assert.That(TownMap.DepthInView(a, b), Is.EqualTo(offset).Within(.2f));
                Assert.That(OutlineDistance(a, b), Is.EqualTo(Math.Abs(offset)).Within(.02f));
            }
            float last = -1;
            for (float depth = -8; depth <= 4; depth += .05f)
            {
                float clear = TownMap.Clear(depth);
                Assert.That(clear, Is.GreaterThanOrEqualTo(last));
                Assert.That(clear - Math.Max(last, 0), Is.LessThan(.02f));
                last = clear;
            }
            Assert.That(TownMap.Clear(-TownPlan.FogOuter), Is.EqualTo(0));
            Assert.That(TownMap.Clear(TownPlan.FogClear), Is.EqualTo(1));
            Assert.That(TownMap.Clear(TownMap.Depth(TownPlan.IsleX, TownPlan.IsleZ)), Is.EqualTo(1));
        }

        [Test]
        public void RubberBandNeverShowsMoreThanSoftAndGivesTheFingerBack()
        {
            float last = 0;
            for (float past = 0; past < 400; past = past * 1.3f + .01f)
            {
                float shown = TownCamera.Soften(past);
                Assert.That(shown, Is.GreaterThanOrEqualTo(last));
                Assert.That(shown, Is.LessThanOrEqualTo(Math.Min(past, TownCamera.Soft)));
                if (past < 8) Assert.That(TownCamera.Harden(shown), Is.EqualTo(past).Within(.01f));
                last = shown;
            }
            Assert.That(TownCamera.Soften(-1), Is.EqualTo(0));
            Assert.That(TownCamera.Harden(TownCamera.Soft * 2), Is.LessThan(20));
        }

        [Test]
        public void HugeDragsStopWithinSoftAndReturnToTheBoundary([Values(0, 45, 90, 135, 180, 225, 270, 315, 20, 110)] int direction)
        {
            foreach (int rate in Rates)
            {
                var camera = Camera();
                double t = direction * Math.PI / 180;
                camera.Grab();
                Pull(camera, (float)(40000 * Math.Cos(t)), (float)(40000 * Math.Sin(t)), 1, rate);
                Assert.That(camera.Over, Is.InRange(TownCamera.Soft * .98f, TownCamera.Soft));
                Assert.That(camera.Over, Is.LessThan(TownCamera.Soft));
                // The finger rests, then lifts: nothing left to glide on.
                Pull(camera, 0, 0, .5f, rate);
                camera.Release();
                float before = camera.Over;
                Assert.That(before, Is.InRange(TownCamera.Soft * .98f, TownCamera.Soft));
                float previous = before;
                int wobbles = 0;
                float peak = Run(camera, 1.25f, rate, () =>
                {
                    if (camera.Over > previous + 1e-4f) wobbles++;
                    previous = camera.Over;
                });
                Assert.That(peak, Is.LessThanOrEqualTo(before));
                Assert.That(wobbles, Is.EqualTo(0));
                Assert.That(camera.Settled);
                Assert.That(camera.Over, Is.EqualTo(0));
                Assert.That(camera.Speed, Is.EqualTo(0));
                Assert.That(TownMap.Reach(camera.A, camera.B, TownCamera.RadiusA, TownCamera.RadiusB), Is.EqualTo(1).Within(1e-4f));
                Assert.That(OutlineDistance(camera.A, camera.B), Is.GreaterThanOrEqualTo(Pad - .01f));
                float a = camera.A, b = camera.B;
                Run(camera, .5f, rate);
                Assert.That(camera.A, Is.EqualTo(a));
                Assert.That(camera.B, Is.EqualTo(b));
            }
        }

        [Test]
        public void FastestFlingStaysWithinSoftAndSettles([Values(0, 60, 150, 240, 300)] int direction)
        {
            foreach (int rate in Rates)
            {
                var camera = Camera();
                double t = direction * Math.PI / 180;
                camera.Grab();
                // 30000 px/s for a fifth of a second, then let go at full speed.
                Pull(camera, (float)(6000 * Math.Cos(t)), (float)(6000 * Math.Sin(t)), .2f, rate);
                camera.Release();
                Assert.That(camera.Speed, Is.LessThanOrEqualTo(TownCamera.MaxSpeed * 1.0001f));
                Assert.That(camera.Speed, Is.GreaterThan(100));
                // Already past the boundary when let go: from there the overshoot only shrinks.
                Assert.That(camera.Over, Is.GreaterThan(TownCamera.Soft * .9f));
                float previous = camera.Over;
                int wobbles = 0;
                float peak = Run(camera, 2, rate, () =>
                {
                    if (camera.Over > previous + 1e-4f) wobbles++;
                    previous = camera.Over;
                });
                Assert.That(peak, Is.LessThanOrEqualTo(TownCamera.Soft));
                Assert.That(wobbles, Is.EqualTo(0));
                Assert.That(camera.Settled);
                Assert.That(camera.Over, Is.EqualTo(0));
                Assert.That(OutlineDistance(camera.A, camera.B), Is.GreaterThanOrEqualTo(Pad - .01f));
            }
        }

        [Test]
        public void GlideInsideTheTownSlowsToARest()
        {
            var camera = Camera();
            camera.Grab();
            Pull(camera, -90, 40, .25f, 60);
            camera.Release();
            float a = camera.A, b = camera.B;
            Run(camera, 3, 60);
            Assert.That(camera.Settled);
            Assert.That(camera.Over, Is.EqualTo(0));
            // 90 px to the left moves the view right; the glide carries on the same way.
            Assert.That(camera.A, Is.GreaterThan(a + .5f));
            Assert.That(camera.B, Is.LessThan(b - .2f));
            Assert.That(TownMap.Reach(camera.A, camera.B, TownCamera.RadiusA, TownCamera.RadiusB), Is.LessThan(1));
        }

        // Checklist 4-4. The same finger path at 24, 30, 60 and 120 Hz arrives within this tolerance,
        // during the glide and at rest.
        const float RateTolerance = .02f;

        [TestCase(-900f, 500f)]
        [TestCase(2400f, -300f)]
        [TestCase(-20000f, -9000f)]
        [TestCase(300f, 6000f)]
        public void EveryFrameRateArrivesAtTheSamePlace(float pixelsX, float pixelsY)
        {
            var seen = new List<float[]>();
            foreach (int rate in Rates)
            {
                var camera = Camera();
                camera.Grab();
                Pull(camera, pixelsX, pixelsY, .5f, rate);
                var row = new List<float> { camera.A, camera.B };
                camera.Release();
                // Half a second is a whole number of frames at every rate.
                for (int sample = 0; sample < 4; sample++)
                {
                    Run(camera, .5f, rate);
                    row.Add(camera.A);
                    row.Add(camera.B);
                }
                Run(camera, 1, rate);
                Assert.That(camera.Settled);
                row.Add(camera.A);
                row.Add(camera.B);
                seen.Add(row.ToArray());
            }
            for (int i = 1; i < seen.Count; i++)
            for (int k = 0; k < seen[0].Length; k++)
                Assert.That(seen[i][k], Is.EqualTo(seen[0][k]).Within(RateTolerance), Rates[i] + " Hz sample " + k);
        }

        [Test]
        public void CatchingTheCameraOnItsWayBackDoesNotMakeItJump()
        {
            var camera = Camera();
            camera.Grab();
            Pull(camera, -30000, 0, .5f, 60);
            Pull(camera, 0, 0, .3f, 60);
            camera.Release();
            Run(camera, .1f, 60);
            Assert.That(camera.Over, Is.InRange(.1f, TownCamera.Soft));
            float a = camera.A, b = camera.B;
            camera.Grab();
            Assert.That(camera.A, Is.EqualTo(a).Within(1e-3f));
            Assert.That(camera.B, Is.EqualTo(b).Within(1e-3f));
            camera.Drag(0, 0, 1f / 60);
            Assert.That(camera.A, Is.EqualTo(a).Within(1e-3f));
            // Pulling back in moves the camera at once: the finger has not run away past the boundary.
            camera.Drag(40, 0, 1f / 60);
            Assert.That(camera.A, Is.LessThan(a - .05f));
        }

        [Test]
        public void ReducedMotionStopsAtTheBoundaryWithoutGlideOrSpring()
        {
            var camera = Camera();
            camera.Motion(true);
            camera.Grab();
            Pull(camera, -30000, 12000, .4f, 60);
            Assert.That(camera.Over, Is.EqualTo(0));
            Assert.That(TownMap.Reach(camera.A, camera.B, TownCamera.RadiusA, TownCamera.RadiusB), Is.EqualTo(1).Within(1e-4f));
            // A short pull back answers at once.
            float a = camera.A;
            camera.Drag(60, 0, 1f / 60);
            Assert.That(camera.A, Is.LessThan(a - .5f));
            a = camera.A;
            float b = camera.B;
            camera.Drag(-200, 0, 1f / 60);
            camera.Release();
            Assert.That(camera.Settled);
            float after = camera.A;
            Run(camera, 1, 60);
            Assert.That(camera.A, Is.EqualTo(after));
            Assert.That(camera.Speed, Is.EqualTo(0));

            // Switching it on while the band is stretched snaps to the boundary too.
            camera = Camera();
            camera.Grab();
            Pull(camera, 0, 30000, .4f, 60);
            Assert.That(camera.Over, Is.GreaterThan(1));
            camera.Motion(true);
            Assert.That(camera.Over, Is.EqualTo(0));
        }

        [Test]
        public void PinchKeepsTheGroundUnderTheFingersAndTheZoomInRange()
        {
            foreach (var screen in Screens)
            {
                var camera = Camera(screen);
                float mx = screen[0] * .62f, my = screen[1] * .4f;
                camera.Unproject(mx, my, out float x, out float z);
                camera.PinchStart(mx, my, 200);
                for (int i = 1; i <= 30; i++)
                {
                    float nx = mx + i * 2, ny = my - i;
                    camera.Pinch(nx, ny, 200 + i * 9);
                    camera.Project(x, 0, z, out float px, out float py);
                    Assert.That(camera.Over, Is.EqualTo(0));
                    Assert.That(px, Is.EqualTo(nx).Within(.05f));
                    Assert.That(py, Is.EqualTo(ny).Within(.05f));
                }
                Assert.That(camera.Zoom, Is.EqualTo(2.35f).Within(1e-3f));
                camera.Pinch(mx, my, 5000);
                Assert.That(camera.Zoom, Is.EqualTo(TownPlan.ZoomMax));
                camera.Pinch(mx, my, 2);
                Assert.That(camera.Zoom, Is.EqualTo(TownPlan.ZoomMin));
                camera.Release();
                Run(camera, 1, 60);
                Assert.That(camera.Settled);
            }
        }

        [Test]
        public void PinchPastTheBoundaryIsHeldBackAndReturns()
        {
            var camera = Camera();
            camera.Place(TownPlan.IsleX + 500, TownPlan.IsleZ - 500, 1);
            Assert.That(camera.Over, Is.EqualTo(0));
            // Zooming out about a point far to the left pushes the centre to the right, past the boundary.
            camera.PinchStart(20, 200, 400);
            camera.Pinch(20, 200, 100);
            Assert.That(camera.Over, Is.InRange(.5f, TownCamera.Soft));
            camera.Release();
            Run(camera, 1.5f, 60);
            Assert.That(camera.Settled);
            Assert.That(camera.Over, Is.EqualTo(0));

            camera.Wheel(400, 200, 1.5f);
            Assert.That(camera.Zoom, Is.EqualTo(1.2f).Within(1e-4f));
            Assert.That(camera.Settled);
            camera.Wheel(400, 200, 0);
            camera.Wheel(400, 200, float.NaN);
            Assert.That(camera.Zoom, Is.EqualTo(1.2f).Within(1e-4f));
        }

        // Checklist 4-5. The ground point the camera looks at shows in the middle of the safe area, on
        // every screen and with a notch on one side or both.
        [Test]
        public void TheFocusShowsAtTheMiddleOfTheSafeArea()
        {
            foreach (var screen in Screens)
            foreach (float zoom in new[] { TownPlan.ZoomMin, 1, TownPlan.ZoomMax })
            {
                var camera = Camera(screen);
                camera.Place(4, -9, zoom);
                float cx = screen[2] + (screen[0] - screen[2] - screen[3]) * .5f, cy = (screen[1] - Acceptance.BottomInset) * .5f;
                camera.Project(camera.FocusX, 0, camera.FocusZ, out float px, out float py);
                Assert.That(px, Is.EqualTo(cx).Within(1e-3f));
                Assert.That(py, Is.EqualTo(cy).Within(1e-3f));
                // The screen height always holds the same stretch of ground, whatever its width.
                Assert.That(camera.PixelsPerUnit, Is.EqualTo(screen[1] / TownPlan.ViewUnits * zoom).Within(1e-3f));
                camera.Unproject(cx + 100, cy - 40, out float x, out float z);
                camera.Project(x, 0, z, out px, out py);
                Assert.That(px, Is.EqualTo(cx + 100).Within(.01f));
                Assert.That(py, Is.EqualTo(cy - 40).Within(.01f));
                // Height lifts a point straight up the screen.
                camera.Project(x, 2, z, out float hx, out float hy);
                Assert.That(hx, Is.EqualTo(px).Within(1e-3f));
                Assert.That(hy, Is.LessThan(py));

                // The boundary is the same on every screen: it is set on the ground, not in pixels.
                camera.Place(TownPlan.IsleX, TownPlan.IsleZ, zoom);
                camera.Grab();
                Pull(camera, -90000, 0, .5f, 60);
                Pull(camera, 0, 0, .3f, 60);
                camera.Release();
                Run(camera, 1.5f, 60);
                Assert.That(camera.A, Is.EqualTo(TownCamera.RadiusA).Within(1e-2f));
                Assert.That(camera.B, Is.EqualTo(0).Within(1e-2f));
            }
        }

        // Checklist 4-1. The web town kept the screen centre inside a box that shrank with the view
        // (data/town.js panLimits at f40902e). The boundary must reach further up and down the screen
        // than that box did at every zoom, while the centre stays Pad inside the island.
        [Test]
        public void VerticalRangeIsWiderThanTheWebBox()
        {
            foreach (var screen in Screens)
            foreach (float zoom in new[] { TownPlan.ZoomMin, 1, 1.8f, TownPlan.ZoomMax })
            {
                float ppu = screen[1] / TownPlan.ViewUnits * zoom;
                float wide = screen[0] / ppu, deep = screen[1] / (ppu * TownMap.SinPitch);
                const float c = .70710678f;
                float[] Axis(float low, float high, float plateauLow, float plateauHigh, float reach, float coverage)
                {
                    float inset = Math.Min(reach * coverage, (plateauHigh - plateauLow) * .42f);
                    float left = Math.Max(low - 3, plateauLow + inset), right = Math.Min(high + 3, plateauHigh - inset);
                    if (left <= right) return new[] { left, right };
                    float middle = Math.Min(high + 3, Math.Max(low - 3, (plateauLow + plateauHigh) * .5f));
                    return new[] { middle, middle };
                }
                var x = Axis(-32, 32, -35, 35, (wide * c + deep * c) * .5f, .66f);
                var z = Axis(-22, 22, -18, 24, (wide * c + deep * c) * .5f, .53f);
                float low = float.MaxValue, high = float.MinValue;
                foreach (float px in x)
                foreach (float pz in z)
                {
                    TownMap.ToView(px - TownPlan.IsleX, pz - TownPlan.IsleZ, out _, out float b);
                    low = Math.Min(low, b);
                    high = Math.Max(high, b);
                }
                Assert.That(2 * TownCamera.RadiusB, Is.GreaterThan((high - low) * 1.25f), screen[0] + " zoom " + zoom);
                Assert.That(TownCamera.RadiusB, Is.GreaterThan(high));
                Assert.That(-TownCamera.RadiusB, Is.LessThan(low));
            }
        }

        [Test]
        public void BadInputLeavesTheCameraWhereItWas()
        {
            var camera = Camera();
            camera.Place(float.NaN, 0, 1);
            camera.Screen(0, 0, float.NaN, 0);
            camera.Grab();
            camera.Drag(float.NaN, float.PositiveInfinity, 1f / 60);
            camera.Drag(10, 10, 0);
            camera.Pinch(float.NaN, 0, 10);
            camera.Release();
            camera.Advance(float.NaN);
            camera.Advance(-1);
            Run(camera, 1, 60);
            Assert.That(float.IsNaN(camera.A) || float.IsNaN(camera.B), Is.False);
            Assert.That(camera.Settled);
            Assert.That(camera.Zoom, Is.EqualTo(TownCamera.HomeZoom));
            // A long stall is taken as a quarter of a second at most.
            camera.Grab();
            Pull(camera, -600, 0, .2f, 60);
            camera.Release();
            camera.Advance(30);
            Assert.That(camera.Settled, Is.False);
        }
    }
}
