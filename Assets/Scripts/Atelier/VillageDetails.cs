using System.Collections.Generic;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        public void FrameGreetings(Rect safe,Vector2 buttons)
        {
            // Work in the camera plane, after the current pinch and pan. The
            // heart stays at the cat's depth, even as it clears a screen edge.
            for (int i=0;i<walkers.Length;i++)
            {
                var heart=details.Heart(i);
                if (!heart.enabled) continue;
                var p=Camera.WorldToScreenPoint(heart.transform.position);
                float pixels=stroll.Pixels;
                float radius=heart.sprite.bounds.extents.magnitude*heart.transform.lossyScale.x*pixels+1;
                float near=Mathf.InverseLerp(buttons.x-radius-.48f*pixels,buttons.x-radius,p.x);
                float limit=Mathf.SmoothStep(safe.yMax,buttons.y,near)-radius;
                float drop=Mathf.Max(0,p.y-limit);
                if (drop<=0) continue;
                // Tuck beside the ear when the top is crowded. Let it fade as
                // the head leaves the frame so it never sticks to the HUD.
                float side=Mathf.Min(2*drop,.63f*pixels);
                float fromLeft=(p.x-safe.xMin-radius)/pixels;
                p.x+=side*Mathf.SmoothStep(1,-1,fromLeft);
                p.y-=drop;
                heart.transform.position=Camera.ScreenToWorldPoint(p);
                var tint=heart.color;
                tint.a*=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.54f,.95f,drop/pixels));
                heart.color=tint;
            }
        }

        // The illustrations live in the same depth buffer as the models. A train
        // passes behind the roofs, and falling petals disappear behind branches.
        sealed class VillageDetails
        {
            readonly BakehouseView room;
            readonly List<Sprite> pieces=new List<Sprite>();
            readonly List<Transform> ribbons=new List<Transform>();
            readonly List<SpriteRenderer> petals=new List<SpriteRenderer>();
            readonly List<Vector3> trees=new List<Vector3>();
            readonly List<SpriteRenderer> steam=new List<SpriteRenderer>();
            readonly Transform engine, carriage, flag;
            readonly Transform[] signs=new Transform[2];
            readonly SpriteRenderer[] hearts=new SpriteRenderer[VillageSquare.Residents];
            public SpriteRenderer Heart(int id) => hearts[id];
            static readonly Quaternion Front=Quaternion.Euler(VillageCamera.Pitch,180,0);

            // Atlas coordinates are measured from the upper left of each
            // original page. Leave the old Story and Sticker importers intact.
            Sprite Cut(Texture2D sheet,int x,int y,int w,int h,float pivotX=.5f,float pivotY=.5f)
            {
                var region=new Rect(x,sheet.height-y-h,w,h);
                var piece=Sprite.Create(sheet,region,new Vector2(pivotX,pivotY),100,0,SpriteMeshType.FullRect);
                pieces.Add(piece);
                return piece;
            }

            SpriteRenderer Place(Sprite sprite,string name,float width,Vector3 position,int order=0)
            {
                var item=room.Flat(sprite,name);
                item.SetParent(room.streets,false);
                item.localRotation=Front;
                item.localPosition=position;
                item.localScale=Vector3.one*(width*sprite.pixelsPerUnit/sprite.rect.width);
                var drawing=item.GetComponent<SpriteRenderer>();
                drawing.sortingOrder=order;
                return drawing;
            }

            public VillageDetails(BakehouseView room)
            {
                this.room=room;
                var art=room.streetArt;
                var station=art.station;
                var tracks=Cut(station,29,535,1478,166);
                const float rail=VillageSquare.Railway;
                for (int i=-2;i<=2;i++)
                {
                    var track=Place(tracks,"Sleepers",7.23f,World(7.22f*i,.03f,rail),-5);
                    track.transform.localRotation=Quaternion.Euler(90,180,0);
                }
                engine=Place(Cut(station,138,14,632,505,.5f,.025f),"Flower express",
                    2.39f,Vector3.zero,-3).transform;
                carriage=Place(Cut(station,832,31,558,480,.5f,.025f),"Carriage",
                    2.11f,Vector3.zero,-3).transform;
                engine.localRotation=carriage.localRotation=Quaternion.Euler(12,180,0);

                var pennants=Cut(station,37,718,1461,295,.5f,.84f);
                ribbons.Add(Place(pennants,"West garland",2.38f,World(-2.57f,1.77f,-1.5f)).transform);
                ribbons.Add(Place(pennants,"East garland",2.45f,World(2.53f,1.79f,-1.55f)).transform);
                ribbons.Add(Place(pennants,"Flower arch garland",2.69f,World(8.83f,2.13f,-.91f)).transform);
                var houses=art.storyHouses;
                var chimney=Cut(houses,150,41,34,31,.5f,0);
                Place(chimney,"Chimney",.54f,World(1.07f,3.33f,-4.61f));
                var puff=Cut(houses,156,12,44,29);
                for (int i=0;i<9;i++)
                    steam.Add(Place(puff,"Wood smoke",.58f,Vector3.zero,-1));
                flag=Place(Cut(houses,134,216,48,31,.13f,.04f),"Post flag",
                    .83f,World(-10.54f,3.42f,-2.63f)).transform;
                var loaves=Cut(art.storySigns,2,3,158,156,.12f,.86f);
                var macarons=Cut(art.storySigns,162,3,158,156,.12f,.86f);
                var pudding=Cut(art.storySigns,322,162,158,156,.12f,.86f);
                Place(loaves,"Bakery sign",.96f,World(-1.91f,2.54f,-3.25f));
                signs[0]=Place(macarons,"Station shop",.91f,World(-7.13f,2.28f,-.49f)).transform;
                signs[1]=Place(pudding,"Park shop",.91f,World(6.54f,2.27f,-.40f)).transform;

                var petal=Cut(art.storyProps,469,257,27,23);
                foreach (var piece in VillageSquare.Surroundings)
                {
                    if (piece.Model!="ground_cherry_tree") continue;
                    trees.Add(World(piece.X,piece.Size*.75f,piece.Z));
                    for (int i=0;i<4;i++)
                        petals.Add(Place(petal,"Petal",.16f+.023f*i,Vector3.zero,1));
                }
                for (int i=0;i<hearts.Length;i++)
                    hearts[i]=Place(art.greeting,"Hello",.52f,Vector3.zero,2);
            }

            public void Draw(float t)
            {
                float x=VillageSquare.Train(t);
                const float rail=VillageSquare.Railway;
                engine.localPosition=World(x,.052f,rail);
                carriage.localPosition=World(x+2.19f,.052f,rail);
                flag.localRotation=Front*Quaternion.Euler(0,19*Mathf.Sin(3.86f*t),5*Mathf.Sin(2.45f*t));
                for (int i=0;i<ribbons.Count;i++)
                {
                    float wind=Mathf.Sin(2.56f*t+.82f*i)+.38f*Mathf.Sin(4.14f*t+i);
                    ribbons[i].localRotation=Front*Quaternion.Euler(14+wind*16,3*wind,i==0 ? 7 : -6);
                }
                for (int i=0;i<signs.Length;i++)
                {
                    if (signs[i].gameObject.activeSelf!=(room.built>i))
                        signs[i].gameObject.SetActive(room.built>i);
                    signs[i].localRotation=Front*Quaternion.Euler(0,11*Mathf.Sin(t*2.63f+i),-4);
                }

                for (int i=0;i<steam.Count;i++)
                {
                    int source=i/3;
                    var ink=steam[i];
                    float u=Mathf.Repeat(t*(source==0 ? .52f : .35f)+i*.333333f,1);
                    // Each puff is left at the stack's former position. A new
                    // cycle never draws smoke across the entire length of track.
                    float earlier=t-u/.52f;
                    var at=source==0 ? World(VillageSquare.Train(earlier)-.40f,1.81f,rail-.30f) :
                        source==1 ? World(1.10f,3.87f,-4.66f) : World(-5.09f,3.11f,-2.25f);
                    float fade=VillageSquare.Wave(u,1)*.83f;
                    ink.enabled=source!=2 || room.built>0;
                    ink.color=new Color(1,1,1,fade);
                    ink.transform.localPosition=at+World(u*u*.94f,u*1.23f,0);
                    ink.transform.localScale=Vector3.one*(.71f+u*1.34f);
                }
                for (int i=0;i<petals.Count;i++)
                {
                    var leaf=petals[i];
                    float phase=Mathf.Repeat(t*(.176f+.011f*(i%4))+i*.761f,1);
                    float drift=.71f*Mathf.Sin(t*1.9f+i*5.8f);
                    Vector3 tree=trees[i/4];
                    leaf.transform.localPosition=tree+World(drift+phase*2.6f-.56f,-phase*tree.y,1.23f+.67f*Mathf.Cos(t+i));
                    leaf.transform.localRotation=Front*Quaternion.Euler(0,47*Mathf.Sin(t*3.26f+i),360*phase+i*21);
                    leaf.color=new Color(1,1,1,VillageSquare.Wave(phase,1));
                }
                for (int i=0;i<hearts.Length;i++)
                {
                    var heart=hearts[i];
                    float reply=room.neighbours[i].Reply;
                    heart.enabled=reply>0;
                    if (!heart.enabled) continue;
                    heart.color=new Color(1,1,1,reply);
                    heart.transform.localPosition=room.walkers[i].localPosition+
                        Vector3.up*(Stature[i]+.25f+.27f*reply)+Vector3.forward*.13f;
                    heart.transform.localRotation=Front*Quaternion.Euler(0,0,11*Mathf.Sin(6*t+i));
                }
            }

            public void Dispose()
            {
                foreach (var piece in pieces) Release(piece);
            }
        }
    }
}
