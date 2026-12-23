using System;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // What the shop answers when a tray turns golden, bread reaches the shelf or a guest pays.
    // It reads the shop and changes nothing in it. Every clock here is the shop's own, so it
    // rests while a page is open. With less motion the colours, stars, notes and words stay.
    sealed partial class SellingFloor
    {
        public Action<float,float> Chime = (pitch,volume) => { };
        bool calm;
        public bool Calm
        {
            get => calm;
            set
            {
                calm = value;
                room.Still = value;
                foreach (CustomerKind kind in Enum.GetValues(typeof(CustomerKind)))
                    room.GuestRig(Look(kind)).Habit = value ? (CustomerKind?)null : kind;
            }
        }

        const float CarriedTray = 1.45f, Pulled = .13f;
        static readonly float[] LandingNotes = { 1.12f, 1.26f, 1.5f };
        // The last beats before a tray is ready. The bell itself is the third.
        static readonly int[] Beats = { 1200, 600 };
        readonly GoldenStreak streak = new GoldenStreak();
        public int GoldenRow => streak.Row;
        // A tap in golden time has just been answered. Long enough to read, also where the tray is
        // in the paws at once.
        public bool Praise => praised<.8f;
        // A hidden recipe that has just been found. Shown for a moment above the board.
        public Bread Found { get; private set; }

        readonly Transform[] glints = new Transform[10], sparks = new Transform[12], coins = new Transform[5];
        readonly int[] glow = new int[BakeryMenu.Slots];
        readonly Vector3[] sparkFrom = new Vector3[12], sparkWay = new Vector3[12];
        readonly float[] sparkAge = new float[12];
        readonly int[] left = new int[2];
        readonly (float wait,float pitch,float volume)[] rings = new (float,float,float)[8];
        readonly bool[] known = new bool[BakeryMenu.Slots];
        BakeryBusiness watched;
        Transform medal, discovery;
        int spark, coinCount;
        float clock, praised = 9, picked = 9, proud = 9, foundFor = 9, coinAge = 9, lookUp = 9;
        Vector3 coinFrom;

        void PrepareJoy()
        {
            for (int i=0;i<glints.Length;i++) glints[i]=Hidden("Twinkle");
            for (int i=0;i<sparks.Length;i++) { sparks[i]=Hidden("Twinkle"); sparkAge[i]=9; }
            for (int i=0;i<coins.Length;i++)
            {
                coins[i]=room.Flat(art.coin,"Coin");
                coins[i].gameObject.SetActive(false);
            }
            // From above the modelled disc read as a plain ball. The star with its bow is known at a glance.
            medal=room.Flat(art.Tool("levelup"),"Medal");
            medal.gameObject.SetActive(false);
            discovery=room.Flat(art.MenuPicture(Bread.Pudding),"New recipe");
            discovery.gameObject.SetActive(false);
        }

        Transform Hidden(string name)
        {
            var item=room.Item(name);
            item.gameObject.SetActive(false);
            return item;
        }

        void Later(float wait,float pitch,float volume)
        {
            for (int i=0;i<rings.Length;i++)
                if (rings[i].volume<=0) { rings[i]=(wait,pitch,volume); return; }
        }

        void Burst(Vector3 centre,int count)
        {
            if (Calm) return;
            for (int i=0;i<count;i++)
            {
                float turn=(i+.5f)*2*Mathf.PI/count;
                sparkFrom[spark]=centre;
                sparkWay[spark]=new Vector3(Mathf.Cos(turn)*.46f,.30f+.16f*Mathf.Sin(turn*2),.10f+.16f*Mathf.Sin(turn));
                sparkAge[spark]=0;
                spark=(spark+1)%sparks.Length;
            }
        }

        // Heads start to turn from where they are now, also when they are already on the way.
        void LookUp() => lookUp=Glance/6;

        // Compare the shop with the last tick. A shop that has just been opened or restored is
        // taken as it is, without replaying what happened before.
        void Feel(ShopRun run,float dt)
        {
            var s=run.Store;
            if (watched!=s)
            {
                watched=s;
                streak.Begin(s.Day);
                for (int i=0;i<left.Length;i++) left[i]=s.Oven(i).left;
                for (int i=1;i<known.Length;i++) known[i]=s.Known((Bread)i);
                praised=picked=proud=foundFor=coinAge=lookUp=9;
                paid=-1;
                Found=Bread.None;
            }
            streak.Follow(s.Day);
            Vector3? alert=null;
            for (int i=0;i<left.Length;i++)
            {
                var pan=s.Oven(i);
                int before=left[i];
                left[i]=pan.left;
                if (pan.Empty) continue;
                if (pan.Golden || pan.left<=Beats[0]) alert=room.Mouth(i);
                if (before<=pan.left) continue;
                foreach (int beat in Beats)
                    if (before>beat && pan.left<=beat && !pan.Ready) Chime(.75f,.10f);
                if (pan.Ready) Chime(1.54f,.28f);
            }
            pose.Alert=alert;

            praised+=dt;
            if (run.GoldenTap>=0)
            {
                praised=0;
                float note=streak.Next(s.Day);
                Chime(note,.24f);
                Later(.09f,note*1.5f,.20f);
                Burst(room.Mouth(run.GoldenTap)+Vector3.up*.45f,6);
                LookUp();
            }
            picked+=dt;
            proud+=dt;
            lookUp+=dt;
            if (run.Reached==WorkPlace.Oven && s.Step==BakeStep.OnTray)
            {
                streak.Take(s.TrayGolden,s.Day);
                picked=0;
            }
            if (run.Reached==WorkPlace.Display && s.OnDisplay>0)
            {
                LookUp();
                if (streak.Row>0 && !Calm) pose.Act("Cheer",1.65f);
                if (streak.Row>=3) proud=0;
            }
            foundFor+=dt;
            if (foundFor>2.4f) Found=Bread.None;
            for (int i=1;i<known.Length;i++)
            {
                bool now=s.Known((Bread)i);
                if (now && !known[i] && BakeryMenu.Get((Bread)i).Hidden)
                {
                    Found=(Bread)i;
                    foundFor=0;
                    var board=BakehouseView.World(ShopFloor.Board,.72f,ShopFloor.BoardZ);
                    Burst(board,6);
                    Chime(1.5f,.22f);
                    Later(.12f,1.875f,.22f);
                    Later(.24f,2.25f,.22f);
                }
                known[i]=now;
            }
        }

        // The loaf grows to its full size and browns late. A last shiver says "nearly".
        float Rise(OvenLoad pan)
        {
            float grown=.62f+.38f*Ease(1f-(float)pan.left/pan.duration);
            if (Calm) return grown;
            if (!pan.Ready && pan.left<Beats[0]) return grown*(1+.05f*(1-pan.left/(float)Beats[0])*Mathf.Sin(clock*24));
            return pan.Ready && pan.age<260 ? grown*(1+.14f*Mathf.Sin(Mathf.PI*pan.age/260f)) : grown;
        }

        static float Browning(OvenLoad pan) => Ease(Mathf.InverseLerp(.35f,1,1f-(float)pan.left/pan.duration));

        // A finished tray slides out of the fire, in front of the dark arch.
        float Forward(OvenLoad pan) => !pan.Ready ? 0 : Calm ? 1 : Ease(Mathf.Clamp01(pan.age/180f));

        // The star shrinks with the time left. Once the tray has been asked for in time it stays
        // whole until the paws arrive: the tap counts, not the walk.
        float StarSize(OvenLoad pan,bool kept,float time)
        {
            if (kept) return 2.7f;
            if (!pan.Golden) return 0;
            float rest=1-(float)pan.age/BakeryBusiness.GoldenMs;
            return Calm ? 1.2f+.375f*Mathf.Ceil(rest*4) : 1.2f+1.5f*Mathf.Sqrt(rest)+.16f*Mathf.Sin(time*7);
        }

        float PickedUp => Calm || picked>.22f ? 1 : 1+.13f*Mathf.Sin(Mathf.PI*picked/.22f);

        void Pay(Vector3 purse,bool golden)
        {
            coinFrom=purse;
            coinCount=golden ? 5 : 3;
            coinAge=0;
        }

        void DrawJoy(float dt)
        {
            for (int i=0;i<rings.Length;i++)
            {
                if (rings[i].volume<=0 || (rings[i].wait-=dt)>0) continue;
                Chime(rings[i].pitch,rings[i].volume);
                rings[i]=default;
            }
            var face=room.Camera.transform.rotation;
            for (int i=0;i<sparks.Length;i++)
            {
                if ((sparkAge[i]+=dt)>=.5f) { sparks[i].gameObject.SetActive(false); continue; }
                float t=sparkAge[i]/.5f;
                Show(sparks[i],sparkFrom[i]+sparkWay[i]*(1-(1-t)*(1-t))-Vector3.up*(.16f*t*t),face,1.7f*(1-t*t));
            }
            coinAge+=dt;
            var till=BakehouseView.World(BakehouseView.TillX,BakehouseView.ShelfHeight+.30f,BakehouseView.TillZ);
            float coinSize=.23f/Mathf.Max(art.coin.bounds.size.x,art.coin.bounds.size.y);
            for (int i=0;i<coins.Length;i++)
            {
                float t=(coinAge-.16f-i*.09f)/.42f;
                if (t>=1 && t-dt/.42f<1 && i<coinCount && coinAge<2)
                {
                    if (!Calm) room.RingTill();
                    Chime(1.5f+.25f*i,.06f);
                }
                if (Calm || i>=coinCount || t<=0 || t>=1) { coins[i].gameObject.SetActive(false); continue; }
                Show(coins[i],Arc(coinFrom,till,Ease(t),.35f),face,coinSize);
            }
            // Three golden trays in a row earn the baker a medal above the cap.
            if (proud<1.6f)
            {
                var star=medal.GetComponent<SpriteRenderer>().sprite.bounds.size;
                Show(medal,room.Baker.position+Vector3.up*(1.78f+(Calm ? .1f : .16f*Ease(Mathf.Min(1,proud*3)))),face,
                    .72f*(Calm ? 1 : Ease(Mathf.Min(1,Mathf.Min(proud*5,(1.6f-proud)*5))))/Mathf.Max(star.x,star.y));
            }
            else medal.gameObject.SetActive(false);
            if (Found!=Bread.None)
            {
                var picture=art.MenuPicture(Found);
                discovery.GetComponent<SpriteRenderer>().sprite=picture;
                float rise=Calm ? .35f : .5f*Ease(Mathf.Min(1,foundFor*1.6f));
                Show(discovery,BakehouseView.World(ShopFloor.Board,.75f+rise,ShopFloor.BoardZ-.2f),face,
                    .62f*(Calm ? 1 : Ease(Mathf.Min(1,Mathf.Min(foundFor*4,(2.4f-foundFor)*4))))/
                    Mathf.Max(picture.bounds.size.x,picture.bounds.size.y));
            }
            else discovery.gameObject.SetActive(false);
        }
    }
}
