using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    // Checklist 4-8: lighter meshes where a piece is small on the screen, and the frame time measure.
    public sealed class TownDetailCoreTests
    {
        // Pixels per ground unit: screen height over the ground it holds, times the zoom.
        static float Pixels(float height, float zoom) => TownMap.PixelsPerUnit(height, zoom);

        static float Scale(TownPiece piece) => Math.Max(piece.ScaleX, Math.Max(piece.ScaleY, piece.ScaleZ));

        [Test]
        public void EveryModelHasLighterMeshesThatGetLighterAndStrayFurther()
        {
            Assert.That(TownDetail.Levels, Is.EqualTo(2));
            long full = 0, lightest = 0;
            for (int model = 0; model < TownPlan.ModelCount; model++)
            {
                string name = TownPlan.Model(model).Name;
                Assert.That(TownDetail.Triangles(model, 0), Is.EqualTo(TownPlan.Model(model).Triangles), name);
                Assert.That(TownDetail.Error(model, 0), Is.Zero, name);
                for (int level = 1; level <= TownDetail.Levels; level++)
                {
                    Assert.That(TownDetail.Triangles(model, level), Is.InRange(1, TownDetail.Triangles(model, level - 1)), name);
                    float error = TownDetail.Error(model, level);
                    Assert.That(float.IsNaN(error) || float.IsInfinity(error), Is.False, name);
                    Assert.That(error, Is.GreaterThan(0).And.AtLeast(TownDetail.Error(model, level - 1)), name);
                    // The limits of the derivation: 1.5 % and 4 % of the model's largest extent.
                    var m = TownPlan.Model(model);
                    float extent = Math.Max(m.MaxX - m.MinX, Math.Max(m.MaxY - m.MinY, m.MaxZ - m.MinZ));
                    Assert.That(error, Is.LessThanOrEqualTo(extent * (level == 1 ? .015f : .04f) * 1.001f + 1e-5f), name);
                }
                full += TownDetail.Triangles(model, 0);
                lightest += TownDetail.Triangles(model, TownDetail.Levels);
            }
            // Summed over the models, the lightest meshes hold less than a fifth of the triangles.
            Assert.That(lightest * 5, Is.LessThan(full));
        }

        [Test]
        public void ALighterMeshIsUsedOnlyWithinTheBudgetOfScreenPixels()
        {
            Assert.That(TownDetail.Budget, Is.InRange(.5f, 2f));
            foreach (float height in new float[] { Acceptance.CompactHeight, Acceptance.WideHeight, 720, 1080, 1440 })
                foreach (float zoom in new[] { TownPlan.ZoomMin, 1f, 1.6f, TownPlan.ZoomMax })
                {
                    float pixels = Pixels(height, zoom);
                    for (int i = 0; i < TownPlan.PieceCount; i++)
                    {
                        var piece = TownPlan.Piece(i);
                        int level = TownDetail.Level(piece, pixels);
                        Assert.That(level, Is.InRange(0, TownDetail.Levels));
                        float strays = TownDetail.Error(piece.Model, level) * Scale(piece) * pixels;
                        Assert.That(strays, Is.LessThanOrEqualTo(TownDetail.Budget * 1.0001f), TownPlan.Model(piece.Model).Name);
                    }
                }
        }

        [Test]
        public void CloserNeverMeansLighter()
        {
            for (int i = 0; i < TownPlan.PieceCount; i++)
            {
                var piece = TownPlan.Piece(i);
                int before = TownDetail.Levels;
                for (float pixels = 4; pixels < 2000; pixels *= 1.07f)
                {
                    int level = TownDetail.Level(piece, pixels);
                    Assert.That(level, Is.LessThanOrEqualTo(before), TownPlan.Model(piece.Model).Name);
                    before = level;
                }
                // Close enough, every piece shows its full mesh.
                Assert.That(before, Is.Zero, TownPlan.Model(piece.Model).Name);
            }
            int last = int.MinValue;
            for (float pixels = 4; pixels < 2000; pixels *= 1.07f)
            {
                int shown = TownDetail.Shown(pixels);
                Assert.That(shown, Is.GreaterThanOrEqualTo(last));
                last = shown;
            }
            Assert.That(last, Is.EqualTo(TownPlan.Triangles));
        }

        [Test]
        public void TheWidestViewOfASmallScreenDrawsLessThanHalfTheTriangles()
        {
            // A 720-pixel-high phone zoomed all the way out: the view that holds the most pieces.
            Assert.That(TownDetail.Shown(Pixels(720, TownPlan.ZoomMin)), Is.LessThan(TownPlan.Triangles / 2));
            // The compact check screen at the home zoom.
            Assert.That(TownDetail.Shown(Pixels(Acceptance.CompactHeight, TownCamera.HomeZoom)), Is.LessThan(TownPlan.Triangles / 3));
            // The ground is one model laid across the whole island: never lighter.
            Assert.That(TownDetail.Level(TownPlan.GroundModel, TownPlan.GroundScaleA, Pixels(720, TownPlan.ZoomMin)), Is.Zero);
            // A large screen at the closest zoom shows every model in full.
            Assert.That(TownDetail.Shown(Pixels(1440, TownPlan.ZoomMax)), Is.EqualTo(TownPlan.Triangles));
        }

        [TestCase(0f)]
        [TestCase(-3f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void ABrokenScreenSizeKeepsTheFullMesh(float pixels)
        {
            Assert.That(TownDetail.Level(TownPlan.Piece(0), pixels), Is.Zero);
            Assert.That(TownDetail.Level(0, pixels, 20), Is.Zero);
            Assert.That(TownDetail.Shown(pixels), Is.EqualTo(TownPlan.Triangles));
        }

        [Test]
        public void PaceRanksFrameTimesByNearestRank()
        {
            var pace = new TownPace(100);
            Assert.That(pace.Count, Is.Zero);
            Assert.That(pace.Percentile(.95f), Is.Zero);
            Assert.That(pace.Within, Is.False);
            // 100 frames of 1 to 100 ms, out of order.
            for (int i = 0; i < 100; i++) pace.Add((i * 37 % 100 + 1) / 1000f);
            Assert.That(pace.Count, Is.EqualTo(100));
            Assert.That(pace.Percentile(.95f), Is.EqualTo(.095f).Within(1e-6f));
            Assert.That(pace.Percentile(.5f), Is.EqualTo(.05f).Within(1e-6f));
            Assert.That(pace.Percentile(0), Is.EqualTo(.001f).Within(1e-6f));
            Assert.That(pace.Percentile(1), Is.EqualTo(.1f).Within(1e-6f));
            Assert.That(pace.Percentile(float.NaN), Is.EqualTo(.1f).Within(1e-6f));
            Assert.That(pace.Worst, Is.EqualTo(.1f).Within(1e-6f));
            Assert.That(pace.Mean, Is.EqualTo(.0505f).Within(1e-5f));
            Assert.That(pace.Within, Is.False);
            // Full: later frames are not kept.
            pace.Add(5);
            Assert.That(pace.Count, Is.EqualTo(100));
            Assert.That(pace.Worst, Is.EqualTo(.1f).Within(1e-6f));
            pace.Clear();
            Assert.That(pace.Count, Is.Zero);
            Assert.That(pace.Worst, Is.Zero);
            Assert.That(pace.Mean, Is.Zero);
        }

        [Test]
        public void PaceHoldsThirtyFramesASecondAtTheNinetyFifthPercentile()
        {
            Assert.That(TownPace.LimitMilliseconds, Is.EqualTo(33.333f).Within(.001f));
            var pace = new TownPace();
            // 95 frames on time and 5 slow ones: the 95th percentile is still on time.
            for (int i = 0; i < 95; i++) pace.Add(.0333f);
            for (int i = 0; i < 5; i++) pace.Add(.05f);
            Assert.That(pace.Within);
            // One more slow frame tips it.
            pace.Add(.05f);
            Assert.That(pace.Within, Is.False);
            // Times that are not times are left out.
            int count = pace.Count;
            pace.Add(float.NaN);
            pace.Add(float.PositiveInfinity);
            pace.Add(-1);
            Assert.That(pace.Count, Is.EqualTo(count));
        }
    }
}
