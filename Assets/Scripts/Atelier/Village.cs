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
        readonly Transform[] walkers=new Transform[VillageSquare.Residents];
        readonly VillageCat[] neighbours=new VillageCat[VillageSquare.Residents];
        readonly Dictionary<Texture,Material> outdoor=new Dictionary<Texture,Material>();
        readonly List<Material> breezes=new List<Material>();
        VillageFootprints footprints;
        VillageDetails details;
        readonly VillageCamera stroll=new VillageCamera();
        TownControls gestures;
        Material square;
        TownShade shade;
        int built=-1;
        bool exploring, still;
        float riverTime;
        static readonly float[] Stature={ 1.72f,1.56f,VillageFooting.Size,1.61f,1.53f,1.44f };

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

        Material Pencil(string model,Texture texture,bool cat=false)
        {
            if (outdoor.TryGetValue(texture,out var paint)) return paint;
            paint=new Material(streetArt.villagePencil) { name=model,mainTexture=texture };
            paint.SetTexture("_Paper",streetArt.stationery);
            if (cat) paint.SetFloat("_Fur",1);
            for (int i=0;i<VillageSquare.Shops.Count;i++)
                if (model==VillageSquare.Shops[i].Model) paint.SetFloat("_Roof",i+1);
            for (int i=0;i<VillageSquare.BeforeOpening.Count;i++)
                if (model==VillageSquare.BeforeOpening[i].Model) paint.SetFloat("_Roof",-(i+2));
            if (model==VillageSquare.Bridge) paint.SetFloat("_Bridge",1);
            if (model=="hamlet_garden_fountain")
            {
                paint.SetFloat("_Water",1);
                breezes.Add(paint);
            }
            if (model=="ground_cherry_tree")
            {
                paint.SetTexture("_Blossom",streetArt.blossom.texture);
                paint.SetFloat("_Cherry",1);
            }
            if (model=="ground_cherry_tree" || model=="ground_pine_trees" ||
                model=="ground_flower_hedge" || model=="ground_rose_shrub")
            {
                paint.SetFloat("_Flex",model=="ground_pine_trees" ? .52f : 1);
                breezes.Add(paint);
            }
            outdoor.Add(texture,paint);
            return paint;
        }

        // Remove the meadow discs modelled under the original ornaments by
        // seating their roots, not the bottom of the discs, at ground level.
        static float Foundation(string model)
        {
            switch (model)
            {
                case "ground_pine_trees": case "ground_cherry_tree":
                case "ground_gazebo": case "ground_mailbox": case "ground_rose_bush":
                case "ground_rose_shrub": case "ground_flower_hedge":
                case "farm_flower_barrow": return .125f;
                case "park_picnic_set": case "ground_market_stall": return .13f;
                case "hamlet_green_roof_bakery": return .065f;
                default: return .02f;
            }
        }

        MeshRenderer Landmark(Transform parent,VillageSquare.Piece piece,Mesh mesh,Texture texture)
        {
            var item=Outdoor(parent,piece.Model,mesh,Pencil(piece.Model,texture));
            // Some imported models are two units tall and pivot at the waist.
            // Set every foot and door on the lane, independent of the GLB root.
            var b=mesh.bounds;
            float size=piece.Size/Mathf.Max(b.size.x,b.size.y,b.size.z);
            var facing=Quaternion.Euler(0,-piece.Turn,0);
            var foot=new Vector3(b.center.x,b.min.y,b.center.z);
            float y=piece.Model==VillageSquare.Bridge ? VillageSquare.BridgeFoot : -Foundation(piece.Model)*piece.Size;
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
            gestures=new TownControls(stroll,point=>Greet(new Vector2(point.x,Screen.height-point.y)));
            square=new Material(art.villageGround) { name="Fountain square", mainTexture=art.square };
            square.SetTexture("_Paper",art.stationery);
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
                // Moving blades cast their own shadow with the residents.
                return Landmark(piece.Model==VillageSquare.Windmill ? streets : blocks,
                    piece,art.village[n],art.villagePaints[n]);
            }
            for(int i=0;i<storefronts.Length;i++)
                storefronts[i]=Landmark(blocks,VillageSquare.Shops[i],art.shops[i],art.shopPaints[i]);
            for(int i=0;i<gardens.Length;i++) gardens[i]=Place(VillageSquare.BeforeOpening[i]);
            Material deck=null;
            SkinnedMeshRenderer mill=null;
            foreach (var piece in VillageSquare.Surroundings)
            {
                var prop=Place(piece);
                if (piece.Model==VillageSquare.Bridge) deck=prop.sharedMaterial;
                if (piece.Model==VillageSquare.Windmill) mill=Mill(prop);
            }
            foreach (var piece in VillageSquare.Fixtures)
            {
                var source=piece.Model switch
                {
                    "hamlet_street_lamp" => art.gardenLight,
                    "hamlet_cookie_clock_tower" => art.stationClock,
                    "ground_market_stall" => art.marketStall,
                    "hamlet_garden_fountain" => art.gardenFountain,
                    _ => throw new System.InvalidOperationException("Missing village model "+piece.Model)
                };
                var filter=source.GetComponentInChildren<MeshFilter>(true);
                var material=filter.GetComponent<MeshRenderer>().sharedMaterial;
                Landmark(blocks,piece,filter.sharedMesh,WorkshopArt.Paint(material));
            }
            shade=new TownShade(art.villageGround,square,blocks.GetComponentsInChildren<MeshFilter>(),StreetZ,32);
            for(int i=0;i<walkers.Length;i++)
            {
                var walker=Prop(art.residents[i],0,0,StreetZ,Stature[i],0);
                walker.SetParent(streets,true);
                walkers[i]=walker;
                var texture=walker.GetComponentInChildren<MeshRenderer>().sharedMaterial.mainTexture;
                neighbours[i]=new VillageCat(this,i,walker,Pencil(walker.name,texture,true),Stature[i]);
            }
            footprints=new VillageFootprints(Camera,square,deck,neighbours,mill);
            details=new VillageDetails(this);
        }

        internal System.Action<int> Greeted;
        internal float GreetingRadius { get; set; }=28;
        public bool Greet(Vector2 pixel)
        {
            if (!streets || !streets.gameObject.activeSelf || still) return false;
            int target=-1;
            float best=float.PositiveInfinity;
            for (int i=0;i<walkers.Length;i++)
            {
                Vector2 centre=Camera.WorldToScreenPoint(walkers[i].position+Vector3.up*(Stature[i]*.52f));
                float d=(pixel-centre).sqrMagnitude;
                float reach=Mathf.Max(GreetingRadius,Stature[i]*stroll.Pixels*.52f);
                if (d<best && d<=reach*reach) { target=i; best=d; }
            }
            if (target<0) return false;
            neighbours[target].Greet(riverTime);
            Greeted?.Invoke(target);
            return true;
        }

        MeshRenderer Location(int id) => id<=built ? storefronts[id] : gardens[id-1];
        public Vector2 Door(int id)
        {
            var bounds=Location(id).bounds;
            var entrance=bounds.center;
            entrance.y-=bounds.extents.y*.37f;
            return Camera.WorldToScreenPoint(entrance);
        }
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
            // The red roof leaves the bakery door and the baker's head free.
            // Both branch labels sit on the grass south of the pedestrian lane.
            return Camera.WorldToScreenPoint(id==0 ? World(0,3.24f,StreetZ-5.14f) :
                World(site.X,0,StreetZ+2.85f));
        }

        void DrawVillage(float dt)
        {
            if (!still) riverTime+=dt;
            square.SetFloat(ClockId,riverTime);
            sails.localRotation=Quaternion.AngleAxis(22*riverTime+4*Mathf.Sin(riverTime*1.3f),Shaft);
            foreach (var paint in breezes) paint.SetFloat(ClockId,riverTime);
            for(int i=0;i<walkers.Length;i++)
            {
                var at=VillageSquare.Walk(i,riverTime);
                float deck=VillageSquare.Deck(at.Z);
                walkers[i].localPosition=World(at.X,deck,at.Z);
                walkers[i].localRotation=Quaternion.Euler(0,at.Yaw,0);
                neighbours[i].Draw(at,riverTime);
            }
            details.Draw(riverTime);
        }

        public void PanVillage(float dt) => gestures?.Poll(dt);
        public void StopPanning() => gestures?.Cancel();

        public void Street(bool show,bool walk,Rect safe,float width,float height,float dt,bool isolated)
        {
            if (!show)
            {
                if (streets && streets.gameObject.activeSelf)
                {
                    StopPanning();
                    footprints.Active(false);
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
            footprints.Active(true);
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
            footprints?.Dispose();
            details?.Dispose();
            shade?.Dispose();
            if (square) Release(square);
            foreach (var paint in outdoor.Values) Release(paint);
        }
    }
}
