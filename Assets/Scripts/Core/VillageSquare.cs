using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // Looking out from the bakery. X runs to the right, Z towards the bridge.
    // The painted paving is 50 pixels per unit. The origin is the fountain,
    // not the middle of the texture. Each building faces its own stretch of lane.
    public static class VillageSquare
    {
        public const float Stream = 6.24f, Bank = 5.26f;
        public const float PixelX = 724, PixelY = 526, Pixels = 50;
        public const string Ground = "ground_hill_mound";
        public const string Bridge = "park_paw_bridge";
        public const float BridgeLength = 3.43f, BridgeFoot = -.42f;

        public readonly struct Piece
        {
            public readonly string Model;
            public readonly float X, Z, Size, Turn;
            public Piece(string model, float x, float z, float size, float turn = 0)
            {
                Model=model; X=x; Z=z; Size=size; Turn=turn;
            }
        }

        // Business order is fixed by BakeryBusiness. A future site still has a
        // destination: a railway platform or a rose garden until its shop opens.
        public static readonly IReadOnlyList<Piece> Shops = new[]
        {
            new Piece("bakery_building",      0, -4.33f, 3.99f, -9),
            new Piece("station_bakery_kiosk",-5.83f,-1.42f, 3.31f, 109),
            new Piece("h3d_cafe",             5.86f,-1.75f, 3.61f, -19)
        };
        public static readonly IReadOnlyList<Piece> BeforeOpening = new[]
        {
            new Piece("station_bus_stop", -5.83f,-1.25f, 3.03f, 16),
            new Piece("ground_gazebo",     5.86f,-1.76f, 3.66f,-16)
        };

        public static readonly IReadOnlyList<Piece> Surroundings = new[]
        {
            new Piece("plaza_fountain", 0,0,2.17f,-8),
            new Piece(Bridge, 0,Stream,BridgeLength),
            // The baker's garden. Leave the middle path and both shop doors clear.
            new Piece("hamlet_bakery_sign", 1.89f,-2.52f,1.35f,-18),
            new Piece("hamlet_white_fence",-3.03f,-2.89f,1.96f,8),
            new Piece("hamlet_white_fence", 3.04f,-2.88f,1.91f,-9),
            new Piece("hamlet_veg_garden", -3.36f,-4.04f,2.17f,9),
            new Piece("ground_rose_bush", 3.38f,-3.92f,1.68f,48),
            new Piece("ground_cherry_tree", 3.61f,-5.45f,3.83f,-13),
            new Piece("ground_pine_trees", -3.8f,-6.36f,4.08f,31),
            new Piece("farm_flower_barrow",-2.48f,-2.07f,1.48f,47),
            new Piece("plaza_macaron_lamp",-3.65f,-1.23f,1.72f,23),
            new Piece("plaza_macaron_lamp", 3.55f,-1.56f,1.76f,-31),

            // The station and the park read as different neighbourhoods from day one.
            new Piece("hamlet_muffin_station",-9.79f,-2.17f,3.89f,19),
            new Piece("station_clock",-8.02f,-.07f,2.43f,15),
            new Piece("hamlet_white_fence",-10.44f,.02f,3.56f,1),
            new Piece("ground_rose_bush",-9.48f,.32f,1.21f),
            new Piece("ground_cherry_tree",-12.2f,-1.28f,4.17f,14),
            new Piece("hamlet_cream_windmill",-6.33f,-5.48f,3.75f,24),
            new Piece("park_croissant_swing",9.02f,-.64f,2.55f,-18),
            new Piece("hamlet_white_fence",9.66f,-1.67f,3.91f,-12),
            new Piece("ground_cherry_tree",10.52f,-2.97f,4.69f,38),
            new Piece("hamlet_jam_cottage",7.08f,-5.56f,3.98f,-13),
            new Piece("ground_rose_bush",7.57f,-.02f,1.36f,-31),
            new Piece("ground_pine_trees",12.56f,-.77f,4.13f,-15),

            // Gardens follow the stream. Keep space around the bridge for walkers.
            new Piece("hamlet_white_fence",-4.66f,4.43f,3.7f,-4),
            new Piece("ground_rose_bush",-5.78f,3.72f,1.74f,31),
            new Piece("plaza_waffle_bench",-3.89f,3.49f,1.7f,169),
            new Piece("ground_cherry_tree",-8.33f,3.95f,3.59f,13),
            new Piece("front_flowerbed", -10.38f,3.38f,2.68f,-33),
            new Piece("plaza_macaron_lamp",-1.57f,4.82f,1.7f),
            new Piece("ground_rose_bush",-1.53f,4.29f,1.07f,31),
            new Piece("ground_rose_bush",1.55f,4.47f,1.35f,11),
            new Piece("hamlet_white_fence",4.78f,4.54f,3.76f,7),
            new Piece("front_flowerbed",4.38f,3.32f,2.32f,17),
            new Piece("plaza_macaron_lamp",6.32f,4.15f,1.88f,-23),
            new Piece("ground_pine_trees",8.05f,4.44f,3.23f,42),
            new Piece("ground_cherry_tree",10.35f,3.59f,3.8f,-23),

            // The tablet and zoomed-out edges of the diorama.
            new Piece("ground_pine_trees",-10.19f,-5.79f,4.88f,31),
            new Piece("hamlet_tiny_cottage", -3.29f,-9.01f,3.2f,21),
            new Piece("ground_cherry_tree", .27f,-8.59f,3.96f,82),
            new Piece("ground_pine_trees",4.68f,-8.63f,4.27f,-31),
            new Piece("ground_pine_trees",10.51f,-6.52f,4.91f,-27),
            new Piece("ground_pine_trees",-11.82f,4.53f,3.04f),
            new Piece("ground_pine_trees",-10.91f,8.98f,4.58f,21),
            new Piece("ground_cherry_tree",-6.87f,9.76f,3.57f,59),
            new Piece("ground_rose_bush",-3.55f,8.94f,2.27f,-15),
            new Piece("hamlet_white_fence", -2.78f,8.43f,3.2f,7),
            new Piece("hamlet_white_fence", 2.59f,8.52f,3.1f,-5),
            new Piece("ground_pine_trees",4.65f,9.17f,3.52f,-14),
            new Piece("ground_cherry_tree",8.67f,9.82f,4.14f,-16),
            new Piece("ground_rose_bush",11.87f,8.84f,2.72f,55)
        };

        // The imported bridge has a shallow arched deck. Rest its two ends in
        // the banks and lift paws by the measured height of the central boards.
        public static float Deck(float z)
        {
            float span=(z-Stream)*2/BridgeLength;
            return .41f*Math.Max(0,1-span*span);
        }

        // These are neighbours out for a walk, never paying customers. Separate
        // paths keep the bridge, fountain and both shop entrances clear.
        public static GuestLine.Spot Walk(int cat, float seconds)
        {
            if ((uint)cat>=3) return default;
            float leg=cat==2 ? 7.5f : cat==1 ? 3.8f : 3.3f;
            float time=(seconds+(cat==2 ? 2.3f : cat==1 ? 6.6f : 1.6f))%(2*(leg+1));
            bool back=time>=leg+1;
            float phase=back ? time-leg-1 : time;
            // Integrate the same short acceleration and braking ramp that the
            // paws use. The root comes to rest before turning on the spot.
            const float ramp=1f/6;
            float edge=Math.Max(0,Math.Min(phase,leg-phase));
            float pace=Math.Min(1,edge/ramp);
            float progress=(edge<ramp ? edge*pace*.5f : edge-ramp*.5f)/(leg-ramp);
            if (phase>leg*.5f) progress=1-progress;
            float u=back ? 1-progress : progress;
            float turn=Math.Max(0,phase-leg);
            turn=turn*turn*(3-2*turn);
            float heading=back ? 1-turn : turn;
            float distance=cat==2 ? 7 : 2.54f;
            // VisitorRig plays six strides per unit of Steps. The village cats
            // cover about half a unit per stride, ending on a whole stride.
            float steps=(back ? 1+progress : progress)*(cat==2 ? 14 : 5)/6;
            if (cat==2) return new GuestLine.Spot(0,1.87f+distance*u,180*heading,steps,pace);
            int side=cat==0 ? -1 : 1;
            // Follow the tangent of the curve around the fountain. World X
            // is reversed in the scene, just as in the queue at the bakery.
            float yaw=BakerPath.Heading(-side*distance,-1.1f*(1-u));
            return new GuestLine.Spot(side*(1.78f+distance*u),.11f+.55f*(1-u)*(1-u),
                yaw+side*180*heading,steps,pace);
        }
    }
}
