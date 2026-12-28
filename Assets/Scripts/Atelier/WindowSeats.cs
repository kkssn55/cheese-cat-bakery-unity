using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        // The importing artist put the tables and hearth at their shop coordinates.
        // Give each duplicate a local pivot so a chair swap never moves the worktop.
        readonly Transform[] tables=new Transform[4];
        readonly Transform[] covers=new Transform[4];
        Transform smallOven, smallFire, sideLoaf, heldTable;
        Material paperGhost;
        int seated=-1, layout=-1, bouncing=-1, lifted=-1;
        readonly VisitorRig[] diners=new VisitorRig[2];
        float landing;
        bool showedPlan;
        public int VisibleTables => Mathf.Max(0,seated);
        internal bool Auxiliary => smallOven.gameObject.activeSelf;
        public static Vector3 Seat(int slot) => World(-3.63f+1.59f*slot,0,3.53f);
        public Vector2 SeatPoint(int slot) => Camera.WorldToScreenPoint(Seat(slot)+Vector3.up*.31f);
        const float TableScale=.65f;

        readonly MeshFilter[] tabletops=new MeshFilter[4];
        readonly Mesh[] runners=new Mesh[4];
        readonly Transform[,] settings=new Transform[4,3];
        readonly Transform[] ends=new Transform[3];
        internal WindowStyle ShownStyle { get; private set; }

        // Reuse the artist's checked linen. Keep the drawer, woodgrain and
        // darker folds on the same mesh and share the dye across all seats.
        Mesh Dye(Mesh source,Color colour)
        {
            var surface=Object.Instantiate(source);
            fitted.Add(surface);
            var points=surface.vertices;
            var tint=surface.colors;
            for (int j=0;j<tint.Length;j++)
            {
                var p=points[j];
                if (p.x<2.78f || p.x>3.34f || p.y<.56f && p.z<1.04f) continue;
                if (tint[j].r>tint[j].g*1.68f) tint[j]=Color.Lerp(tint[j],colour.linear,.84f);
            }
            surface.colors=tint;
            return surface;
        }

        void DressTable(WorkshopArt art,int i,Transform table)
        {
            var plain=settings[i,0]=Anchor("Everyday linen",table);
            var flowers=settings[i,1]=Anchor("Flower stand",table);
            var tea=settings[i,2]=Anchor("Afternoon tea",table);
            if (i%2==1) Prop(art.pot,-.68f,.577f,-.33f,.52f,31).SetParent(plain,true);
            if (i==3) Prop(art.furniture[1],-.19f,.63f,.1f,.52f,23).SetParent(plain,true);
            Prop(i%2==0 ? art.sunflowers : art.pot,-.65f,.58f,-.25f,.78f,14+i*17).SetParent(flowers,true);
            Prop(art.furniture[i%2==0 ? 2 : 1],-.61f,.58f,-.21f,.69f,24-i*12).SetParent(tea,true);
        }

        void EndCaps(WorkshopArt art)
        {
            var flowers=ends[1]=Anchor("Cut flowers",Root);
            Prop(art.roseBush,-4.75f,0,3.62f,1.14f,19).SetParent(flowers,true);
            Prop(art.topiary,2.37f,0,3.76f,1.34f,-7).SetParent(flowers,true);
            var tea=ends[2]=Anchor("Jam and milk",Root);
            Prop(art.furniture[3],-4.83f,0,3.56f,1.39f,48).SetParent(tea,true);
            var bottles=Prop(art.furniture[5],2.36f,-.18f,3.62f,1.25f,-15);
            LiftMilkCrate(bottles);
            bottles.SetParent(tea,true);
        }

        void SetStyle(WindowStyle style)
        {
            ShownStyle=style;
            int shown=(int)style;
            for (int k=1;k<=2;k++) ends[k].gameObject.SetActive(k==shown);
            for (int i=0;i<4;i++)
            {
                tabletops[i].sharedMesh=runners[shown==0 ? 1-i%2 : shown+1];
                for (int k=0;k<3;k++) settings[i,k].gameObject.SetActive(k==shown);
            }
        }

        void PlaceTables(WorkshopArt art,MeshFilter counter)
        {
            var transparent=Shader.Find("Sprites/Default");
            paperGhost=new Material(transparent) { name="Furnishing preview",color=art.theme.Tint(Pigment.Cream100,.17f) };
            // The stool, checked linen and drawer belong to the same artist's mesh.
            // Separate them from the bowl, spoon and tall jars of the working island.
            var oak=Object.Instantiate(counter.sharedMesh);
            fitted.Add(oak);
            Keep(oak,(a,b,c)=>Mathf.Max(a.y,Mathf.Max(b.y,c.y))<=.574f);
            runners[0]=oak;
            runners[1]=Dye(oak,art.theme[Pigment.Mint500]);
            runners[2]=Dye(oak,art.theme[Pigment.Berry500]);
            runners[3]=Dye(oak,art.theme[Pigment.Sky400]);
            EndCaps(art);
            Transform Top(Transform t,bool silhouette)
            {
                var model=Object.Instantiate(counter,t,false);
                model.name="Linen and oak";
                model.sharedMesh=oak;
                model.transform.localPosition=-new Vector3(2.485f,0,.35f);
                if (silhouette) model.GetComponent<MeshRenderer>().sharedMaterial=paperGhost;
                return model.transform;
            }
            for (int i=0;i<4;i++)
            {
                var table=tables[i]=Anchor("Window table "+(i+1),Root);
                tabletops[i]=Top(table,false).GetComponent<MeshFilter>();
                DressTable(art,i,table);
                var treat=Item(i==0 ? "MilkRoll" : i==1 ? "Crescent" : i==2 ? "BerryTart" : "Tray");
                treat.SetParent(table,false);
                treat.localPosition=new Vector3(.13f,.602f,.085f);
                treat.localScale=Vector3.one*(i==3 ? 1f : 1.7f);
                treat.localRotation=Quaternion.Euler(0,19-i*27,0);
                if (i%2==0)
                {
                    var guest=Prop(art.visitors[i],.74f,.216f,.02f,1.06f,i==0 ? -36 : -10);
                    guest.SetParent(table,true);
                    diners[i/2]=new VisitorRig(this,guest);
                }
                table.localScale=Vector3.one*TableScale;
                table.rotation=Quaternion.Euler(0,(i%2==0 ? -1 : 1)*5,0);

                var future=covers[i]=Anchor("Window seat preview",Root);
                Top(future,true);
                future.localScale=table.localScale;
                future.position=Seat(i);
            }
            heldTable=Anchor("Lifted table",Root);
            Top(heldTable,true);
            heldTable.localScale=Vector3.one*.72f;
            heldTable.gameObject.SetActive(false);
        }

        void SecondHearth(MeshFilter source)
        {
            if (!smallOven)
            {
                smallOven=Anchor("Pastry oven",Root);
                smallOven.position=World(WingX(0),0,-2.14f);
                smallOven.localScale=Vector3.one*.68f;
                sideLoaf=Item("Crescent");
                sideLoaf.SetParent(smallOven,false);
                sideLoaf.localPosition=new Vector3(0,.595f,.91f);
                sideLoaf.localScale=Vector3.one*1.46f;
            }
            var piece=Object.Instantiate(source,smallOven,false);
            piece.transform.localPosition=-World(BakerPath.HearthX,0,-1.96f);
            if (source.name=="Fire")
            {
                smallFire=piece.transform;
                smallFire.name="Fire";
            }
        }

        internal void LiftTable(int index,Vector2 pixel)
        {
            if (lifted!=index)
            {
                if (lifted>=0 && lifted<seated) tables[lifted].gameObject.SetActive(true);
                lifted=index;
                if (lifted>=0) tables[lifted].gameObject.SetActive(false);
            }
            heldTable.gameObject.SetActive(index>=0);
            if (index<0) return;
            var ray=Camera.ScreenPointToRay(pixel);
            var plane=new Plane(Vector3.up,-.25f);
            if (plane.Raycast(ray,out float distance)) heldTable.position=ray.GetPoint(distance);
        }

        internal void LandTable(int index)
        {
            bouncing=index;
            landing=0;
        }

        void AnimateSeats(BakeryBusiness s,float seconds,float dt)
        {
            for (int i=0;i<diners.Length && i*2<seated;i++)
            {
                float t=seconds+i*1.9f;
                float taste=.5f+.5f*Mathf.Cos(t*2.24f);
                diners[i].Draw(t,0,.41f+.34f*Mathf.Sin(t*1.07f),0,
                    s.Customer==BuyerStep.Leaving && s.LastSale!=Bread.None ? taste : 0,.16f+.76f*taste*taste);
            }
            var job=s.SideBatch;
            if (Auxiliary)
            {
                smallFire.gameObject.SetActive(!job.Empty);
                sideLoaf.gameObject.SetActive(!job.Empty);
            }
            if (bouncing<0 || bouncing>=seated) return;
            landing=Mathf.Min(1,landing+dt/.37f);
            float bounce=Mathf.Sin(landing*2*Mathf.PI)*(1-landing);
            var table=tables[bouncing];
            table.localScale=TableScale*new Vector3(1-.069f*bounce,1+.19f*bounce,1-.069f*bounce);
            if (landing>=1) bouncing=-1;
        }

        bool FitSeats(BakeryBusiness s,WindowStyle style)
        {
            bool stove=s.Owns(FitOut.SideOven);
            bool plan=s.Continuous && s.Tables==2 && s.Project(FitOut.Tables).Preview &&
                s.InspectCounter().Project==FitOut.Tables;
            int count=s.Continuous ? s.Tables : 0;
            if (ShownStyle==style && count==seated && layout==s.TableLayout && showedPlan==plan && stove==Auxiliary) return false;
            if (seated<0 || ShownStyle!=style) SetStyle(style);
            smallOven.gameObject.SetActive(stove);
            extensions[0].GetChild(0).gameObject.SetActive(!stove);
            seated=count;
            layout=s.TableLayout;
            showedPlan=plan;
            for (int i=0;i<4;i++)
            {
                tables[i].gameObject.SetActive(i<count && lifted!=i);
                tables[i].localScale=Vector3.one*TableScale;
                int id=s.TableAt(i);
                if (id>=0) tables[id].position=Seat(i);
                covers[i].gameObject.SetActive(plan && id<0);
            }
            return true;
        }
    }
}
