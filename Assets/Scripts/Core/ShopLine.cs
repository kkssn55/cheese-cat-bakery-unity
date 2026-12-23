using System;

namespace CheeseCat
{
    // Where the guest at the counter and the ones waiting behind stand and walk, in the layout
    // coordinates of ShopFloor. Who is due and who is served comes from the shop: this only
    // follows it. A guest walks from the door to the line and from the line to the counter, or back
    // out when the wait was too long.
    public sealed class ShopLine
    {
        public const float TillX=3.45f, TillZ=.99f, TillYaw=62, DoorX=WaitingLine.DoorX, DoorZ=WaitingLine.DoorZ;
        public const float Pace=2.1f, TurnRate=540, Round=1.05f;
        // Clear of the served guest's way out, the topiary, the edge of the screen and the ticket.
        public static readonly float[] PlaceX={ 4.25f,4.45f }, PlaceZ={ 1.85f,.26f }, PlaceYaw={ 58,66 };
        // The way out of the front place, round the guest at the counter. Whoever stands behind takes
        // half a step back and lets them by.
        public static readonly float[] OutX={ 4.20f,4.14f,3.97f,3.86f,DoorX }, OutZ={ 1f,.70f,.44f,-.20f,DoorZ };
        public const float AsideX=4.62f, AsideZ=-.16f, OutPace=2.4f;
        // Up to here somebody who leaves can still wait for the counter. OutTime is enough for the rest.
        const float PointOfNoReturn=1.35f, Passed=-.55f;
        const int OutTime=2600;
        const int Settled=2600;
        const float DoorTrip=3.55f, Lead=.10f, FromDoor=8, ToDoor=188;

        public sealed class Guest
        {
            public int Visit { get; internal set; }=-1;
            public float X { get; internal set; }
            public float Z { get; internal set; }
            // Heading of the model: it looks along (-sin, cos) in layout coordinates.
            public float Yaw { get; internal set; }
            // Way walked, as a share of the way from the door to the counter, and the present pace.
            public float Walked { get; internal set; }
            public float Stride { get; internal set; }
            // How much of the attention is on the counter.
            public float Attention { get; internal set; }
            // From 0, just arrived, to 1, about to go home: the clock of the rules, without its jumps.
            public float Weary { get; internal set; }
            // Their bread is on the shelf.
            public float Hope { get; internal set; }
            internal bool passed, aside;
            internal void Put(float x,float z,float yaw)
            {
                X=x; Z=z; Yaw=yaw; Walked=Stride=0;
            }
        }

        readonly Guest[] line={ new Guest(),new Guest() };
        public Guest Counter { get; }=new Guest();
        public Guest At(int place) => line[place];
        // Whoever gave up and is on the way out. Nobody else comes in until they are gone.
        public Guest Away { get; }=new Guest();
        int leg;
        bool overtakes;
        BakeryBusiness shop;
        float startX=DoorX, startZ=DoorZ, startYaw=FromDoor, startAttention;
        bool queued;

        // still: people are shown in their places instead of walking up to them.
        public void Tick(BakeryBusiness s,float seconds,bool still)
        {
            bool restored=shop!=s;
            if (restored)
            {
                shop=s;
                foreach (var g in line) g.Visit=-1;
                Counter.Visit=Away.Visit=-1;
                queued=false;
            }
            bool leaving=s.Customer==BuyerStep.Leaving;
            int served=s.AtCounter;
            if (Counter.Visit!=served)
            {
                Counter.Visit=served;
                Counter.Weary=s.StoodWeary;
                queued=served>=0 && !leaving && line[0].Visit==served;
                if (queued)
                {
                    startX=line[0].X; startZ=line[0].Z; startYaw=line[0].Yaw; startAttention=line[0].Attention;
                    Counter.Weary=line[0].Weary;
                    MoveUp();
                }
                else { startX=DoorX; startZ=DoorZ; startYaw=FromDoor; }
            }
            Serve(s,leaving);
            GiveUp(s,still);
            if (Away.Visit>=0) Leave(s,seconds);
            for (int i=0;i<line.Length;i++)
            {
                var g=line[i];
                int due=ShopCheer.InLine(s,i);
                if (g.Visit!=due)
                {
                    g.Visit=-1;
                    g.aside=false;
                    if (due<0) continue;
                    // In a saved shop whoever came a while ago stands there already.
                    if (still ? Clear(i) : restored && s.Elapsed-BakeryBusiness.DoorTime(due)>Settled)
                    {
                        g.Put(PlaceX[i],PlaceZ[i],PlaceYaw[i]);
                        g.passed=true;
                    }
                    else if (!still && Free(leaving,i))
                    {
                        g.Put(DoorX,DoorZ,FromDoor);
                        g.passed=false;
                    }
                    else continue;
                    g.Visit=due;
                    g.Weary=restored || still ? s.Weariness(i) : 0;
                    g.Hope=0;
                }
                g.Attention=.45f;
                g.Weary=Toward(g.Weary,s.Weariness(i),seconds*.8f);
                g.Hope=Toward(g.Hope,s.SeesOrder(due) ? 1 : 0,seconds*2.5f);
                Walk(g,i,seconds);
            }
        }

        static float Toward(float value,float goal,float most) => value+Math.Max(-most,Math.Min(most,goal-value));

        void MoveUp()
        {
            var free=line[0];
            line[0]=line[1];
            line[1]=free;
            free.Visit=-1;
        }

        // The rules have already closed the gap. Here one figure walks out and the other moves up.
        void GiveUp(BakeryBusiness s,bool still)
        {
            for (int i=0;i<line.Length;i++)
            {
                var g=line[i];
                if (g.Visit<0 || s.Hours!=ShopHours.Open || !s.Gone(g.Visit)) continue;
                if (!still)
                {
                    Away.Visit=g.Visit;
                    Away.X=g.X; Away.Z=g.Z; Away.Yaw=g.Yaw; Away.Walked=g.Walked; Away.Stride=0;
                    Away.Attention=g.Attention;
                    Away.Weary=1;
                    overtakes=i==0;
                    leg=overtakes ? 0 : OutX.Length-1;
                }
                g.Visit=-1;
                if (i==0) MoveUp();
                return;
            }
            if (still || s.Hours!=ShopHours.Open) Away.Visit=-1;
        }

        bool GivesWay => Away.Visit>=0 && overtakes && Away.Z>Passed;
        // The guest at the counter stands still long enough for somebody to get past.
        bool WayOut(BakeryBusiness s)
        {
            if (s.Customer!=BuyerStep.Looking && s.Customer!=BuyerStep.Waiting &&
                (s.Customer!=BuyerStep.None || s.Completed<s.Guests && s.UntilNextGuest<OutTime)) return false;
            foreach (var g in line)
                if (g.Visit>=0 && (g.Stride>0 || overtakes && !g.aside)) return false;
            return true;
        }
        void Leave(BakeryBusiness s,float seconds)
        {
            var g=Away;
            g.Attention=Toward(g.Attention,0,seconds*3);
            if (leg==0 && g.Z>PointOfNoReturn || g.Stride==0 && !overtakes)
                if (!WayOut(s)) { g.Stride=0; return; }
            float left=OutPace*seconds;
            while (g.Visit>=0)
            {
                float dx=OutX[leg]-g.X, dz=OutZ[leg]-g.Z, far=(float)Math.Sqrt(dx*dx+dz*dz);
                float way=Heading(dx,dz), limit=TurnRate*seconds;
                g.Yaw+=Math.Min(limit,Math.Max(-limit,Turned(g.Yaw,way)));
                g.Stride=.25f;
                if (Math.Abs(Turned(g.Yaw,way))>30) return;
                float step=Math.Min(far,left);
                if (far>0) { g.X+=dx/far*step; g.Z+=dz/far*step; }
                g.Walked+=step/DoorTrip;
                g.Stride=1;
                left-=step;
                if (step<far) return;
                if (++leg==OutX.Length) g.Visit=-1;
            }
        }

        static float Ease(float t) { t=Math.Min(1,Math.Max(0,t)); return t*t*(3-2*t); }
        static float Mix(float a,float b,float t) => a+(b-a)*t;
        static float Turned(float a,float b) => (float)Math.IEEERemainder(b-a,360);
        static float Heading(float dx,float dz) => (float)(Math.Atan2(-dx,dz)*180/Math.PI);

        // The pace along a way from 0 to 1. Exactly 0 at both ends: somebody who has arrived stands,
        // and only who stands looks round and shows a habit.
        static float Gait(float way) => way<=0 || way>=1 ? 0 : Math.Min(1,(float)Math.Sin(Math.PI*way)*2.7f);

        // The visit clock drives the guest at the counter, so a saved visit resumes on the spot.
        void Serve(BakeryBusiness s,bool leaving)
        {
            var g=Counter;
            if (g.Visit<0) return;
            if (leaving)
            {
                float t=1+(float)s.VisitTime/BakeryBusiness.Exit, out_=Ease((t-.235f)/.765f);
                g.X=Mix(TillX,DoorX,out_);
                g.Z=Mix(TillZ,DoorZ,out_);
                g.Yaw=Mix(TillYaw,ToDoor,Ease((t-.045f)/.185f));
                g.Attention=1-Ease(t/.2f);
                g.Stride=Gait(out_);
                g.Walked=out_;
                return;
            }
            float entering=Math.Min(1,(float)s.VisitTime/BakeryBusiness.Arrival);
            float dx=TillX-startX, dz=TillZ-startZ, trip=(float)Math.Sqrt(dx*dx+dz*dz), way=Heading(dx,dz);
            float lead=queued ? Lead : 0;
            float span=Mix(.46f,.90f,Math.Min(1,Math.Max(0,(trip-1)/2.4f)));
            float walked=Ease((entering-lead)/(span-lead));
            g.X=Mix(startX,TillX,walked);
            g.Z=Mix(startZ,TillZ,walked);
            g.Yaw=entering<lead ? startYaw+Turned(startYaw,way)*Ease(entering/(lead*.92f)) :
                way+Turned(way,TillYaw)*Ease((entering-span+.02f)/.12f);
            // Whoever was in line already looked at the counter and lets go of it while turning.
            g.Attention=Math.Max(Ease((entering-span+.03f)/.13f),queued ? startAttention*(1-Ease(entering/lead)) : 0);
            g.Stride=Gait(walked);
            g.Walked=walked*trip/DoorTrip;
        }

        // One at a time through the door, in order, and never against someone on the way out.
        bool Free(bool leaving,int place)
        {
            if (leaving || Away.Visit>=0 || Counter.Visit>=0 && Near(Counter,DoorX,DoorZ)) return false;
            if (place>0 && line[0].Visit<0 && ShopCheer.InLine(shop,0)>=0) return false;
            foreach (var g in line) if (g.Visit>=0 && Near(g,DoorX,DoorZ)) return false;
            return true;
        }
        // Nobody is shown in a place that somebody else is still walking out of.
        bool Clear(int place) => (Counter.Visit<0 || !Near(Counter,PlaceX[place],PlaceZ[place])) &&
            (line[1-place].Visit<0 || !Near(line[1-place],PlaceX[place],PlaceZ[place]));
        static bool Near(Guest g,float x,float z,float room=Round) => (g.X-x)*(g.X-x)+(g.Z-z)*(g.Z-z)<room*room;

        // Turn first, then step, so nobody slides sideways. The front place is reached past the
        // other one, well behind the guest at the counter.
        void Walk(Guest g,int place,float seconds)
        {
            int goal=place;
            bool aside=place==0 && GivesWay;
            // Back from there to the way everybody walks.
            if (!aside && g.aside) g.aside=g.passed=false;
            if (place==0 && !g.passed)
            {
                goal=1;
                if (Math.Abs(PlaceX[1]-g.X)+Math.Abs(PlaceZ[1]-g.Z)<.02f) { g.passed=true; goal=0; }
            }
            aside&=g.passed;
            float dx=(aside ? AsideX : PlaceX[goal])-g.X, dz=(aside ? AsideZ : PlaceZ[goal])-g.Z, far=(float)Math.Sqrt(dx*dx+dz*dz);
            float limit=TurnRate*seconds;
            if (far<.001f)
            {
                g.passed=true;
                g.aside=aside;
                g.Yaw+=Math.Min(limit,Math.Max(-limit,Turned(g.Yaw,PlaceYaw[place])));
                g.Stride=0;
                return;
            }
            float way=Heading(dx,dz);
            g.Yaw+=Math.Min(limit,Math.Max(-limit,Turned(g.Yaw,way)));
            g.Stride=.25f;
            if (Math.Abs(Turned(g.Yaw,way))>30) return;
            float step=Math.Min(far,Pace*seconds);
            // Let whoever is ahead pass first.
            bool Ahead(Guest other) => other.Visit>=0 && (other.X-g.X)*dx+(other.Z-g.Z)*dz>0 &&
                Near(other,g.X+dx/far*step,g.Z+dz/far*step,.86f);
            if (Ahead(Counter) || Ahead(line[1-place])) { g.Stride=0; return; }
            g.X+=dx/far*step;
            g.Z+=dz/far*step;
            g.Walked+=step/DoorTrip;
            g.Stride=Math.Min(1,.35f+far*1.6f);
        }
    }
}
