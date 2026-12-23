using System;

namespace CheeseCat
{
    public enum WorkPlace { Floor, Flour, Milk, Egg, Board, Oven, Display, Stockroom, Dispatch, PickUp, Window, Garden, Corner }

    // Top-down plan. Coordinates are in the room's frame (+x to the till, +z to the front).
    // The cook and customer have separate lanes. The board has a lip on all four sides.
    public sealed class ShopFloor
    {
        public const float Flour = -4.86f, Milk = -3.34f, Egg = -1.82f, Bins = -1.91f;
        public const float Board = -3.34f, BoardZ = 1.29f, Hearth = .28f, Counter = 2.10f;
        public const float Frontage = 2.1f, TeaEdge = -5.34f, TableAisle = 1.24f;
        public const float Left = TeaEdge-Frontage, Right = 1.22f, Back = -.97f, Front = 2.74f;
        public const float West = -4.75f, East = -1.92f, North = .20f, South = 2.38f;
        public const float Pace = 2.30f, Stride = .75f;
        const float Brake = 9f, TurnRate = 520f;
        const int Vertices = 7, End=Vertices-1;

        readonly struct Point
        {
            public readonly float x, z;
            public Point(float x,float z) { this.x=x; this.z=z; }
        }

        readonly Point[] node = { default, new Point(West,North), new Point(East,North),
            new Point(East,South), new Point(West,South), new Point(TeaEdge,TableAisle), default };
        readonly float[] distance = new float[Vertices];
        readonly bool[] visited = new bool[Vertices];
        readonly int[] previous = new int[Vertices];
        readonly Point[] route = new Point[Vertices];
        int left;
        float final, speed, angularSpeed;
        public float X { get; private set; } = -.55f;
        public float Z { get; private set; } = 1.06f;
        public float Yaw { get; private set; } = -12;
        public float PaceRatio => speed / Pace;
        public float Travel { get; private set; }
        public float Turn { get; private set; }
        public WorkPlace Target { get; private set; }
        public bool Moving => speed > 0;
        public bool Active => left != 0;
        public float TargetX => route[0].x;
        public float TargetZ => route[0].z;

        static float Clip(float value,float lo,float hi) => Math.Min(hi, Math.Max(lo, value));
        static float Size(float x,float z) => (float)Math.Sqrt(x*x + z*z);
        static bool Finite(float a) => !float.IsNaN(a) && !float.IsInfinity(a);

        public const float WingWidth = 2.1f;
        public const float Window = TeaEdge-Frontage*.5f, Warehouse = Window-WingWidth, Dispatch = Warehouse-WingWidth;
        // The diner sits left of the placemat. The baker approaches from
        // the right, outside the diner's footprint even when turning to serve.
        public const float GuestSeatX = -.45f, ServingSide = .52f;
        public static float TableX(int seat) => Window-WingWidth*seat;
        public float WestWall { get; private set; } = Left;
        public void Expand(int level) => WestWall = Left - Math.Min(2,Math.Max(0,level))*WingWidth;
        public bool Walkable(float x,float z) => x>=WestWall && x<=Right && z>=Back && z<=Front &&
            (x<=West || x>=East || z<=North || z>=South) && (x>=TeaEdge || z<=TableAisle);

        public static bool Inside(float x,float z) => x >= Left && x <= Right && z >= Back && z <= Front &&
            (x <= West || x >= East || z <= North || z >= South);

        Point Safe(float x,float z)
        {
            x=Clip(x,WestWall,Right);
            z=Clip(z,Back,Front);
            if (Walkable(x,z)) return new Point(x,z);
            if (x<TeaEdge && z>TableAisle)
                return TeaEdge-x < z-TableAisle ? new Point(TeaEdge,z) : new Point(x,TableAisle);
            float d=Math.Min(Math.Min(x-West,East-x),Math.Min(z-North,South-z));
            if (d==x-West) x=West;
            else if (d==East-x) x=East;
            else if (d==z-North) z=North;
            else z=South;
            return new Point(x,z);
        }

        // Clip a line against the open rectangle. A tangent along the lip is a legal route.
        static bool Crosses(float start,float end,float lo,float hi,ref float t0,ref float t1)
        {
            if (end==start) return start>lo && start<hi;
            float a=(lo-start)/(end-start), b=(hi-start)/(end-start);
            t0=Math.Max(t0,Math.Min(a,b));
            t1=Math.Min(t1,Math.Max(a,b));
            return t1>t0;
        }

        public static bool Clear(float x,float z,float tx,float tz)
        {
            float a=0, b=1;
            if (Crosses(x,tx,West,East,ref a,ref b) && Crosses(z,tz,North,South,ref a,ref b)) return false;
            a=0; b=1;
            return !(Crosses(x,tx,Left-2*WingWidth-1,TeaEdge,ref a,ref b) &&
                Crosses(z,tz,TableAisle,Front+1,ref a,ref b));
        }

        public void Place(float x,float z,float yaw)
        {
            Stop();
            if (!Finite(x) || !Finite(z) || !Finite(yaw)) return;
            var p = Safe(x,z);
            X=p.x; Z=p.z; Yaw=BakerPath.Delta(0,yaw);
        }

        public void Stop()
        {
            left=0; Target=WorkPlace.Floor; speed=Turn=angularSpeed=0;
        }

        public void Walk(float x,float z)
        {
            if (Finite(x) && Finite(z)) Plan(WorkPlace.Floor,Safe(x,z),0);
        }

        public void Approach(WorkPlace where)
        {
            switch (where)
            {
                case WorkPlace.Flour: Plan(where,new Point(Flour, Back),180); break;
                case WorkPlace.Milk: Plan(where,new Point(Milk, Back),180); break;
                case WorkPlace.Egg: Plan(where,new Point(Egg, Back),180); break;
                case WorkPlace.Board: Plan(where,new Point(East, BoardZ),-90); break;
                case WorkPlace.Oven: Plan(where,new Point(Hearth, -.64f),180); break;
                case WorkPlace.Stockroom:
                    if (Warehouse>=WestWall) Plan(where,new Point(Warehouse,Back),180);
                    break;
                case WorkPlace.Dispatch:
                    if (Dispatch>=WestWall) Plan(where,new Point(Dispatch,Back),180);
                    break;
                case WorkPlace.PickUp:
                case WorkPlace.Display: Plan(where,new Point(Right, .96f),90); break;
                case WorkPlace.Window:
                case WorkPlace.Garden:
                case WorkPlace.Corner:
                    float counter=TableX(where-WorkPlace.Window);
                    if (counter>=WestWall) Plan(where,new Point(counter+ServingSide,TableAisle),-23);
                    break;
            }
        }

        // A path can turn at an island corner or the inside corner of the dining area.
        // Reuse the graph during drags without allocating or rounding to a grid.
        void Plan(WorkPlace where, Point end, float heading)
        {
            node[0]=new Point(X,Z);
            node[End]=end;
            Target=where;
            final=heading;
            for(int i=0;i<Vertices;i++)
            {
                distance[i]=i==0?0:float.PositiveInfinity;
                visited[i]=false;
            }
            for(;;)
            {
                int u=-1;
                for(int i=0;i<Vertices;i++)
                    if(!visited[i] && (u<0 || distance[i]<distance[u])) u=i;
                if(u<0 || float.IsInfinity(distance[u])) { Stop(); return; }
                if(u==End) break;
                visited[u]=true;
                for(int v=1;v<Vertices;v++)
                {
                    if(visited[v]) continue;
                    Point a=node[u], b=node[v];
                    float d=distance[u]+Size(b.x-a.x,b.z-a.z);
                    if(d>=distance[v] || !Clear(a.x,a.z,b.x,b.z)) continue;
                    previous[v]=u; distance[v]=d;
                }
            }
            left=0;
            for(int i=End;i>0;i=previous[i]) route[left++]=node[i];
        }

        bool Face(float angle,float dt)
        {
            float delta=BakerPath.Delta(Yaw,angle);
            // Accelerate into a pivot and brake for the last few degrees. A new tap may
            // reverse a turn. Never keep swinging in the direction of the previous tap.
            const float torque=4700f;
            if (delta*angularSpeed<0) angularSpeed=0;
            float limit=Math.Min(TurnRate,Math.Abs(angularSpeed)+torque*dt);
            limit=Math.Min(limit,(float)Math.Sqrt(2*torque*Math.Abs(delta)));
            angularSpeed=Clip(delta/dt,-limit,limit);
            Turn=angularSpeed/TurnRate;
            Yaw=BakerPath.Delta(0,Yaw+angularSpeed*dt);
            return Math.Abs(BakerPath.Delta(Yaw,angle))<.005f;
        }

        public WorkPlace Advance(float seconds)
        {
            Turn=0;
            if(!Active || !Finite(seconds) || seconds<=0) return WorkPlace.Floor;
            float dt=Math.Min(.05f,seconds);
            Point end=route[left-1];
            float dx=end.x-X, dz=end.z-Z, span=Size(dx,dz);
            if(span<.00001f)
            {
                X=end.x; Z=end.z;
                speed=0;
                if(left>1) { left--; return WorkPlace.Floor; }
                if(Target!=WorkPlace.Floor && !Face(final,dt)) return WorkPlace.Floor;
                var arrived=Target;
                Stop();
                return arrived;
            }
            float heading=BakerPath.Heading(dx,dz);
            Face(heading,dt);
            if (Math.Abs(BakerPath.Delta(Yaw,heading))>24)
            {
                speed=0;
                return WorkPlace.Floor;
            }
            speed=Math.Min(Pace,Math.Min(speed+11f*dt,(float)Math.Sqrt(2*Brake*span)));
            float step=Math.Min(span, speed*dt);
            X=step>=span ? end.x : X+dx*step/span;
            Z=step>=span ? end.z : Z+dz*step/span;
            Travel+=step;
            return WorkPlace.Floor;
        }
    }
}
