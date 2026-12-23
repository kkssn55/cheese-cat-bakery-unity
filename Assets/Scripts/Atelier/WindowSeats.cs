using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        readonly Transform[] dining=new Transform[3];
        readonly Transform[] regulars=new Transform[3];
        readonly VisitorRig[] tablePose=new VisitorRig[3];
        readonly Transform[] secondSeat=new Transform[3];
        readonly VisitorRig[] companion=new VisitorRig[3];
        readonly Transform[,] settings=new Transform[3,4];
        readonly Furniture[] installed={ (Furniture)(-1),(Furniture)(-1),(Furniture)(-1) };

        // Reuse the painted legs, tablecloth and wood of the kneading island.
        // Its tall jars and utensils stay in the kitchen.
        void FurnishCafe(MeshFilter table,WorkshopArt art)
        {
            for(int i=0;i<3;i++)
            {
                float x=ShopFloor.TableX(i);
                var bay=dining[i]=Anchor("Window seat "+(i+1),Root);
                bay.position=World(x,0,2.18f);
                var tea=Object.Instantiate(table,bay,false);
                tea.name="Tea table "+(i+1);
                var surface=Furnishing(tea);
                bool Wood(Vector3 v) => v.y<=.56f;
                Keep(surface,(a,b,c)=>Wood(a)&&Wood(b)&&Wood(c));
                tea.transform.localScale=new Vector3(.74f,.84f,.68f);
                tea.transform.localPosition=World(2.485f*.74f,0,.38f-.35f*.68f);
                var jar=settings[i,0]=Prop(art.furniture[1+i%2],x-.45f,.47f,2.54f,.4f,i==1 ? 13 : -14);
                jar.SetParent(bay,true);
            }
            Prop(art.sunflowers,ShopFloor.Window-.55f,0,-2.34f,1.05f,-12);
            Prop(art.furniture[3],ShopFloor.Window+.16f,0,-1.98f,1.48f,0);
        }

        public void PlaceSetting(int slot,Furniture item,bool open)
        {
            if (installed[slot]!=item)
            {
                float x=ShopFloor.TableX(slot);
                var setting=settings[slot,(int)item];
                if (!setting)
                {
                    var model=streetArt.amenities[(int)item-1];
                    setting=settings[slot,(int)item]=item==Furniture.Flowers ? Prop(model,x-.48f,.47f,2.52f,.63f,14) :
                        item==Furniture.Bench ? Prop(model,x,.01f,1.44f,1.84f,0) : Prop(model,x-.70f,.47f,2.58f,.88f,12);
                    setting.SetParent(dining[slot],true);
                }
                for(int j=0;j<4;j++)
                    if (settings[slot,j]) settings[slot,j].gameObject.SetActive(j==(int)item);
                installed[slot]=item;
            }
            if (item==Furniture.Bench && open && !secondSeat[slot])
            {
                var other=secondSeat[slot]=Prop(streetArt.patrons[0],ShopFloor.TableX(slot)+.38f,.16f,1.68f,.99f,-12);
                companion[slot]=new VisitorRig(this,other);
            }
            if (secondSeat[slot]) secondSeat[slot].gameObject.SetActive(open && item==Furniture.Bench);
        }

        public void DrawDiner(int slot,bool present,float time,bool served,bool asks)
        {
            if (present && !regulars[slot])
            {
                var cat=regulars[slot]=Prop(streetArt.visitors[(slot+1)%streetArt.visitors.Length],
                    ShopFloor.TableX(slot)+ShopFloor.GuestSeatX,0,1.68f,1.06f,17);
                tablePose[slot]=new VisitorRig(this,cat);
            }
            if (!regulars[slot]) return;
            regulars[slot].gameObject.SetActive(present);
            if (!present) return;
            bool bench=installed[slot]==Furniture.Bench;
            var at=regulars[slot].position;
            at.y=bench ? .16f : 0;
            regulars[slot].position=at;
            if (bench) companion[slot].Draw(time+.93f,0,.75f,0,0,.25f);
            // A guest whose bread is ready on the counter puts up a paw now and then.
            float hello=served ? Mathf.Max(0,Mathf.Sin(time*2.8f+slot*2)) :
                asks ? .8f*Mathf.Max(0,Mathf.Sin(time*1.9f+slot*2)) : 0;
            tablePose[slot].Draw(time+slot*.53f,0,served ? 1 : .38f,0,hello,served ? .68f : .12f,mood:served ? .6f : 0);
        }
    }

    sealed partial class SellingFloor
    {
        readonly Piece[] dishes={new Piece(),new Piece(),new Piece()};
        readonly Transform[] notes=new Transform[3];
        readonly Transform[] tableHearts=new Transform[3];

        void DrawCafe(ShopRun run,float time)
        {
            var s=run.Store;
            for(int i=0;i<3;i++)
            {
                bool open=s.DinerHere(i);
                room.PlaceSetting(i,s.At(i),open);
                var check=s.Table(i);
                bool served=check.paid>0;
                room.DrawDiner(i,open,time,served,!Calm && open && s.CanSetAside(i));
                if (!open)
                {
                    if (notes[i]) notes[i].gameObject.SetActive(false);
                    if (tableHearts[i]) tableHearts[i].gameObject.SetActive(false);
                    dishes[i].Hide();
                    continue;
                }
                if (!notes[i])
                {
                    notes[i]=room.Item("Tray");
                    tableHearts[i]=room.Item("Heart");
                }
                float x=ShopFloor.TableX(i);
                var at=BakehouseView.World(x+.146f,.487f,2.53f);
                Show(notes[i],at,Quaternion.identity,1.05f);
                if (served)
                {
                    Vector3 target=at+Vector3.up*.055f;
                    if (last==WorkPlace.Window+i && run.ReachTime>0)
                        target=Arc(room.Pose.Paws,target,Ease(1-run.ReachTime/.36f),.22f);
                    dishes[i].Place(room,check.menu,target,Quaternion.identity,.41f);
                    float yaw=time*3+i;
                    Show(tableHearts[i],BakehouseView.World(x-.79f,1.29f+.06f*Mathf.Sin(yaw),1.32f),
                        room.Camera.transform.rotation,1.59f);
                }
                else
                {
                    dishes[i].Hide();
                    tableHearts[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
