using UnityEngine;

namespace CheeseCat.Atelier
{
    // The guest at the counter and the ones waiting behind (ShopLine), and what a guest shows
    // on the way out: the score of the visit, the bread in the paws and the coins on the till.
    sealed partial class SellingFloor
    {
        readonly ShopLine people=new ShopLine();
        public ShopLine Line => people;
        readonly Piece[] basket={ new Piece(), new Piece(), new Piece() };
        readonly Vector3[] soldFrom=new Vector3[3];
        readonly Transform[] hearts=new Transform[3];
        int customer=-1, paid=-1;

        void PrepareGuests()
        {
            for (int i=0;i<hearts.Length;i++)
            {
                hearts[i]=room.Item("Heart");
                hearts[i].gameObject.SetActive(false);
                soldFrom[i]=BakehouseView.Centre(WorkPlace.Display);
            }
        }

        // Clockwise turn from where the guest looks to a point in the room.
        static float Toward(Transform guest,Vector3 point)
        {
            var way=point-guest.position;
            way.y=0;
            return Vector3.SignedAngle(guest.forward,way,Vector3.up);
        }
        // Somebody who stands is turning their head to the oven or the shelf, or back.
        public bool Looking => lookUp<1;
        float Glance => Mathf.Clamp01(lookUp*6)*Mathf.Clamp01((1-lookUp)*4);

        // Everybody breathes in their own time and keeps it on the way from the line to the counter.
        static float Breath(float time,int look) => time+look*.71f;

        static void Stand(Transform body,ShopLine.Guest g,float hop=0) =>
            body.SetPositionAndRotation(BakehouseView.World(g.X,.018f+hop,g.Z),Quaternion.Euler(0,g.Yaw,0));

        // Somebody in line steps from paw to paw.
        public bool Restless(int place) => fidget[place].pace>0;
        // Somebody in line looks round to the door.
        public bool Farewell(int place) => fidget[place].look<-.5f;
        // Nothing of them hangs still: they step on the spot or turn their head to the shelf or the door.
        public bool Fidgets(int place) => fidget[place].pace>0 || fidget[place].look!=0;
        readonly ShopCheer.Fidget[] fidget=new ShopCheer.Fidget[ShopCheer.Places];
        // The steps on the spot start from where the walk ended.
        readonly float[] shuffled=new float[ShopCheer.Places];

        void Waiting(BakeryBusiness s,float time,float dt)
        {
            people.Tick(s,dt,Calm);
            GoingHome(time);
            for (int i=0;i<ShopCheer.Places;i++)
            {
                var g=people.At(i);
                int look=g.Visit<0 ? -1 : Look(BakeryBusiness.KindAt(g.Visit));
                var body=room.Queue(i,look);
                fidget[i]=default;
                if (!body) continue;
                Stand(body,g);
                var f=ShopCheer.Waiting(g.Weary,g.Hope,Breath(time,look),Calm);
                if (g.Stride>0) f.pace=f.look=0;
                fidget[i]=f;
                shuffled[i]=f.pace>0 ? shuffled[i]+dt*.28f : 0;
                // A tray from the oven or a full shelf turns every head.
                float glance=g.Stride>0 ? 0 : Glance, look_=Mathf.Abs(f.look);
                float toward=glance>=look_ ? Toward(body,room.Mouth(0)) :
                    Toward(body,f.look>0 ? BakehouseView.Centre(WorkPlace.Display) : Door);
                room.GuestRig(look).Draw(Breath(time,look),g.Walked+shuffled[i],Mathf.Max(g.Attention*(1-look_),glance),
                    Mathf.Max(g.Stride,f.pace),0,0,f.nod,toward,Mathf.Max(glance,look_),f.mood);
            }
        }

        static readonly Vector3 Door=BakehouseView.World(ShopLine.DoorX,0,ShopLine.DoorZ);

        // Whoever waited too long walks out with their head down.
        void GoingHome(float time)
        {
            var g=people.Away;
            int look=g.Visit<0 ? -1 : Look(BakeryBusiness.KindAt(g.Visit));
            var body=room.Queue(ShopCheer.Places,look);
            if (!body) return;
            Stand(body,g);
            room.GuestRig(look).Draw(Breath(time,look),g.Walked,g.Attention,g.Stride,0,0,20,0,0,-1);
        }

        // How the guest at the counter felt while waiting. Whoever gives up starts from there.
        float waitedWell;
        void Shopper(BakeryBusiness s,float time)
        {
            var g=people.Counter;
            bool leaving=s.Customer==BuyerStep.Leaving;
            bool sale=leaving && s.LastSale!=Bread.None;
            int next=g.Visit<0 ? -1 : Look(BakeryBusiness.KindAt(g.Visit));
            if (customer!=next)
            {
                customer=next;
                room.Guest(next);
            }
            if (!sale)
            {
                foreach (var heart in hearts) heart.gameObject.SetActive(false);
                foreach (var loaf in basket) loaf.Hide();
            }
            if (customer<0) return;

            // The guest stands for half a second after paying. That is where the mood goes.
            var mood=ShopCheer.Mood(s.LastScore,sale);
            float elapsed=1+(float)s.VisitTime/BakeryBusiness.Exit, since=elapsed*BakeryBusiness.Exit*.001f;
            float hop=0, nod=0, joy=0;
            bool restless=s.Impatient && !Calm;
            if (!leaving) waitedWell=restless ? -.6f : ShopCheer.Waiting(g.Weary,0,0,true).mood*.6f;
            float spirits=waitedWell;
            if (leaving)
            {
                if (mood==GuestMood.Delighted && !Calm && since<.44f) hop=.085f*Mathf.Abs(Mathf.Sin(Mathf.PI*since/.22f));
                if (sale && mood!=GuestMood.Plain) joy=Mathf.Max(0,Mathf.Sin(elapsed*17))*g.Attention;
                if (mood==GuestMood.Pleased) nod=12*Mathf.Sin(Mathf.PI*Mathf.Clamp01(since/.3f));
                if (mood==GuestMood.Plain) nod=8*Mathf.Sin(Mathf.PI*Mathf.Clamp01(since/.42f));
                if (mood==GuestMood.Gone) nod=17*Ease(since*3);
                spirits=mood==GuestMood.Delighted ? 1 : mood==GuestMood.Pleased ? .5f : mood==GuestMood.Gone ? Mathf.Lerp(waitedWell,-1,Ease(since*3)) : 0;
            }
            var guest=room.Visitor;
            Stand(guest,g,hop);
            room.GuestRig(customer).Draw(Breath(time,customer),restless ? time*.28f : g.Walked,g.Attention,restless ? .2f : g.Stride,
                joy,sale ? Ease(elapsed*6) : 0,nod,Toward(guest,room.Mouth(0)),leaving || g.Stride>0 ? 0 : Glance,spirits);
            if (!sale) return;

            int units=s.OrderSize(g.Visit);
            float t=Ease(elapsed*5);
            var hands=guest.position+guest.forward*.36f+Vector3.up*.38f;
            for (int i=0;i<basket.Length;i++)
            {
                if (i>=units) { basket[i].Hide(); continue; }
                var side=guest.right*((i-(units-1)*.5f)*.33f);
                basket[i].Place(room,s.LastSale,Arc(soldFrom[i],hands+side,t,.21f),guest.rotation,units==1 ? .56f : .42f);
            }
            if (paid!=g.Visit)
            {
                paid=g.Visit;
                if (elapsed<.2f) Pay(hands,s.LastGolden);
                // From nearby the baker waves every other guest goodbye.
                if (!Calm && paid%2==0 && room.Baker.position.x<.6f) pose.Act("Wave",1.2f);
            }
            int shown=mood==GuestMood.Delighted ? 3 : mood==GuestMood.Pleased ? 1 : 0;
            for (int i=0;i<hearts.Length;i++)
            {
                float rise=(since-i*.17f)*1.25f;
                if (i>=shown || rise<=0 || rise>=1) { hearts[i].gameObject.SetActive(false); continue; }
                float side=i==0 ? 0 : i==1 ? -.27f : .27f;
                Show(hearts[i],guest.position+new Vector3(side,1.16f-hop+(Calm ? .4f : .77f*rise),0),
                    room.Camera.transform.rotation,(i==0 ? 2.6f : 1.9f)*(Calm ? .85f : Mathf.Sin(Mathf.PI*rise)));
            }
        }
    }
}
