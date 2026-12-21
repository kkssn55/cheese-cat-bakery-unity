using UnityEngine;

namespace CheeseCat.Atelier
{
    sealed partial class SellingFloor
    {
        // A cubby holds one actual piece from stock. Breads without a mesh use the
        // original illustration angled toward the lens. Never instantiate on each frame.
        sealed class Piece
        {
            readonly Transform[] models = new Transform[BakeryMenu.Slots];
            Transform current;
            public Bread Id { get; private set; }
            float factor;
            bool illustration;
            public void Hide()
            {
                if (current) current.gameObject.SetActive(false);
                Id = Bread.None;
                current = null;
            }
            public void Place(BakehouseView room, WorkshopArt art, Bread id, Vector3 point, Quaternion rotation, float width)
            {
                if (Id != id)
                {
                    Hide();
                    Id = id;
                    var mesh = id == Bread.Cheese ? "MilkRoll" : id == Bread.Croissant ? "Crescent" :
                        id == Bread.Cake ? "BerryTart" : null;
                    illustration = mesh == null;
                    var picture = art.MenuPicture(id);
                    int n = (int)id;
                    current = models[n];
                    if (!current)
                        models[n] = current = illustration ? room.Flat(picture,"Display " + id) : room.Item(mesh);
                    current.gameObject.SetActive(true);
                    factor = illustration ? 1 / Mathf.Max(picture.bounds.size.x,picture.bounds.size.y) :
                        id == Bread.Croissant ? 2.38f : 3.075f;
                }
                if (illustration)
                {
                    rotation = room.Camera.transform.rotation;
                    point.y += .09f;
                }
                current.SetPositionAndRotation(point,rotation);
                current.localScale = Vector3.one * (width*factor);
            }
        }

        readonly BakehouseView room;
        readonly WorkshopArt art;
        readonly ShopMotion pose;
        readonly Transform tray, roll, dough, heart, bowl;
        readonly Transform[] embers = new Transform[7];
        readonly Piece[] shelf = new Piece[10];
        readonly Piece baked = new Piece(), purchase = new Piece(), delivery = new Piece();
        readonly Piece[] pans = { new Piece(),new Piece() };
        readonly Transform[] trays = new Transform[2], stars = new Transform[2];
        readonly Transform deliveryTray;
        readonly Transform[] crumbs = new Transform[6];
        readonly Transform ingredient;
        readonly SpriteRenderer scoop, special;
        Bread featured;
        readonly Sprite[] supplies;
        int customer = -1;
        WorkPlace last;
        float setDown = 1;
        readonly int[] expected = new int[BakeryMenu.Slots];
        readonly bool[] arrivals = new bool[10];
        Vector3 soldFrom;
        Vector3 from;
        public SellingFloor(BakehouseView room, WorkshopArt art)
        {
            this.room = room;
            this.art = art;
            soldFrom = BakehouseView.Centre(WorkPlace.Display);
            pose = new ShopMotion(room);
            for (int n=0; n<shelf.Length; n++) shelf[n] = new Piece();
            tray = room.Item("Tray");
            deliveryTray=room.Item("Tray");
            for (int i=0;i<2;i++)
            {
                trays[i]=room.Item("Tray");
                stars[i]=room.Item("Twinkle");
            }
            bowl = room.MixingBowl(art.mixingBowl);
            roll = room.Item("Pin");
            dough = room.Item("Dough");
            heart = room.Item("Heart");
            for (int n=0; n<embers.Length; n++) embers[n] = room.Item("Ember");
            for (int n=0; n<crumbs.Length; n++) crumbs[n] = room.Item("Grain");
            supplies = new[] { art.Tool("flour"),art.Tool("milk"),art.Tool("egg") };
            ingredient = room.Flat(supplies[0],"Ingredient");
            scoop = ingredient.GetComponent<SpriteRenderer>();
            special = room.Flat(art.MenuPicture(Bread.Cheese),"Today's bread").GetComponent<SpriteRenderer>();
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
            setDown = Mathf.Min(1,setDown + dt*2.9f);
            // Each piece keeps its shelf position until sold. A second tray must
            // not make the other breads fly back into the baker's paws.
            for (int i=1;i<expected.Length;i++) expected[i]=s.Stock((Bread)i);
            for (int k=0;k<shelf.Length;k++)
            {
                var id=shelf[k].Id;
                if (id==Bread.None) continue;
                if (expected[(int)id]>0) { expected[(int)id]--; continue; }
                if (s.Customer==BuyerStep.Leaving && s.LastSale==id) soldFrom=Slot(k,id);
                shelf[k].Hide();
                arrivals[k]=false;
            }
            int incoming=1;
            for (int k=0;k<s.Capacity;k++)
            {
                var id=shelf[k].Id;
                if (id==Bread.None)
                {
                    while(incoming<expected.Length && expected[incoming]==0) incoming++;
                    if (incoming==expected.Length) continue;
                    expected[incoming]--;
                    id=(Bread)incoming;
                    arrivals[k]=setDown<1;
                }
                else if (!arrivals[k]) continue;
                var point=Slot(k,id);
                if (setDown<1 && arrivals[k]) point=Arc(from,point,Ease(setDown),.18f);
                else arrivals[k]=false;
                shelf[k].Place(room,art,id,point,Quaternion.Euler(0,k%2==0?-8:9,0),.393f);
            }
        }

        // The upper ledge, cloth and second tray have different authored heights.
        static Vector3 Slot(int k,Bread id)
        {
            int row=k/2;
            float z=row==0 ? -.014f : .49f+(row-1)*.384f;
            float level=row==0 ? BakehouseView.ShelfHeight : row<3 ? .541f : .574f;
            if (id==Bread.Croissant) level+=.029f;
            return BakehouseView.World(1.9f + k%2*.48f,level,z);
        }

        static int Look(CustomerKind kind)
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

        void Shopper(BakeryBusiness s,float time)
        {
            var stage = s.Customer;
            int next = stage==BuyerStep.None ? -1 : Look(BakeryBusiness.KindAt(s.Completed-(stage==BuyerStep.Leaving ? 1 : 0)));
            if (customer != next)
            {
                customer = next;
                room.Guest(next);
            }
            bool leaving = stage==BuyerStep.Leaving;
            bool sale = leaving && s.LastSale!=Bread.None;
            if (!sale)
            {
                heart.gameObject.SetActive(false);
                purchase.Hide();
            }
            if (customer<0) return;
            float elapsed = 1 + (float)s.VisitTime/BakeryBusiness.Exit;
            float entering = Mathf.Clamp01((float)s.VisitTime / BakeryBusiness.Arrival);
            float atDoor = leaving ? Ease((elapsed-.235f)/.765f) : 1-Ease(entering/.90f);
            float look = leaving ? 1-Ease(elapsed/.2f) : Ease((entering-.87f)/.13f);
            float stride = Mathf.Clamp01(Mathf.Sin(Mathf.PI*atDoor)*2.7f);
            float heading = leaving ? Mathf.Lerp(62,188,Ease((elapsed-.045f)/.185f)) :
                Mathf.Lerp(8,62,Ease((entering-.88f)/.12f));
            float x = Mathf.Lerp(3.45f,WaitingLine.DoorX,atDoor);
            float z = Mathf.Lerp(.99f,WaitingLine.DoorZ,atDoor);
            var guest = room.Visitor;
            float hello = sale ? Mathf.Max(0,Mathf.Sin(elapsed*17)) * look : 0;
            guest.SetPositionAndRotation(BakehouseView.World(x,.018f,z),Quaternion.Euler(0,heading,0));
            room.GuestRig(customer).Draw(time,leaving ? atDoor : 1-atDoor,look,stride,hello,
                sale ? Ease(elapsed*6) : 0);
            if (sale)
            {
                float t = Ease(elapsed*5);
                var hands = guest.position + guest.forward*.345f + Vector3.up*.38f;
                purchase.Place(room,art,s.LastSale,Arc(soldFrom,hands,t,.21f),
                    guest.rotation,.46f);
                float rise = Mathf.Clamp01(elapsed*2.65f);
                if (rise<1) Show(heart, guest.position + Vector3.up*(1.16f+.77f*rise),
                    room.Camera.transform.rotation, 2.6f*Mathf.Sin(Mathf.PI*rise));
                else heart.gameObject.SetActive(false);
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
            }
            var step=s.Step;
            int which=Mathf.Max(0,run.LastOven);
            var oven=room.Mouth(which);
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
                var mouth=room.Mouth(i);
                var sliding=i==which && !serving;
                var centre=sliding ? Arc(hands,mouth,pass,.09f) : mouth;
                var angle=sliding ? Quaternion.Slerp(rot,Quaternion.identity,pass) : Quaternion.identity;
                Show(trays[i],centre,angle,s.OvenCount==2 ? 1.03f : 1.26f);
                float puff=.5f+.5f*Ease(1f-(float)pan.left/pan.duration);
                pans[i].Place(room,art,pan.bread,centre+Vector3.up*.085f,angle,.55f*puff);
                if (pan.Golden)
                    Show(stars[i],mouth+Vector3.up*.51f,room.Camera.transform.rotation,2.3f+.39f*Mathf.Sin(time*11));
                else stars[i].gameObject.SetActive(false);
            }
            if (loaded)
            {
                var centre=serving ? Arc(oven,hands,pass,.09f) : Arc(board,hands,Ease((time-doughAt)*3.9f),.1f);
                Show(tray,centre,rot,1.26f);
                if (!serving) Show(dough,centre+Vector3.up*.075f,rot,1.33f);
                else baked.Place(room,art,s.Batch.Id,centre+Vector3.up*.085f,rot,.55f);
            }
            else tray.gameObject.SetActive(false);
            if (!serving) baked.Hide();
            if (!s.Delivery.Empty)
            {
                var p=room.HelperHands;
                Show(deliveryTray,p,Quaternion.identity,.89f);
                delivery.Place(room,art,s.Delivery.bread,p+Vector3.up*.08f,Quaternion.identity,.43f);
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
                dough.localScale = new Vector3(1.52f,1.02f-.28f*press,1.58f+.19f*press);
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
            pose.Draw(run,time,dt);
            room.DrawTeam(run.Store,time,dt);
            Hands(run,time);
            Shelves(run.Store,dt);
            Shopper(run.Store,time);
            DrawCafe(run,time);
            room.Illuminate(time,run.Store.Focus>=0);
        }
    }
}
