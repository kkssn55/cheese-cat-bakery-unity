using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        // One small square behind the shop camera, made on the first visit. It
        // shares Main's camera and store but never needs to unload the kitchen.
        const float StreetZ=60;
        Transform streets;
        readonly MeshRenderer[] storefronts=new MeshRenderer[3];
        readonly MeshRenderer[] gardens=new MeshRenderer[2];
        readonly Transform[] walkers=new Transform[3];
        readonly VisitorRig[] neighbours=new VisitorRig[3];
        readonly Dictionary<Texture2D,Material> outdoor=new Dictionary<Texture2D,Material>();
        readonly VillageCamera stroll=new VillageCamera();
        TownControls gestures;
        Material square;
        TownShade shade;
        int built=-1;
        bool exploring, still;
        float riverTime;
        static readonly int[] Passers = { Shader.PropertyToID("_Cat0"),Shader.PropertyToID("_Cat1"),Shader.PropertyToID("_Cat2") };

        MeshRenderer Outdoor(Transform parent, string name, Mesh mesh, Material paint)
        {
            var t=Anchor(name,parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var item=t.gameObject.AddComponent<MeshRenderer>();
            item.sharedMaterial=paint;
            item.shadowCastingMode=ShadowCastingMode.Off;
            item.receiveShadows=false;
            item.lightProbeUsage=LightProbeUsage.Off;
            item.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return item;
        }

        MeshRenderer Landmark(Transform parent,VillageSquare.Piece piece,Mesh mesh,Texture2D texture)
        {
            if (!outdoor.TryGetValue(texture,out var paint))
                outdoor.Add(texture,paint=new Material(shader) { name=piece.Model, mainTexture=texture });
            var item=Outdoor(parent,piece.Model,mesh,paint);
            // Some imported models are two units tall and pivot at the waist.
            // Set every foot and door on the lane, independent of the GLB root.
            var b=mesh.bounds;
            float size=piece.Size/Mathf.Max(b.size.x,b.size.y,b.size.z);
            var facing=Quaternion.Euler(0,-piece.Turn,0);
            var foot=new Vector3(b.center.x,b.min.y,b.center.z);
            // The miniature plinths have rounded undersides. Embed the bottom
            // two percent so the entire base rests on the grass.
            float y=piece.Model==VillageSquare.Bridge ? VillageSquare.BridgeFoot : -.02f*piece.Size;
            item.transform.localPosition=World(piece.X,y,piece.Z)-facing*foot*size;
            item.transform.localRotation=facing;
            item.transform.localScale=Vector3.one*size;
            return item;
        }

        void MakeStreet()
        {
            var art=streetArt;
            streets=Anchor("Riverside village",Root);
            streets.position=World(0,0,StreetZ);
            gestures=new TownControls(stroll);
            square=new Material(art.villageGround) { name="Fountain square", mainTexture=art.square };
            square.SetVector("_Square",new Vector4(VillageSquare.PixelX/1448,1-VillageSquare.PixelY/1086,
                -VillageSquare.Pixels/1448,-VillageSquare.Pixels/1086));
            var lawn=Outdoor(streets,"Meadow",art.village[0],square).transform;
            lawn.localScale=new Vector3(58,.067f,53);
            lawn.localPosition=Vector3.down*.026f;

            var blocks=Anchor("Banks and buildings",streets);
            var index=new Dictionary<string,int>();
            for(int i=1;i<art.village.Length;i++) index.Add(art.villagePaints[i].name,i);
            MeshRenderer Place(VillageSquare.Piece piece)
            {
                int n=index["town_"+piece.Model];
                return Landmark(blocks,piece,art.village[n],art.villagePaints[n]);
            }
            for(int i=0;i<storefronts.Length;i++)
                storefronts[i]=Landmark(blocks,VillageSquare.Shops[i],art.shops[i],art.shopPaints[i]);
            for(int i=0;i<gardens.Length;i++) gardens[i]=Place(VillageSquare.BeforeOpening[i]);
            foreach (var piece in VillageSquare.Surroundings) Place(piece);
            shade=new TownShade(art.villageGround,square,blocks.GetComponentsInChildren<MeshFilter>(),StreetZ,32);
            for(int i=0;i<walkers.Length;i++)
            {
                walkers[i]=Prop(art.visitors[i],0,0,StreetZ,1.08f,0);
                walkers[i].SetParent(streets,true);
                neighbours[i]=new VisitorRig(this,walkers[i]);
            }
        }

        MeshRenderer Location(int id) => id<=built ? storefronts[id] : gardens[id-1];
        public Vector2 Door(int id) => Camera.WorldToScreenPoint(Location(id).bounds.center);
        public int Destination(Vector2 pixel)
        {
            if (!streets || !streets.gameObject.activeSelf || exploring) return -1;
            var ray=Camera.ScreenPointToRay(pixel);
            for(int i=0;i<storefronts.Length;i++)
                if (Location(i).bounds.IntersectRay(ray)) return i;
            return -1;
        }

        public Vector2 Address(int id)
        {
            var site=VillageSquare.Shops[id];
            // Leave room for the cat at the fountain and the two passing walkers.
            return Camera.WorldToScreenPoint(World(site.X,0,StreetZ+(id==0 ? -2.93f : 1.77f)));
        }

        void DrawVillage(float dt)
        {
            if (!still) riverTime+=dt;
            square.SetFloat(ClockId,riverTime);
            for(int i=0;i<walkers.Length;i++)
            {
                var at=VillageSquare.Walk(i,riverTime);
                float deck=VillageSquare.Deck(at.Z);
                walkers[i].localPosition=World(at.X,deck,at.Z);
                walkers[i].localRotation=Quaternion.Euler(0,at.Yaw,0);
                neighbours[i].Draw(riverTime+i,at.Steps,.31f*(1-at.Pace),at.Pace,0,0);
                var p=walkers[i].position;
                square.SetVector(Passers[i],new Vector4(p.x,p.z,0,deck>0 ? 0 : 1));
            }
        }

        public void PanVillage(float dt) => gestures?.Poll(dt);
        public void StopPanning() => gestures?.Feed(0,default,default,0);

        public void Street(bool show,bool walk,Rect safe,float width,float height,float dt,bool isolated)
        {
            if (!show)
            {
                if (streets && streets.gameObject.activeSelf)
                {
                    StopPanning();
                    streets.gameObject.SetActive(false);
                }
                return;
            }
            bool opening=!streets || !streets.gameObject.activeSelf;
            if (!streets) MakeStreet();
            if (opening)
            {
                streets.gameObject.SetActive(true);
                still=!isolated && SystemMotion.Wanted(SystemMotion.Reduced(),PlayerPrefs.GetInt(TownEntry.ReducedKey,0)!=0);
            }
            if (opening || exploring!=walk)
            {
                StopPanning();
                exploring=walk;
                stroll.Home(walk);
            }
            bool changed=built!=sites;
            if (changed)
            {
                built=sites;
                for(int i=0;i<gardens.Length;i++)
                {
                    gardens[i].gameObject.SetActive(i>=built);
                    storefronts[i+1].gameObject.SetActive(i<built);
                }
            }
            shade.Refresh(changed);
            DrawVillage(dt);
            stroll.Fit(width,height,safe.center.x,height-safe.center.y,safe.width,safe.height);
            var rotation=Quaternion.Euler(VillageCamera.Pitch,180,0);
            var shift=new Vector3(width*.5f-safe.center.x,height*.5f-safe.center.y,0);
            var centre=World(stroll.X,0,StreetZ+stroll.Z)+rotation*shift/stroll.Pixels;
            Camera.orthographicSize=.5f*height/stroll.Pixels;
            Camera.transform.SetPositionAndRotation(centre+rotation*Vector3.back*19,rotation);
        }

        void ReleaseVillage()
        {
            shade?.Dispose();
            if (square) Release(square);
            foreach (var paint in outdoor.Values) Release(paint);
        }
    }
}
