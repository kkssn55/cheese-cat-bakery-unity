using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed class CounterScene
    {
        readonly BakehouseView view;
        readonly Transform tray, pin, dough, heart;
        readonly Transform[] pastries, sparks;
        // Issue #14: the breads that can be bought, in the order of OvenDay.Investments. They have no
        // 3D model yet, so their reviewed pictures stand on the tray.
        readonly Transform[] flats;
        readonly Vector2[] flatSizes;
        // The room a 3D pastry takes on the tray, in baker-scale units: width and height.
        const float FlatWidth = .31f, FlatHeight = .23f;
        readonly Transform[] embers = new Transform[8];
        const float Scale = BakehouseView.HeightScale;
        // A guest waits at the counter and walks out to the door, bending round the line (WaitingLine.Leave).
        public const float WaitX = WaitingLine.CounterX, WaitZ = WaitingLine.CounterZ,
            DoorX = WaitingLine.DoorX, DoorZ = WaitingLine.DoorZ;
        static readonly Vector3 Pass = BakehouseView.World(2.05f,.54f,.695f);
        int visitor = -1, headVersion = -1;
        // How far the guest at the counter is from the door, 0 to 1, and how far they have walked.
        float entry, walked;
        Vector3 trod;
        // Issue #14: the second and third guests stand in line beside the counter.
        public readonly WaitingLine Line = new WaitingLine();
        OvenDay lineDay;
        int lineDayNo, lineRound, lineArrivals, lineWaiting = -1, lineGuest;
        // The figure of each guest in line. They keep it from the door to the counter, so ears and hats
        // swing on without a break when the place changes.
        readonly WaitingLine.Walker[,] figures;
        // The model drawn for a guest in line this frame, or null.
        public Transform DrawnFor(WaitingLine.Walker w) =>
            Find(w,out int look,out int copy) && view.Waiter(look,copy).gameObject.activeSelf ? view.Waiter(look,copy) : null;
        public BakehouseView.VisitorRig RigFor(WaitingLine.Walker w) => Find(w,out int look,out int copy) ? view.WaiterRig(look,copy) : null;
        // A fresh tray turns every head for a second.
        float smelled = 9;
        bool golden;
        public bool Looking => smelled < 1;
        float Glance => Mathf.Clamp01(smelled*6)*Mathf.Clamp01((1-smelled)*4);

        // Less motion, as in the shop: guests still walk and breathe, but nobody hops or fidgets, and
        // ears, hats and bags stay as they were modelled.
        public bool Calm
        {
            get => view.Still;
            set
            {
                view.Still = value;
                foreach (CustomerKind kind in System.Enum.GetValues(typeof(CustomerKind)))
                {
                    int look = SellingFloor.Look(kind);
                    if (look >= view.Looks) continue;
                    var habit = value ? (CustomerKind?)null : kind;
                    view.GuestRig(look).Habit = habit;
                    for (int k = 0; k < BakehouseView.WaiterCopies; k++) view.WaiterRig(look,k).Habit = habit;
                }
            }
        }

        public CounterScene(BakehouseView view, Sprite[] loaves = null)
        {
            this.view = view;
            figures = new WaitingLine.Walker[view.Looks,BakehouseView.WaiterCopies];
            Calm = false;
            int bought = loaves != null ? loaves.Length : 0;
            flats = new Transform[bought];
            flatSizes = new Vector2[bought];
            for (int i = 0; i < bought; i++)
            {
                flats[i] = view.Flat(loaves[i],"Picture " + OvenDay.Investments[i].Id);
                flatSizes[i] = loaves[i].bounds.size;
            }
            tray = view.Item("Tray");
            pin = view.Item("Pin");
            dough = view.Item("Dough");
            heart = view.Item("Heart");
            pastries = new[] { view.Item("MilkRoll"), view.Item("Crescent"), view.Item("BerryTart") };
            sparks = new Transform[6];
            for (int i = 0; i < sparks.Length; i++) sparks[i] = view.Item(i % 2 == 0 ? "Twinkle" : "Grain");
            for (int i = 0; i < embers.Length; i++) embers[i] = view.Item("Ember");
            Hide();
        }

        public void Hide()
        {
            visitor = -1;
            smelled = 9;
            golden = false;
            view.Guest(-1);
            Line.Clear();
            lineDay = null;
            HideLine();
            foreach (var t in pastries) t.gameObject.SetActive(false);
            foreach (var t in flats) t.gameObject.SetActive(false);
            foreach (var t in sparks) t.gameObject.SetActive(false);
            foreach (var t in embers) t.gameObject.SetActive(false);
            heart.gameObject.SetActive(false);
            tray.gameObject.SetActive(false);
            pin.gameObject.SetActive(false);
            dough.gameObject.SetActive(false);
        }

        static void Show(Transform t, Vector3 pos, Quaternion rotation, float scale)
        {
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            t.SetPositionAndRotation(pos,rotation);
            t.localScale = Vector3.one * scale;
        }

        static float Ease(float t) => Mathf.SmoothStep(0,1,t);

        bool Find(WaitingLine.Walker w, out int look, out int copy)
        {
            look = w.Look % view.Looks;
            for (copy = 0; copy < BakehouseView.WaiterCopies; copy++)
                if (figures[look,copy] == w) return true;
            return false;
        }

        void Free(int look, int copy)
        {
            figures[look,copy] = null;
            view.Waiter(look,copy).gameObject.SetActive(false);
        }

        void HideLine()
        {
            for (int look = 0; look < view.Looks; look++)
            for (int k = 0; k < BakehouseView.WaiterCopies; k++) Free(look,k);
            view.Queued = false;
        }

        // The queue is read from a snapshot only when it can have changed: a guest arrived or left, or a
        // new round, day or save began.
        void Follow(OvenDay d, BakerPath path)
        {
            bool open = d.Present;
            int waiting = open ? d.Waiting : 0;
            if (d == lineDay && d.Day == lineDayNo && d.Round == lineRound && d.Arrivals == lineArrivals &&
                waiting == lineWaiting && d.Guest == lineGuest) return;
            lineDay = d;
            lineDayNo = d.Day;
            lineRound = d.Round;
            lineArrivals = d.Arrivals;
            lineWaiting = waiting;
            lineGuest = d.Guest;
            if (waiting == 0) Line.Clear();
            else Line.Sync(d.Snapshot(path).queue);
        }

        // Heads look up in the shop, which is seen from above. Here the camera is almost level with them.
        const float Level = 6;
        // Everybody breathes in their own time and keeps it on the way from the line to the counter.
        static float Breath(float clock, int look) => clock + look*.71f;

        // Clockwise turn from where a guest looks to a point in the room.
        static float Toward(Transform guest, Vector3 point)
        {
            var way = point - guest.position;
            way.y = 0;
            return Vector3.SignedAngle(guest.forward,way,Vector3.up);
        }
        static readonly Vector3 Fire = BakehouseView.World(BakerPath.HearthX,.717f,-1.06f);

        // Paws reach the floor where the body has gone on by, so they stay where they are planted.
        static float Steps(BakehouseView.VisitorRig rig, float distance) =>
            distance / (12*BakehouseView.VisitorRig.StepLength*rig.Height);

        void DrawLine(OvenDay d, float clock)
        {
            for (int look = 0; look < view.Looks; look++)
            for (int k = 0; k < BakehouseView.WaiterCopies; k++)
            {
                var gone = figures[look,k];
                if (gone == null || Has(gone)) continue;
                // Whoever has reached the counter stays there in the same figure.
                if (gone.Place == 0 && !Line.HeadWalking && !Line.HeadFromDoor && d.Guest == gone.Look)
                {
                    walked = gone.Distance;
                    view.StepUp(look,k);
                }
                Free(look,k);
            }
            bool queued = false;
            foreach (var w in Line.Walkers)
            {
                if (!Find(w,out int look,out int copy))
                {
                    for (copy = 0; copy < BakehouseView.WaiterCopies && figures[look,copy] != null;) copy++;
                    if (copy == BakehouseView.WaiterCopies) continue;
                    figures[look,copy] = w;
                    view.Waiter(look,copy).gameObject.SetActive(true);
                }
                var t = view.Waiter(look,copy);
                t.SetPositionAndRotation(BakehouseView.World(w.X,0,w.Z),Quaternion.Euler(0,-w.Yaw,0));
                var rig = view.WaiterRig(look,copy);
                float glance = w.Stride > 0 ? 0 : Glance;
                rig.Draw(Breath(clock,look),Steps(rig,w.Distance),Mathf.Max(w.Attention,glance),w.Stride,0,0,
                    Level,Toward(t,Fire),glance);
                queued |= w.Place > 0;
            }
            view.Queued = queued;
        }

        bool Has(WaitingLine.Walker w)
        {
            foreach (var one in Line.Walkers) if (one == w) return true;
            return false;
        }

        void Visitor(OvenDay d, float clock, float dt)
        {
            // A guest promoted from the line is drawn by the line until they reach the counter.
            if (d.Guest < 0 || Line.HeadWalking)
            {
                if (view.Visitor) view.Guest(-1);
                visitor = -1;
                return;
            }
            bool fresh = visitor != d.Guest || headVersion != Line.HeadVersion;
            if (fresh)
            {
                visitor = d.Guest;
                view.Guest(visitor);
                entry = d.Phase == Service.Order && Line.HeadFromDoor && headVersion != Line.HeadVersion ? 0 : 1;
                headVersion = Line.HeadVersion;
            }
            entry = Mathf.MoveTowards(entry,1,dt/WaitingLine.ArriveSeconds);
            bool cheer = d.Phase == Service.Thanks;
            float farewell = cheer ? (float)d.Elapsed/OvenDay.CheerMs : 0, since = cheer ? .001f*d.Elapsed : 0;
            var g = cheer ? WaitingLine.Depart(farewell) : WaitingLine.Arrive(entry);

            // The guest stands for a moment after taking the bread. That is where the mood goes.
            bool perfect = d.Grade == BakeGrade.Perfect, pleased = !perfect && d.Grade != BakeGrade.Raw;
            bool restless = d.Phase == Service.Order && entry >= 1 && d.Patience > 0 && d.Patience < RestlessMs && !Calm;
            float hop = 0, joy = 0, nod = 0, mood = restless ? -.6f : 0;
            if (cheer)
            {
                if (perfect && !Calm && since < .44f) hop = .094f*Mathf.Abs(Mathf.Sin(Mathf.PI*since/.22f));
                if (perfect || pleased) joy = Mathf.Max(0,Mathf.Sin(since*15.5f))*g.Attention;
                if (!perfect) nod = (pleased ? 12 : 8)*Mathf.Sin(Mathf.PI*Mathf.Clamp01(since/(pleased ? .3f : .42f)));
                mood = perfect ? 1 : pleased ? .5f : 0;
            }
            // Eyes on the tray while the baker hands it over.
            bool give = d.Phase == Service.Serving;
            float glance = give ? Ease(d.Elapsed*.004f) : cheer ? 1-Ease(since*5) : g.Stride > 0 ? 0 : Glance;

            var guest = view.Visitor;
            var at = BakehouseView.World(g.X,0,g.Z);
            if (!fresh) walked += Vector3.Distance(trod,at);
            trod = at;
            guest.SetPositionAndRotation(at + Vector3.up*hop,Quaternion.Euler(0,-g.Yaw,0));
            var rig = view.GuestRig(visitor);
            rig.Draw(Breath(clock,visitor),restless ? clock*.28f : Steps(rig,walked),Mathf.Max(g.Attention,glance),
                restless ? .2f : g.Stride,joy,cheer ? Ease(since*6) : 0,Level+nod,Toward(guest,give || cheer ? Pass : Fire),glance,mood);
        }
        // From here on a guest shuffles from paw to paw.
        const int RestlessMs = 8000;

        // A guest as they stand at the counter between two rounds, for a check of the view. Hide them
        // with view.Guest(-1).
        public Transform Stand(int look, float clock)
        {
            view.Guest(look);
            var at = WaitingLine.Arrive(1);
            view.Visitor.SetPositionAndRotation(BakehouseView.World(at.X,0,at.Z),Quaternion.Euler(0,-at.Yaw,0));
            view.GuestRig(look).Draw(Breath(clock,look),0,at.Attention,0,0,0,Level);
            return view.Visitor;
        }

        // Index of a bought bread's picture, or -1.
        int Flat(Bread bread)
        {
            for (int i = 0; i < flats.Length && i < OvenDay.Investments.Count; i++)
                if (OvenDay.Investments[i].Id == bread) return i;
            return -1;
        }

        // The picture drawn for a bought bread this frame, or null.
        public Transform PictureFor(Bread bread)
        {
            int i = Flat(bread);
            return i >= 0 && flats[i].gameObject.activeSelf ? flats[i] : null;
        }

        public void Draw(OvenDay d, BakerPath path, float clock, float dt)
        {
            Follow(d,path);
            Line.Advance(dt);
            bool done = d.CanTake && d.Heat == BakeGrade.Perfect;
            smelled = done && !golden ? 0 : smelled + dt;
            golden = done;
            DrawLine(d,clock);
            Visitor(d,clock,dt);
            float elapsed = .001f*d.Elapsed;
            bool knead = d.Phase == Service.Kneading, give = d.Phase == Service.Serving;
            bool cheer = d.Phase == Service.Thanks;
            bool heat = d.Phase == Service.Baking, ready = done;
            var actor = view.Baker;
            string action = knead ? "Knead" : give ? "Serve" : cheer ? "Cheer" :
                path.Moving ? d.Carrying ? "CarryWalk" : "Walk" : d.Carrying ? "Carry" : "Idle";
            if (cheer)
                actor.rotation = Quaternion.Euler(0,Mathf.Lerp(-90,-14,Ease(elapsed*3.3f)),0);
            view.Pose.Play(action, d.Busy ? elapsed : path.Moving ? path.StepTime : clock, dt);
            view.Illuminate(clock,heat);
            var center = view.Pose.Paws + Scale * (.014f*Vector3.up + .067f*actor.forward);
            var orientation = actor.rotation;
            if (give)
            {
                float reach = Ease((elapsed-.51f)/.31f);
                center = Vector3.Lerp(center,Pass,reach);
                orientation = Quaternion.Slerp(orientation,Quaternion.identity,reach);
            }
            if (cheer && view.Visitor)
            {
                center = Vector3.Lerp(Pass, view.Visitor.position + view.Visitor.forward*.35f + Vector3.up*.51f, Ease(elapsed*3));
                orientation = Quaternion.identity;
            }
            if (heat || ready)
            {
                center = BakehouseView.World(BakerPath.HearthX,.717f,BakerPath.TrayZ);
                orientation = Quaternion.identity;
            }
            bool serving = d.Carrying || heat || ready || give || cheer;
            if (serving) Show(tray,center,orientation,Scale);
            else tray.gameObject.SetActive(false);

            var board = BakehouseView.World(-1.761f,.218f,BakerPath.BoardZ);
            var roller = center + Scale * (-.026f * Vector3.up + .04f * actor.forward);
            if (d.Phase == Service.Order || knead)
            {
                Show(dough,board,Quaternion.Euler(0,90,0),Scale);
                if (knead)
                {
                    Show(pin,roller,orientation,.963f*Scale);
                    float press = Mathf.InverseLerp(.51f,.326f,roller.y);
                    dough.localScale = Scale * new Vector3(1+.16f*press,.90f-.62f*press,1);
                }
                else Show(pin,BakehouseView.World(-1.70f,.284f,.028f),Quaternion.Euler(0,16,0),.88f);
            }
            else
            {
                pin.gameObject.SetActive(false);
                if (d.Phase == Service.Dough) Show(dough,center + Vector3.up * .078f,orientation,Scale);
                else dough.gameObject.SetActive(false);
            }
            var bread = d.Ticket.Id;
            int kind = bread == Bread.Cheese ? 0 : bread == Bread.Croissant ? 1 : bread == Bread.Cake ? 2 : -1;
            bool plated = serving && d.Phase != Service.Dough;
            float rise = heat ? Mathf.Lerp(.42f,1, (float)d.Elapsed / d.BakeMs) : 1;
            for (int i = 0; i < pastries.Length; i++)
            {
                if (i == kind && plated) Show(pastries[i],center + Vector3.up * .059f,orientation,Scale*rise);
                else pastries[i].gameObject.SetActive(false);
            }
            // A bought bread: its picture stands on the tray and faces the camera.
            int flat = kind < 0 ? Flat(bread) : -1;
            for (int i = 0; i < flats.Length; i++)
            {
                if (i == flat && plated)
                {
                    var lens = view.Camera.transform;
                    float fit = Scale * rise * Mathf.Min(FlatWidth/flatSizes[i].x, FlatHeight/flatSizes[i].y);
                    // Its lower edge rests just inside the tray's rim.
                    var foot = center + Vector3.up * .059f;
                    Show(flats[i],foot + lens.up * (flatSizes[i].y * fit * .43f),lens.rotation,fit);
                }
                else flats[i].gameObject.SetActive(false);
            }

            if (cheer && view.Visitor) Show(heart,view.Visitor.position + Vector3.up*(1.45f+elapsed*.26f), Quaternion.identity,
                Mathf.Lerp(2.6f,0,Ease(elapsed/1.48f)));
            else heart.gameObject.SetActive(false);
            for (int i = 0; i < sparks.Length; i++)
            {
                if (!cheer && !ready && !knead) { sparks[i].gameObject.SetActive(false); continue; }
                float u = Mathf.Repeat(clock * (knead ? 2.3f : 1.4f) + i*.227f, 1);
                float angle = i*2.4f;
                Vector3 origin = knead ? board : cheer ? actor.position + Vector3.up*1.28f : center;
                Vector3 jump = new Vector3(.76f*Mathf.Cos(angle), 1.31f, .51f*Mathf.Sin(angle));
                Vector3 offset = jump * (.14f+u) - Vector3.up * u*u*.55f;
                Show(sparks[i],origin + offset * (knead ? .41f : 1),Quaternion.Euler(0,0,90*u),
                    Mathf.Sin(Mathf.PI*u) * (knead && i%2==0 ? .27f : 1));
            }
            for (int i = 0; i < embers.Length; i++)
            {
                float u = Mathf.Repeat(i*.619f + clock * (heat ? .94f : .54f),1);
                float x = BakerPath.HearthX + .4f*Mathf.Sin(i*7.8f+u*.83f) * (1-.38f*u);
                Show(embers[i],BakehouseView.World(x,.862f+u*.786f,-1.059f),
                    Quaternion.identity,Mathf.Sin(u*Mathf.PI)*(heat ? 1.14f : .7f));
            }
        }
    }
}
