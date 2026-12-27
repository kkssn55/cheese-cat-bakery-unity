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
        public const string Windmill = "homes_gingerbread_windmill";
        public const float BridgeLength = 3.43f, BridgeFoot = -.39f;
        public const int BridgeWalker = 2, CrossingStrides = 14;
        // Place the step centres on the wood in both directions, clear of the gaps.
        public const float CrossingStart = 1.75f, CrossingStride = .5f;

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
            new Piece("bakery_building",          0, -4.88f, 4.02f,-7),
            new Piece("hamlet_green_roof_bakery",-5.83f,-1.92f,3.55f,14),
            new Piece("h3d_flower_shop",          5.86f,-2.05f,3.69f,-15)
        };
        public static readonly IReadOnlyList<Piece> BeforeOpening = new[]
        {
            new Piece("station_bus_stop", -5.83f,-1.75f, 3.12f,13),
            new Piece("ground_gazebo",     5.86f,-2.09f, 3.94f,-12)
        };

        // Use the original GLB paint for these street landmarks. The narrow
        // clock with a tiled roof leaves both the post office and train clear.
        public static readonly IReadOnlyList<Piece> Fixtures = new[]
        {
            new Piece("hamlet_garden_fountain", 0,0,2.17f,-8),
            new Piece("hamlet_cookie_clock_tower",-8.36f,-2.85f,3.09f,9),
            new Piece("ground_market_stall",-8.52f,-.48f,1.94f,8),
            new Piece("hamlet_street_lamp", -3.51f,-1.57f,1.93f,16),
            new Piece("hamlet_street_lamp",  3.58f,-1.58f,1.95f,-13),
            new Piece("hamlet_street_lamp", -1.64f,4.56f,1.84f,22),
            new Piece("hamlet_street_lamp",  5.72f,4.01f,1.84f,-30),
            new Piece("hamlet_street_lamp", -11.12f,-.08f,2.1f,15)
        };

        public static readonly IReadOnlyList<Piece> Surroundings = new[]
        {
            new Piece(Bridge, 0,Stream,BridgeLength),
            // A little working garden behind the red tiles.
            new Piece("hamlet_bakery_sign",1.81f,-2.78f,1.35f,-18),
            new Piece("hamlet_white_fence",-3.04f,-3.01f,1.92f,7),
            new Piece("hamlet_white_fence", 3.04f,-2.94f,1.91f,-9),
            new Piece("hamlet_veg_garden",-3.06f,-4.28f,1.84f,9),
            new Piece("ground_flower_hedge",3.32f,-3.86f,1.71f,48),
            new Piece("ground_cherry_tree",3.27f,-5.29f,3.77f,-13),
            new Piece("ground_pine_trees",-3.61f,-5.97f,3.13f,31),
            new Piece("farm_flower_barrow",-2.67f,-2.15f,1.64f,36),
            new Piece("hamlet_tiny_cottage",-1.77f,-9.67f,3.42f,18),
            new Piece("ground_cherry_tree",.83f,-9.22f,3.87f,82),
            new Piece("ground_flower_hedge",2.27f,-9.06f,1.62f,7),
            new Piece("ground_pine_trees",4.53f,-8.86f,4.45f,-31),

            // Keep the sight line across the two low platforms to the train clear.
            new Piece("h3d_post_office",-10.99f,-2.57f,3.55f,13),
            new Piece("ground_mailbox",-9.92f,-.67f,1.46f,14),
            new Piece("hamlet_white_fence",-11.73f,-.56f,1.9f,-6),
            new Piece("ground_rose_shrub",-10.65f,-.19f,1.31f),
            new Piece("ground_cherry_tree",-13.17f,-1.94f,4.33f,14),
            new Piece("ground_pine_trees",-12.04f,-9.58f,4.47f,31),
            new Piece("ground_cherry_tree",-9.11f,-9.47f,3.73f,44),
            new Piece("hamlet_tiny_cottage",-6.32f,-9.73f,2.99f,0),
            new Piece("ground_flower_hedge",-10.91f,-5.59f,1.77f,0),
            new Piece("hamlet_white_fence",-7.73f,-4.03f,2.28f,-2),
            new Piece("hamlet_white_fence",-5.12f,-4.05f,2.3f,2),

            // Outdoor tables: a basket, an arch of flowers and space to wave.
            new Piece("homes_flower_arch",8.72f,-1.57f,2.41f,-23),
            new Piece("hamlet_white_fence",10.96f,-1.99f,2.33f,-10),
            new Piece("ground_cherry_tree",10.34f,-3.55f,4.37f,22),
            new Piece(Windmill,8.02f,-5.25f,3.25f,-14),
            new Piece("hamlet_rose_gate",8.26f,-9.54f,2.55f,20),
            new Piece("ground_pine_trees",11.21f,-9.57f,4.57f,23),
            new Piece("ground_rose_bush",7.45f,-.27f,1.24f,-31),
            new Piece("hamlet_picnic_umbrella",11.51f,-.49f,2.63f,-26),
            new Piece("ground_pine_trees",13.43f,-1.92f,4.12f,-31),
            new Piece("park_picnic_set",9.92f,2.42f,2.48f,-31),
            new Piece("hamlet_flower_wheelbarrow",10.01f,-.46f,1.41f,-24),
            new Piece("ground_rose_shrub",11.34f,2.82f,1.45f,-3),

            // Open the river edge. Only low flowers stand in front of walkers.
            new Piece("hamlet_white_fence",-4.56f,4.71f,3.51f,-4),
            new Piece("ground_flower_hedge",-6.43f,4.06f,1.64f,31),
            new Piece("plaza_waffle_bench",-8.04f,3.29f,1.66f,-12),
            new Piece("ground_cherry_tree",-10.66f,4.19f,3.21f,16),
            new Piece("ground_rose_shrub",-9.17f,4.38f,1.47f,-3),
            new Piece("ground_pine_trees",-12.31f,4.55f,3.17f,-15),
            new Piece("ground_rose_bush",-1.53f,4.15f,1.03f,31),
            new Piece("ground_rose_shrub",1.63f,4.51f,1.53f,15),
            new Piece("hamlet_white_fence",4.08f,4.54f,3.35f,7),
            new Piece("ground_flower_hedge",3.71f,3.86f,1.42f,-12),
            new Piece("hamlet_teacup_planter",6.08f,4.11f,1.17f,-13),
            new Piece("ground_pine_trees",7.88f,4.31f,2.63f,28),
            new Piece("ground_cherry_tree",12.77f,4.49f,3.36f,-23),
            new Piece("ground_pine_trees",-10.91f,9.14f,4.58f,21),
            new Piece("ground_cherry_tree",-6.98f,10.68f,3.24f,59),
            new Piece("ground_flower_hedge",-4.93f,9.16f,1.63f,3),
            new Piece("ground_rose_shrub",-3.09f,8.78f,2.03f,-15),
            new Piece("hamlet_white_fence",-2.53f,8.22f,2.75f,7),
            new Piece("hamlet_white_fence",2.64f,8.15f,2.86f,-5),
            new Piece("ground_pine_trees",4.65f,9.72f,3.46f,-14),
            new Piece("ground_cherry_tree",8.66f,10.34f,3.69f,-16),
            new Piece("ground_rose_bush",11.67f,8.84f,2.48f,55)
        };

        // The imported bridge has a shallow arched deck. Rest its two ends in
        // the banks and lift paws by the measured height of the central boards.
        public static float Deck(float z)
        {
            float span=(z-Stream)*2/BridgeLength;
            return .41f*Math.Max(0,1-span*span);
        }

        // Two pairs meet outside their own shops. The bridge walker and the
        // baker stay on separate paths. None participate in the customer queue.
        public const int Residents = 6;
        public const float Railway = -7.42f;
        public const float Platform = -7.95f;
        public const float TrainPeriod = 24;
        public static float Train(float seconds)
        {
            // Cruise to the platform, brake, stop, then pick up speed. The two
            // ends of the cycle are both outside the furthest camera position.
            float t=(seconds+11)%TrainPeriod;
            const float brake=10, depart=16;
            if (t<brake) return 18-(18-Platform)*(t/11);
            if (t<12) return Platform+(18-Platform)/11*(12-t)*(12-t)*.25f;
            if (t<depart) return Platform;
            float u=t-depart;
            return Platform-2.35f*(u<2 ? u*u*.25f : u-1);
        }

        public static GuestLine.Spot Walk(int cat,float seconds)
        {
            if ((uint)cat>=Residents || !(seconds>=0) || float.IsInfinity(seconds)) return default;
            bool outer=cat==3 || cat==4;
            int lane=outer ? cat-3 : cat;
            float leg=lane==2 ? 7.5f : lane==5 ? 3.5f : lane==1 ? 3.8f : 3.3f;
            float offset=lane==2 ? 2.3f : lane==5 ? 3.52f : lane==1 ? 6.6f : 1.6f;
            float time=(seconds+offset)%(2*(leg+1));
            bool back=time>=leg+1;
            float phase=back ? time-leg-1 : time;
            // Integrate the same acceleration and braking ramp as the paws.
            const float ramp=1f/6;
            float edge=Math.Max(0,Math.Min(phase,leg-phase));
            float pace=Math.Min(1,edge/ramp);
            float progress=(edge<ramp ? edge*pace*.5f : edge-ramp*.5f)/(leg-ramp);
            if (phase>leg*.5f) progress=1-progress;
            float u=back ? 1-progress : progress;
            // Let each pair face one another before turning towards the square.
            float hold=(!back && lane<2) ? .39f : 0;
            float turn=Math.Max(0,(phase-leg-hold)/(1-hold));
            turn=turn*turn*(3-2*turn);
            float heading=back ? 1-turn : turn;
            float steps=(back ? 1+progress : progress)*(lane==BridgeWalker ? CrossingStrides : lane==5 ? 4 : 5)/6;
            if (lane==BridgeWalker) return new GuestLine.Spot(0,CrossingStart+CrossingStrides*CrossingStride*u,
                180*heading,steps,pace);
            if (lane==5) return new GuestLine.Spot(-1.04f+2.08f*u,-1.76f,-90+180*heading,steps,pace);
            int side=lane==0 ? -1 : 1;
            if (outer)
            {
                float facing=BakerPath.Heading(side*2.54f,-.28f);
                return new GuestLine.Spot(side*(8.23f-2.54f*u),.89f-.28f*u,
                    facing-side*180*heading,steps,pace);
            }
            float yaw=BakerPath.Heading(-side*2.54f,-1.1f*(1-u));
            return new GuestLine.Spot(side*(1.78f+2.54f*u),.11f+.55f*(1-u)*(1-u),
                yaw+side*180*heading,steps,pace);
        }

        public static float Greeting(int cat,float seconds)
        {
            if (cat!=0 && cat!=1 && cat!=3 && cat!=4) return 0;
            bool west=cat==0 || cat==3;
            float t=(seconds+(west ? 1.6f : 6.6f))%(west ? 8.6f : 9.6f)-(west ? 3.3f : 3.8f);
            // A call and an answer, fading before the turn finishes.
            return Wave(t+(cat>=3 ? .03f : .36f),.93f);
        }

        public static float Wave(float elapsed,float duration)
        {
            if (duration<=0 || elapsed<=0 || elapsed>=duration) return 0;
            float t=elapsed/duration;
            float v=Math.Min(1,Math.Min(t*4,(1-t)*3));
            return v*v*(3-2*v);
        }
    }
}
