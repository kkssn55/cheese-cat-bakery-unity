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
        float entry;
        // Issue #14: the second and third guests stand in line beside the counter.
        public readonly WaitingLine Line = new WaitingLine();
        OvenDay lineDay;
        int lineDayNo, lineRound, lineArrivals, lineWaiting = -1, lineGuest;
        readonly int[] used = new int[8];
        readonly System.Collections.Generic.Dictionary<WaitingLine.Walker,Transform> drawn =
            new System.Collections.Generic.Dictionary<WaitingLine.Walker,Transform>();
        // The model drawn for a guest in line this frame, or null.
        public Transform DrawnFor(WaitingLine.Walker w) => drawn.TryGetValue(w,out var t) ? t : null;

        public CounterScene(BakehouseView view, Sprite[] loaves = null)
        {
            this.view = view;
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

        void HideLine()
        {
            drawn.Clear();
            for (int look = 0; look < view.Looks; look++)
            for (int k = 0; k < BakehouseView.WaiterCopies; k++)
                view.Waiter(look,k).gameObject.SetActive(false);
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

        void DrawLine(float clock)
        {
            System.Array.Clear(used,0,used.Length);
            drawn.Clear();
            bool queued = false;
            foreach (var w in Line.Walkers)
            {
                int look = w.Look % view.Looks, copy = used[look]++;
                if (copy >= BakehouseView.WaiterCopies) continue;
                var t = view.Waiter(look,copy);
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                drawn[w] = t;
                float gait = w.Distance * 8.7f, walk = w.Moving ? 1 : 0;
                t.position = BakehouseView.World(w.X,0,w.Z) + Vector3.up * (walk * Mathf.Abs(Mathf.Sin(gait)) * .064f);
                // The same small sway as the guest at the counter, so a still line does not look frozen.
                float phase = look * 1.7f + copy;
                t.rotation = Quaternion.Euler(Mathf.Sin(clock*3+phase)*2, -w.Yaw,
                    Mathf.Sin(clock*2.45f+phase)*1.8f + 5*walk*Mathf.Sin(gait));
                queued |= w.Place > 0;
            }
            for (int look = 0; look < view.Looks; look++)
            for (int k = used[look]; k < BakehouseView.WaiterCopies; k++)
            {
                var t = view.Waiter(look,k);
                if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
            }
            view.Queued = queued;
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
            if (visitor != d.Guest || headVersion != Line.HeadVersion)
            {
                visitor = d.Guest;
                view.Guest(visitor);
                entry = d.Phase == Service.Order && Line.HeadFromDoor && headVersion != Line.HeadVersion ? 0 : 1;
                headVersion = Line.HeadVersion;
            }
            entry = Mathf.MoveTowards(entry,1,dt/1.36f);
            float farewell = d.Phase == Service.Thanks ? (float)d.Elapsed/OvenDay.CheerMs : 0;
            float progress = farewell > .24f ? Ease((farewell-.24f)/.76f) : 1-Ease(entry);
            float walk = Mathf.Clamp01(Mathf.Sin(progress * Mathf.PI) * 3);
            float gait = progress * 27;
            float bounce = Mathf.Max(0, Mathf.Sin(farewell*Mathf.PI*4)) * .12f;
            // Round the back of the line rather than straight through the guest in place 2.
            WaitingLine.Leave(progress,out float x,out float z);
            view.Visitor.position = BakehouseView.World(x,0,z)
                + Vector3.up * (walk * Mathf.Abs(Mathf.Sin(gait))*.064f + bounce);
            float turn = farewell > .24f ? Mathf.Lerp(54,195,Ease((farewell-.24f)*6)) :
                Mathf.Lerp(54,12,walk);
            view.Visitor.rotation = Quaternion.Euler(Mathf.Sin(clock*3)*2,turn,
                Mathf.Sin(clock*2.45f)*1.8f + 5*walk*Mathf.Sin(gait));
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
            DrawLine(clock);
            Visitor(d,clock,dt);
            float elapsed = .001f*d.Elapsed;
            bool knead = d.Phase == Service.Kneading, give = d.Phase == Service.Serving;
            bool cheer = d.Phase == Service.Thanks;
            bool heat = d.Phase == Service.Baking, ready = d.CanTake && d.Heat == BakeGrade.Perfect;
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

            if (cheer && view.Visitor) Show(heart,view.Visitor.position + Vector3.up*(1.55f+elapsed*.26f), Quaternion.identity,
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
