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

        void PlaceTables(WorkshopArt art,MeshFilter counter)
        {
            var transparent=Shader.Find("Sprites/Default");
            paperGhost=new Material(transparent) { name="Furnishing preview",color=art.theme.Tint(Pigment.Cream100,.17f) };
            // The stool, checked linen and drawer belong to the same artist's mesh.
            // Separate them from the bowl, spoon and tall jars of the working island.
            var oak=Object.Instantiate(counter.sharedMesh);
            fitted.Add(oak);
            Keep(oak,(a,b,c)=>Mathf.Max(a.y,Mathf.Max(b.y,c.y))<=.574f);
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
                var wood=Top(table,false);
                if (i%2==0)
                {
                    // A second linen colour sampled from the village stationery.
                    var surface=Furnishing(wood.GetComponent<MeshFilter>());
                    var points=surface.vertices;
                    var tint=surface.colors;
                    var mint=((Color)art.theme[Pigment.Mint500]).linear;
                    for (int j=0;j<tint.Length;j++)
                    {
                        var p=points[j];
                        if (p.x<2.78f || p.x>3.34f || p.y<.56f && p.z<1.04f) continue;
                        if (tint[j].r>tint[j].g*1.68f)
                            tint[j]=Color.Lerp(tint[j],mint,.84f);
                    }
                    surface.colors=tint;
                }
                var treat=Item(i==0 ? "MilkRoll" : i==1 ? "Crescent" : i==2 ? "BerryTart" : "Tray");
                treat.SetParent(table,false);
                treat.localPosition=new Vector3(.13f,.602f,.085f);
                treat.localScale=Vector3.one*(i==3 ? 1f : 1.7f);
                treat.localRotation=Quaternion.Euler(0,19-i*27,0);
                if (i==3)
                {
                    var dome=Prop(art.furniture[1],-.19f,.63f,.1f,.52f,23);
                    dome.SetParent(table,true);
                }
                if (i%2==0)
                {
                    var guest=Prop(art.visitors[i],.74f,.216f,.02f,1.03f,-43);
                    guest.SetParent(table,true);
                    diners[i/2]=new VisitorRig(this,guest);
                }
                else
                {
                    var flowers=Prop(art.pot,-.68f,.577f,-.33f,.52f,31);
                    flowers.SetParent(table,true);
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

        bool FitSeats(BakeryBusiness s)
        {
            bool stove=s.Owns(FitOut.SideOven);
            bool plan=s.Continuous && s.Tables==2 && s.Project(FitOut.Tables).Preview;
            int count=s.Continuous ? s.Tables : 0;
            if (count==seated && layout==s.TableLayout && showedPlan==plan && stove==Auxiliary) return false;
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
