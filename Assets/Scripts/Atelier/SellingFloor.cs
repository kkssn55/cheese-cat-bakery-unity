using UnityEngine;

namespace CheeseCat.Atelier
{
    sealed class SellingFloor
    {
        // A cubby holds one actual piece from stock. Breads without a mesh use the
        // original illustration angled toward the lens. Never instantiate on each frame.
        sealed class Piece
        {
            readonly Transform[] models = new Transform[ShopMenu.Slots];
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
        readonly Transform tray, roll, dough, heart, bowl, affection;
        float petAge,petDuration;
        public bool Pleased => petAge>0;
        readonly Transform[] embers = new Transform[7];
        readonly Piece[] shelf = new Piece[10];
        readonly Piece baked = new Piece(), purchase = new Piece();
        readonly Piece delivery = new Piece();
        readonly Transform deliveryTray;
        readonly Transform[] crumbs = new Transform[6];
        readonly Transform ingredient;
        readonly SpriteRenderer scoop, special;
        Bread featured;
        readonly Sprite[] supplies;
        int customer = -1, visitDay, visitIndex;
        WorkPlace last;
        float setDown = 1;
        readonly int[] expected = new int[ShopMenu.Slots];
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
            deliveryTray = room.Item("Tray");
            bowl = room.MixingBowl(art.mixingBowl);
            roll = room.Item("Pin");
            dough = room.Item("Dough");
            heart = room.Item("Heart");
            affection=room.Item("Heart");
            affection.gameObject.SetActive(false);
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
                Show(special.transform,BakehouseView.World(2.04f,.526f,-1.935f)-camera.forward*.56f,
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

        void Shopper(BakeryBusiness s,float time)
        {
            var stage = s.Customer;
            // Everyone moves up one place at each visit, also overnight, so a guest keeps their
            // coat from the end of the line to the till. The served one has left by then.
            int index = s.Completed-(stage==BuyerStep.Leaving ? 1 : 0);
            int next = stage==BuyerStep.None ? -1 : customer<0 ? (s.Day-1+index)%room.Looks :
                visitDay!=s.Day || visitIndex!=index ? (customer+1)%room.Looks : customer;
            visitDay=s.Day;
            visitIndex=index;
            if (customer != next)
            {
                customer = next;
                room.Guest(next);
            }
            for (int place=1; place<GuestLine.Places; place++)
                room.InLine(place,customer<0 || !s.Continuous ? default : GuestLine.At(place,s.LineTime),
                    Mathf.Max(0,customer)+place,time);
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
            float x = Mathf.Lerp(GuestLine.TillX,WaitingLine.DoorX,atDoor);
            float z = Mathf.Lerp(GuestLine.TillZ,WaitingLine.DoorZ,atDoor);
            var guest = room.Visitor;
            float hello = sale ? Mathf.Max(0,Mathf.Sin(elapsed*17)) * look : 0;
            float steps = leaving ? atDoor : 1-atDoor;
            if (!leaving && s.Continuous)
            {
                var spot = GuestLine.At(0,s.VisitTime);
                x=spot.X; z=spot.Z; heading=spot.Yaw; steps=spot.Steps; stride=spot.Pace;
                // Still looking round as in the line, until they look up at the bread.
                look=Mathf.Lerp(BakehouseView.Glance(customer,time)*(1-stride),1,look);
            }
            guest.SetPositionAndRotation(BakehouseView.World(x,.018f,z),Quaternion.Euler(0,heading,0));
            room.GuestRig(customer).Draw(BakehouseView.Rhythm(customer,time),steps,look,stride,hello,
                sale ? Ease(elapsed*6) : 0);
            if (sale)
            {
                float t = Ease(elapsed*BakeryBusiness.Exit/320f);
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
            var oven = BakehouseView.World(ShopFloor.Hearth,.719f,BakehouseView.OvenFront+.01f);
            bool heating = step==BakeStep.InOven || step==BakeStep.Ready;
            bool mixing = step==BakeStep.Kneading;
            bool loaded = step==BakeStep.Dough || step==BakeStep.OnTray;
            bool serving = step==BakeStep.OnTray;
            var board = BakehouseView.World(ShopFloor.Board+.73f,BakehouseView.WorkSurface+.014f,ShopFloor.BoardZ);
            float pass = last==WorkPlace.Oven ? Ease(1-run.ReachTime/.36f) : 1;
            if (heating || loaded)
            {
                var centre = hands;
                if (heating)
                {
                    centre = Arc(hands,oven,pass,.09f);
                    rot = Quaternion.Slerp(rot,Quaternion.identity,pass);
                }
                else if (serving) centre = Arc(oven,hands,pass,.09f);
                else centre = Arc(board,hands,Ease((time-doughAt)*3.9f),.1f);
                Show(tray,centre,rot,1.26f);
                if (step==BakeStep.Dough) Show(dough,centre+Vector3.up*.075f,rot,1.33f);
                else
                {
                    float puff = heating ? .5f+.5f*Ease(1f-(float)s.Remaining/s.BatchTime) : 1;
                    baked.Place(room,art,s.Batch.Id,centre+Vector3.up*.085f,rot,.55f*puff);
                }
            }
            else tray.gameObject.SetActive(false);
            if (!heating && !serving) baked.Hide();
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
                Show(embers[i],oven+p,Quaternion.identity,1.42f*Mathf.Sin(t*Mathf.PI));
            }
        }
        internal void Stroke(bool hold)
        {
            petAge=petDuration=hold ? 2.18f : .82f;
        }

        void Purr(float time,float dt)
        {
            if (petAge<=0) return;
            petAge=Mathf.Max(0,petAge-dt);
            if (petAge<=0) { affection.gameObject.SetActive(false); return; }
            float t=1-petAge/petDuration;
            float weight=Mathf.SmoothStep(0,1,Mathf.Min(t*8,(1-t)*5));
            pose.Nuzzle(weight,time);
            var centre=room.Baker.position+Vector3.up*(1.49f+.41f*t)+room.Camera.transform.right*.39f;
            Show(affection,centre,room.Camera.transform.rotation,weight*(3.38f+Mathf.Sin(t*14)*.32f));
        }

        float doughAt;
        public void Draw(ShopRun run,float time,float dt,bool portrait=false)
        {
            // Pose only the rig. The baker's route, oven timer and inventory
            // stay frozen just as they do on other journal pages.
            if (portrait)
            {
                room.Baker.SetPositionAndRotation(BakehouseView.World(0,.006f,1.1f),Quaternion.Euler(0,6,0));
                room.Baker.localScale=Vector3.one*1.15f;
                room.Pose.Play("Wave",.57f,.15f);
            }
            else pose.Draw(run,time,dt);
            Purr(time,dt);
            room.DrawTeam(run.Store,time,dt);
            var load=run.Store.Delivery;
            if (!load.Empty)
            {
                var p=room.HelperHands;
                Show(deliveryTray,p,Quaternion.identity,.89f);
                delivery.Place(room,art,load.bread,p+Vector3.up*.08f,Quaternion.identity,.43f);
            }
            else
            {
                deliveryTray.gameObject.SetActive(false);
                delivery.Hide();
            }
            Hands(run,time);
            if (portrait)
            {
                bowl.gameObject.SetActive(false);
                if (run.Store.Step==BakeStep.Dough || run.Store.Step==BakeStep.OnTray)
                {
                    tray.gameObject.SetActive(false);
                    dough.gameObject.SetActive(false);
                    baked.Hide();
                }
            }
            Shelves(run.Store,dt);
            Shopper(run.Store,time);
            room.Illuminate(time,run.Store.Step == BakeStep.InOven);
        }
    }
}
