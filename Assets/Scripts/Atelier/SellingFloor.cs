using UnityEngine;

namespace CheeseCat.Atelier
{
    sealed partial class SellingFloor
    {
        // A cubby holds one actual piece from stock. Never instantiate on each frame.
        sealed class Piece
        {
            readonly Transform[] models = new Transform[BakeryMenu.Slots];
            static readonly int BakeId = Shader.PropertyToID("_Bake"), CrustId = Shader.PropertyToID("_Crust");
            MaterialPropertyBlock paint;
            Transform current;
            public Bread Id { get; private set; }
            Vector3 size;
            float baked;
            public void Hide()
            {
                if (current) current.gameObject.SetActive(false);
                Id = Bread.None;
                current = null;
            }
            // width covers the longer side. depth, where given, also limits the shorter one.
            // height squashes the loaf and keeps its volume. bake runs from dough to finished crust.
            public void Place(BakehouseView room, Bread id, Vector3 point, Quaternion rotation, float width,
                float depth = 0, float height = 1, float bake = 1)
            {
                if (Id != id)
                {
                    Hide();
                    Id = id;
                    int n = (int)id;
                    current = models[n];
                    if (!current) models[n] = current = room.Item(WorkshopArt.LoafModel(id));
                    current.gameObject.SetActive(true);
                    size = current.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                    baked = -1;
                }
                if (baked != bake)
                {
                    baked = bake;
                    if (paint == null) paint = new MaterialPropertyBlock();
                    paint.SetFloat(BakeId,bake);
                    paint.SetFloat(CrustId,1);
                    current.GetComponent<Renderer>().SetPropertyBlock(paint);
                }
                float factor = Fit(size,width,depth), spread = ShopCheer.Spread(height);
                current.SetPositionAndRotation(point,rotation);
                current.localScale = new Vector3(spread,height,spread) * factor;
            }

            public static float Fit(Vector3 size,float width,float depth)
            {
                float factor = width/Mathf.Max(size.x,size.z);
                return depth>0 ? Mathf.Min(factor,depth/size.z) : factor;
            }
        }

        readonly BakehouseView room;
        readonly WorkshopArt art;
        readonly ShopMotion pose;
        readonly Transform tray, roll, dough, bowl, prize;
        readonly Transform[] embers = new Transform[7];
        readonly Piece[] shelf = new Piece[10];
        readonly Piece baked = new Piece(), delivery = new Piece();
        readonly Piece[] pans = { new Piece(),new Piece() };
        readonly Transform[] trays = new Transform[2], stars = new Transform[2];
        readonly Transform deliveryTray;
        readonly Transform[] crumbs = new Transform[6];
        readonly Transform ingredient;
        readonly SpriteRenderer scoop, special;
        Bread featured;
        readonly Sprite[] supplies;
        WorkPlace last;
        // Seconds since a tray was set down on the counter.
        float setDown = 9;
        const float Flight = .30f, Settling = .26f, Turn = .07f;
        readonly int[] order = new int[10];
        readonly int[] expected = new int[BakeryMenu.Slots];
        readonly bool[] arrivals = new bool[10];
        Vector3 from;
        public SellingFloor(BakehouseView room, WorkshopArt art)
        {
            this.room = room;
            this.art = art;
            pose = new ShopMotion(room);
            for (int n=0; n<shelf.Length; n++) shelf[n] = new Piece();
            tray = room.Item("Tray");
            deliveryTray=room.Item("Tray");
            prize=room.Item("Twinkle");
            for (int i=0;i<2;i++)
            {
                trays[i]=room.Item("Tray");
                stars[i]=room.Item("Twinkle");
            }
            bowl = room.MixingBowl(art.mixingBowl);
            roll = room.Item("Pin");
            dough = room.Item("Dough");
            for (int n=0; n<embers.Length; n++) embers[n] = room.Item("Ember");
            for (int n=0; n<crumbs.Length; n++) crumbs[n] = room.Item("Grain");
            supplies = new[] { art.Tool("flour"),art.Tool("milk"),art.Tool("egg") };
            ingredient = room.Flat(supplies[0],"Ingredient");
            scoop = ingredient.GetComponent<SpriteRenderer>();
            special = room.Flat(art.MenuPicture(Bread.Cheese),"Today's bread").GetComponent<SpriteRenderer>();
            PrepareGuests();
            PrepareJoy();
        }

        static void Show(Transform item,Vector3 pos,Quaternion rotation,float size)
        {
            item.SetPositionAndRotation(pos,rotation);
            item.localScale = Vector3.one*size;
            if (!item.gameObject.activeSelf) item.gameObject.SetActive(true);
        }

        static float Ease(float t) => Mathf.SmoothStep(0,1,t);
        static Vector3 Arc(Vector3 from,Vector3 to,float fraction,float height) =>
            Vector3.Lerp(from,to,fraction) + Vector3.up*(4*height*fraction*(1-fraction));

        void Shelves(BakeryBusiness s,float dt)
        {
            if (s.Featured.Id!=featured)
            {
                featured=s.Featured.Id;
                var icon=special.sprite=art.MenuPicture(featured);
                var size=icon.bounds.size;
                var camera=room.Camera.transform;
                Show(special.transform,BakehouseView.World(BakehouseView.SignX,.526f,-1.935f)-camera.forward*.56f,
                    camera.rotation*Quaternion.Euler(0,0,9),.44f/Mathf.Max(size.x,size.y));
            }
            setDown += dt;
            // Each piece keeps its shelf position until sold. A second tray must
            // not make the other breads fly back into the baker's paws.
            int sold=0;
            for (int i=1;i<expected.Length;i++) expected[i]=s.Stock((Bread)i);
            for (int k=0;k<shelf.Length;k++)
            {
                var id=shelf[k].Id;
                if (id==Bread.None) continue;
                if (expected[(int)id]>0) { expected[(int)id]--; continue; }
                if (s.Customer==BuyerStep.Leaving && s.LastSale==id && sold<basket.Length) soldFrom[sold++]=Slot(k);
                shelf[k].Hide();
                arrivals[k]=false;
            }
            int incoming=1, landing=0;
            System.Array.Clear(glow,0,glow.Length);
            for (int k=0;k<s.Capacity;k++)
            {
                var id=shelf[k].Id;
                if (id==Bread.None)
                {
                    while(incoming<expected.Length && expected[incoming]==0) incoming++;
                    if (incoming==expected.Length) continue;
                    expected[incoming]--;
                    id=(Bread)incoming;
                    // Loaves of one tray follow each other to the shelf.
                    arrivals[k]=setDown<Flight && !Calm;
                    order[k]=landing++;
                    Lay(k,id,Slot(k),1);
                }
                else if (arrivals[k])
                {
                    float since=setDown-order[k]*Turn;
                    if (since-dt<Flight && since>=Flight) Chime(LandingNotes[Mathf.Min(order[k],2)],.13f);
                    arrivals[k]=since<Flight+Settling;
                    Lay(k,id,since<Flight ? Arc(from,Slot(k),Ease(Mathf.Clamp01(since/Flight)),.18f) : Slot(k),
                        arrivals[k] && since>=Flight ? ShopCheer.Landing((since-Flight)/Settling) : 1);
                }
                // A golden loaf keeps its star until it is sold.
                bool golden=glow[(int)id]++<s.GoldenStock(id) && !(arrivals[k] && setDown-order[k]*Turn<Flight);
                if (golden) Show(glints[k],Slot(k)+new Vector3(.12f,.34f,.05f),room.Camera.transform.rotation,
                    Calm ? 1.15f : 1.1f+.14f*Mathf.Sin(clock*2.4f+k*1.7f));
                else glints[k].gameObject.SetActive(false);
            }
            for (int k=0;k<shelf.Length;k++)
                if (shelf[k].Id==Bread.None) glints[k].gameObject.SetActive(false);
        }

        // Shelf rows are .384 apart. Round loaves keep clear of the row behind.
        public const float ShelfWidth = .393f, ShelfDepth = .368f;
        void Lay(int k,Bread id,Vector3 point,float height) =>
            shelf[k].Place(room,id,point,Quaternion.Euler(0,k%2==0?-8:9,0),ShelfWidth,ShelfDepth,height);

        // The upper ledge, cloth and second tray have different authored heights.
        static Vector3 Slot(int k)
        {
            int row=k/2;
            float z=row==0 ? -.014f : .49f+(row-1)*.384f;
            float level=row==0 ? BakehouseView.ShelfHeight : row<3 ? .541f : .574f;
            return BakehouseView.World(1.9f + k%2*.48f,level,z);
        }

        public static int Look(CustomerKind kind)
        {
            switch(kind)
            {
                case CustomerKind.School: return 2;    // black kitten
                case CustomerKind.Commuter: return 0;  // calico
                case CustomerKind.Reader: return 3;    // glasses
                case CustomerKind.Foodie: return 4;    // orange scarf
                default: return 1;                     // white
            }
        }

        void Hands(ShopRun run,float time)
        {
            var s = run.Store;
            var baker = room.Baker;
            var rot = baker.rotation;
            var hands = room.Pose.Paws + Vector3.up*.044f + baker.forward*.13f;
            if (run.Reached != WorkPlace.Floor)
            {
                last=run.Reached;
                if (last==WorkPlace.Display)
                {
                    setDown=0;
                    from=hands;
                }
                if (!Calm) room.Nudge(last);
            }
            var step=s.Step;
            int which=Mathf.Max(0,run.LastOven);
            var oven=room.Mouth(which)+Vector3.forward*Pulled;
            bool heating=s.Focus>=0;
            bool mixing=step==BakeStep.Kneading;
            bool serving=step==BakeStep.OnTray && !s.PickingUp;
            bool loaded=step==BakeStep.Dough || serving;
            var board=BakehouseView.World(ShopFloor.Board+.73f,BakehouseView.WorkSurface+.014f,ShopFloor.BoardZ);
            float pass=last==WorkPlace.Oven ? Ease(1-run.ReachTime/.36f) : 1;
            for(int i=0;i<2;i++)
            {
                var pan=s.Oven(i);
                if (pan.Empty)
                {
                    trays[i].gameObject.SetActive(false);
                    stars[i].gameObject.SetActive(false);
                    pans[i].Hide();
                    continue;
                }
                var mouth=room.Mouth(i)+Vector3.forward*(Pulled*Forward(pan));
                var sliding=i==which && !serving;
                var centre=sliding ? Arc(hands,mouth,pass,.09f) : mouth;
                var angle=sliding ? Quaternion.Slerp(rot,Quaternion.identity,pass) : Quaternion.identity;
                bool twin=s.OvenCount==2;
                Show(trays[i],centre,angle,twin ? 1.30f : CarriedTray);
                pans[i].Place(room,pan.bread,centre+Vector3.up*.085f,angle,(twin ? .52f : .58f)*Rise(pan),
                    bake:Browning(pan));
                float star=StarSize(pan,run.Claimed==i && run.ClaimedGolden,time);
                if (star>0) Show(stars[i],mouth+Vector3.up*.51f,room.Camera.transform.rotation,star);
                else stars[i].gameObject.SetActive(false);
            }
            if (loaded)
            {
                var centre=serving ? Arc(oven,hands,pass,.09f) : Arc(board,hands,Ease((time-doughAt)*3.9f),.1f);
                Show(tray,centre,rot,CarriedTray);
                if (!serving) Show(dough,centre+Vector3.up*.075f,rot,1.33f);
                else baked.Place(room,s.Batch.Id,centre+Vector3.up*.085f,rot,.60f*PickedUp);
            }
            else tray.gameObject.SetActive(false);
            if (!serving) baked.Hide();
            // The star stays with a golden tray on its way from the oven to the shelf.
            if (serving && s.TrayGolden)
                Show(prize,Arc(oven,hands,pass,.09f)+Vector3.up*.38f+Vector3.right*.20f,room.Camera.transform.rotation,
                    Calm ? 1.5f : 1.5f+.14f*Mathf.Sin(time*5));
            else prize.gameObject.SetActive(false);
            if (!s.Delivery.Empty)
            {
                var p=room.HelperHands;
                Show(deliveryTray,p,Quaternion.identity,.89f);
                delivery.Place(room,s.Delivery.bread,p+Vector3.up*.08f,Quaternion.identity,.43f);
            }
            else
            {
                deliveryTray.gameObject.SetActive(false);
                delivery.Hide();
            }
            if (mixing)
            {
                doughAt=time;
                float stir = (1-s.Remaining/(float)BakeryBusiness.KneadTime)*Mathf.PI*5;
                float press = Mathf.Sin(stir);
                Show(dough,board,rot,1.44f);
                // Pressed flat it spreads by as much as it loses in height.
                float height=1.02f-(Calm ? .14f : .28f)*press, spread=1.55f*ShopCheer.Spread(height);
                dough.localScale = new Vector3(spread*.97f,height,spread*1.03f);
                Show(roll,board+Vector3.up*(.147f-.04f*press)+baker.forward*(.15f*Mathf.Cos(stir)),rot,1.41f);
            }
            else
            {
                if (step!=BakeStep.Dough) dough.gameObject.SetActive(false);
                Show(roll,board+new Vector3(-.037f,.041f,-.32f),Quaternion.Euler(0,14,0),1.04f);
            }

            for (int i=0; i<crumbs.Length; i++)
            {
                var seed = crumbs[i];
                if (!mixing) { seed.gameObject.SetActive(false); continue; }
                float tick = Mathf.Repeat(time*2+i*.32f,1);
                var pos = new Vector3(Mathf.Cos(i*5),0,Mathf.Sin(i*5))*(.1f+.19f*tick);
                Show(seed,board+pos+Vector3.up*(.06f+.15f*Mathf.Sin(tick*Mathf.PI)),
                    Quaternion.identity,1.8f*(1-tick));
            }
            bool scooping=ShopRun.Pantry(last) && run.ReachTime>0;
            bool carryingBowl=s.InBowl>0 && !loaded && !mixing;
            if(bowl.gameObject.activeSelf!=carryingBowl) bowl.gameObject.SetActive(carryingBowl);
            if(carryingBowl)
                bowl.SetPositionAndRotation(hands-Vector3.up*.06f,baker.rotation);
            if (scooping)
            {
                scoop.sprite = supplies[(int)last-1];
                float t = Ease(1-run.ReachTime/.27f);
                var there = BakehouseView.Centre(last);
                var end = hands+Vector3.up*.3f;
                var bounds=scoop.sprite.bounds.size;
                Show(ingredient,Arc(there,end,t,.46f),room.Camera.transform.rotation,
                    .51f*(1-t*t)/Mathf.Max(bounds.x,bounds.y));
            }
            else ingredient.gameObject.SetActive(false);
            for (int i=0; i<embers.Length;i++)
            {
                if (!heating) { embers[i].gameObject.SetActive(false); continue; }
                float t = Mathf.Repeat(.63f*time+.324f*i,1);
                var p = new Vector3(Mathf.Cos(time+i*13)*.46f,.18f+t*.76f,.22f);
                int at=!s.Oven(0).Empty && !s.Oven(1).Empty ? i%2 : s.Focus;
                Show(embers[i],room.Mouth(at)+p,Quaternion.identity,1.42f*Mathf.Sin(t*Mathf.PI));
            }
        }
        float doughAt;
        public void Draw(ShopRun run,float time,float dt)
        {
            clock=time;
            Feel(run,dt);
            pose.Draw(run,time,dt);
            room.DrawTeam(run.Store,time,dt);
            Hands(run,time);
            Shelves(run.Store,dt);
            Waiting(run.Store,time,dt);
            Shopper(run.Store,time,dt);
            DrawCafe(run,time);
            DrawJoy(dt);
            room.Settle(dt);
            var store=run.Store;
            room.Illuminate(time,store.Focus>=0,store.Hours==ShopHours.Preparing ? 0 :
                store.Hours==ShopHours.Closed ? 1 : (float)store.Elapsed/BakeryBusiness.ServiceMs);
        }
    }
}
