using System;

namespace CheeseCat
{
    public enum TownPieceKind { Plot, Sticker, Base, Prop, Outskirt }

    // One model of Assets/Models. Corners are those of its mesh as the file stores them.
    public readonly struct TownModel
    {
        public readonly string Name;
        public readonly float MinX, MinY, MinZ, MaxX, MaxY, MaxZ;
        public readonly int Triangles;
        public readonly bool Painted, TwoSided;
        public readonly float TintR, TintG, TintB;

        public TownModel(string name, float minX, float minY, float minZ, float maxX, float maxY, float maxZ,
            int triangles, bool painted, float r, float g, float b, bool twoSided)
        {
            Name = name;
            MinX = minX; MinY = minY; MinZ = minZ;
            MaxX = maxX; MaxY = maxY; MaxZ = maxZ;
            Triangles = triangles;
            Painted = painted;
            TintR = r; TintG = g; TintB = b;
            TwoSided = twoSided;
        }
    }

    // One model standing in the town. Position, yaw and tilt are the web's: x east, z south, radians.
    public readonly struct TownPiece
    {
        public readonly int Model;
        public readonly TownPieceKind Kind;
        public readonly string Zone;
        public readonly float X, Y, Z, Yaw, Tilt, ScaleX, ScaleY, ScaleZ;

        public TownPiece(int model, TownPieceKind kind, string zone, float x, float y, float z,
            float yaw, float tilt, float sx, float sy, float sz)
        {
            Model = model; Kind = kind; Zone = zone;
            X = x; Y = y; Z = z; Yaw = yaw; Tilt = tilt;
            ScaleX = sx; ScaleY = sy; ScaleZ = sz;
        }

        // The model importer mirrors x, so the scene is the web town mirrored in x: positions flip
        // their x, a turn about the vertical changes sign and a tilt about x keeps it.
        public float SceneX => -X;
        public float SceneYawDegrees => -Yaw * TownPlan.Degrees;
        public float SceneTiltDegrees => Tilt * TownPlan.Degrees;
    }

    public static partial class TownPlan
    {
        public const float Degrees = (float)(180 / Math.PI);
        public static int ModelCount => ModelTable.Length;
        public static int PieceCount => PieceTable.Length;
        public static TownModel Model(int index) => ModelTable[index];
        public static TownPiece Piece(int index) => PieceTable[index];

        public static int Triangles
        {
            get
            {
                int sum = ModelTable[GroundModel].Triangles;
                foreach (var piece in PieceTable) sum += ModelTable[piece.Model].Triangles;
                return sum;
            }
        }

        // The ground is the hill model laid flat across the island and a little past its outline.
        public static float GroundScaleA => 2 * (IsleA + GroundReach) / GroundWide;
        public static float GroundScaleB => 2 * (IsleB + GroundReach) / GroundDeep;
        public static float GroundScaleY => GroundRise / GroundHigh;
        // Its crown sits half its height above the level the models stand on.
        public static float GroundY => -GroundRise * .5f;
    }
}
