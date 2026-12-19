using System;

namespace CheeseCat
{
    // A piece that is small on the screen is drawn with a lighter mesh of the same model: some of the
    // model's own triangles' corners, joined anew by Tools/Migration/derive_town_detail.mjs. A lighter
    // mesh stands in only where it strays from the full one by less than Budget screen pixels. So the
    // level of a piece follows from its model, its size and how many pixels a ground unit covers; the
    // camera never tilts and the lens has no perspective, so nothing else enters.
    public static partial class TownDetail
    {
        // Screen pixels a lighter mesh may stray from the full one. Raise it only after measuring a
        // device (checklist 4-8) and looking at the result.
        public const float Budget = 1.5f;

        // Level 0 is the full mesh, Levels the lightest.
        public static int Triangles(int model, int level) =>
            level <= 0 ? TownPlan.Model(model).Triangles : TriangleTable[model * Levels + level - 1];

        // How far that level strays from the full mesh, in the model file's own units.
        public static float Error(int model, int level) =>
            level <= 0 ? 0 : ErrorTable[model * Levels + level - 1];

        // The lightest level of a model that stays within the budget at this scale on this screen.
        public static int Level(int model, float scale, float pixelsPerUnit)
        {
            if (!(scale > 0) || !(pixelsPerUnit > 0) || float.IsInfinity(scale) || float.IsInfinity(pixelsPerUnit))
                return 0;
            int level = 0;
            for (int i = 1; i <= Levels; i++)
                if (Error(model, i) * scale * pixelsPerUnit <= Budget) level = i;
            return level;
        }

        public static int Level(TownPiece piece, float pixelsPerUnit) =>
            Level(piece.Model, Math.Max(piece.ScaleX, Math.Max(piece.ScaleY, piece.ScaleZ)), pixelsPerUnit);

        // Triangles of the whole town, the ground included, as it is drawn on this screen.
        public static int Shown(float pixelsPerUnit)
        {
            int sum = TownPlan.Model(TownPlan.GroundModel).Triangles;
            for (int i = 0; i < TownPlan.PieceCount; i++)
            {
                var piece = TownPlan.Piece(i);
                sum += Triangles(piece.Model, Level(piece, pixelsPerUnit));
            }
            return sum;
        }
    }
}
