using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        Transform westGarden, planks;
        Mesh wall;
        Vector3[] originalWalls;
        int bays=-1, employees, sites;
        readonly Transform[] extensions=new Transform[2];
        readonly Transform[] staff=new Transform[2];
        readonly VisitorRig[] employeeRig=new VisitorRig[2];
        readonly Transform[] pins=new Transform[2];
        readonly int[] grade={-1,-1};
        internal int WornPin(int index) => pins[index].gameObject.activeInHierarchy ? grade[index] : 0;
        WorkshopArt streetArt;

        public static float WingX(int index) => ShopFloor.Left-(index+.5f)*ShopFloor.WingWidth;
        public float AddedWidth { get; private set; }

        void PrepareGrowth(WorkshopArt art)
        {
            streetArt=art;
            boards=new Vector3[originalWalls.Length];
            for(int i=0;i<extensions.Length;i++)
            {
                float x=WingX(i);
                var bay=extensions[i]=Anchor(i==0 ? "Pantry" : "Dispatch",Root);
                bay.position=World(x,0,-1.99f);
                Prop(i==0 ? art.furniture[3] : art.bakeryPost,x,0,-1.99f,i==0 ? 1.46f : 1.63f,i==0 ? 11 : -13).SetParent(bay,true);
                if (i==1) Prop(art.sunflowers,x-.68f,0,-2.22f,.84f,-10).SetParent(bay,true);
                var cat=staff[i]=Prop(art.team[i],0,0,0,1.08f,0);
                employeeRig[i]=new VisitorRig(this,cat);
                var badge=pins[i]=Item("Medal");
                employeeRig[i].Pin(badge,i);
                badge.gameObject.SetActive(false);
                cat.gameObject.SetActive(false);
            }
        }

        // Only move the cutaway's west end. Table, queue, oven and tap positions
        // stay fixed. Adapted from the separate daybook's shop and street.
        Vector3[] boards;
        bool FitGrowth(BakeryBusiness store)
        {
            sites=store.Branches;
            if (employees!=store.Staff)
            {
                employees=store.Staff;
                for(int i=0;i<staff.Length;i++) staff[i].gameObject.SetActive(i<employees);
            }
            if (bays==store.FloorLevel) return false;
            bays=store.FloorLevel;
            AddedWidth=bays*ShopFloor.WingWidth;
            for(int i=0;i<boards.Length;i++)
            {
                var v=originalWalls[i];
                v.x+=AddedWidth*Mathf.InverseLerp(3.42f,5.31f,v.x);
                boards[i]=v;
            }
            wall.vertices=boards;
            wall.RecalculateBounds();
            westGarden.localPosition=Vector3.right*AddedWidth;
            planks.localPosition=Vector3.right*(AddedWidth*.5f);
            planks.localScale=new Vector3(1.04f+AddedWidth*.08f,1,1.83f+AddedWidth*.13f);
            for(int i=0;i<extensions.Length;i++) extensions[i].gameObject.SetActive(i<bays);
            return true;
        }

        int runner;
        public Vector3 HelperHands => staff[runner].position+Vector3.up*.44f+staff[runner].forward*.24f;
        public void DrawTeam(BakeryBusiness store,float seconds,float dt)
        {
            AnimateSeats(store,seconds,dt);
            if (employees==0) return;
            for(int i=0;i<employees;i++)
            {
                int rank=store.Record(i).Pin;
                if (rank!=grade[i])
                {
                    grade[i]=rank;
                    pins[i].localScale=Vector3.one*(rank==2 ? 1.64f : 1.24f);
                    pins[i].gameObject.SetActive(rank>0);
                }
                var duty=store.Role(i);
                if (duty==Duty.Serving) { DrawRunner(i,store,seconds,dt); continue; }
                bool off=duty==Duty.Rest;
                bool selling=duty==Duty.Register && store.Customer==BuyerStep.Leaving && store.LastSale!=Bread.None;
                float face=-8;
                Vector3 position;
                switch(duty)
                {
                    case Duty.Baking: position=World(ShopFloor.Board+.54f,.006f,.57f); face=41; break;
                    case Duty.Pantry: position=World(WingX(0),.006f,-1.37f); face=-48; break;
                    case Duty.Rest: position=World(WingX(0)-.42f+i*.94f,.006f,-1.46f); face=-17; break;
                    default: position=World(2.96f,.006f,-.38f); break;
                }
                staff[i].SetPositionAndRotation(position,Quaternion.Euler(0,face,0));
                float pace=store.Efficiency(i)*.01f;
                employeeRig[i].Draw(seconds,0,off ? .13f : .75f,0,
                    selling ? Mathf.Max(0,Mathf.Sin(seconds*12)) : 0,
                    off ? 0 : duty==Duty.Register ? (selling ? .48f : .08f) : .35f+.29f*Mathf.Sin(seconds*4*pace));
            }
        }

        void DrawRunner(int index,BakeryBusiness store,float seconds,float dt)
        {
            var helper=staff[runner=index];
            // A clear lane behind the counter, out of the customer entrance.
            bool holding=!store.Delivery.Empty;
            float trip=holding ? 1-(float)store.Delivery.left/store.Delivery.duration : 0;
            // Derive the return from the saved journey, so loading a delivery
            // in progress puts both paws and the tray in the same place.
            float home=1-(float)store.HelperReturn/BakeryBusiness.ReturnMs;
            float before=helperAlong;
            helperAlong=holding ? Mathf.SmoothStep(0,1,Mathf.Clamp01(trip*1.3f)) :
                Mathf.SmoothStep(1,0,Mathf.InverseLerp(.24f,.76f,home));
            float heading=holding ? -18 : home<.24f ? Mathf.SmoothStep(-18,162,home/.24f) :
                Mathf.SmoothStep(162,-18,Mathf.InverseLerp(.76f,1,home));
            float dir=helperAlong-before;
            // Keep the till clear and step aside when the baker passes on the right.
            float x=Mathf.Lerp(1.06f,1.34f,helperAlong);
            float z=Mathf.Lerp(-.55f,.34f,helperAlong);
            var chef=Baker.position;
            float crowd=Mathf.InverseLerp(.8f,.12f,Vector2.Distance(new Vector2(-x,z),new Vector2(chef.x,chef.z)));
            helperSide=Mathf.MoveTowards(helperSide,crowd,dt*4);
            var position=World(x-.18f*helperSide,.006f,z-.48f*helperSide);
            helper.SetPositionAndRotation(position,Quaternion.Euler(0,heading,0));
            employeeRig[index].Draw(seconds,(holding ? helperAlong : 2-helperAlong)*.5f,.35f,Mathf.Clamp01(Mathf.Abs(dir)*160),0,holding ? 1 : .15f);
        }
        float helperAlong,helperSide;
    }
}
