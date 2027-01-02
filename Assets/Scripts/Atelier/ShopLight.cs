using UnityEngine;
using UnityEngine.Rendering;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        // The shop rearranges pieces authored together for the original side view. Only
        // instances of those meshes are changed. Rush still sees the unmodified glTF.
        readonly System.Collections.Generic.List<Mesh> fitted = new System.Collections.Generic.List<Mesh>();
        RenderTexture sunlight;
        static readonly int SunId = Shader.PropertyToID("_Sun");
        Transform[] fixedPieces;

        Mesh Furnishing(MeshFilter part)
        {
            Mesh copy = Object.Instantiate(part.sharedMesh);
            copy.name = part.sharedMesh.name;
            part.sharedMesh = copy;
            fitted.Add(copy);
            return copy;
        }

        void Parquet(MeshFilter part)
        {
            Mesh wood = Furnishing(part);
            var paint = wood.colors;
            var vertices = wood.vertices;
            // The old locations of the island, counter and cupboards were baked into
            // the top surfaces. Recover the oak colour from unobscured vertices of
            // each board, preserving the bevels, nails and seams.
            for (int i=0; i<paint.Length; i++)
            {
                var pos = vertices[i];
                if (pos.y > -.0001f || pos.y < -.004f) continue;
                var pigment = paint[i];
                var open = Mathf.Clamp01((pigment.r-.68f)*4.1f);
                var grain = Mathf.Lerp(.9f,1.05f,open);
                var oak = new Color(.826f,.492f,.257f)*grain;
                if (pos.y<-.002f) oak *= .813f;
                paint[i]=Color.Lerp(oak,pigment,.22f*open);
                paint[i].a=1;
            }
            wood.colors = paint;
            // Finish every staggered board flush against the cutaway. Leaving the
            // imported offcuts outside the walls shows long strips over the lawn
            // when the player zooms out. Keep the artist's bevels inside the room.
            for (int i=0;i<vertices.Length;i++)
            {
                var v=vertices[i];
                v.x=Mathf.Clamp(v.x,-5.57f,5.92f);
                v.z=Mathf.Clamp(v.z,-1.73f,2.429f);
                vertices[i]=v;
            }
            wood.vertices=vertices;
            wood.RecalculateBounds();
        }

        void WidenAisle(MeshFilter part)
        {
            // Leave a shoulder's width beyond the baker's westernmost centre.
            // Only the left jamb and the adjoining end of the back boards move.
            var panelling=Furnishing(part);
            var vertices=panelling.vertices;
            for (int i=0;i<vertices.Length;i++)
                vertices[i].x+=.75f*Mathf.InverseLerp(4.45f,5.13f,vertices[i].x);
            panelling.vertices=vertices;
            panelling.RecalculateBounds();
            wall=panelling;
            originalWalls=vertices;
        }

        void PantryShelf(MeshFilter shelf)
        {
            // Use the real dresser doors, turned knobs and woodwork. The original
            // pots above 0.882 and the corner bouquets are separate mesh islands.
            Mesh wood = Furnishing(shelf);
            bool Cupboard(Vector3 p) => p.x>0 && p.z < -1 && p.y <= .883f;
            Keep(wood, (a,b,c) => Cupboard(a) && Cupboard(b) && Cupboard(c));
            var t = shelf.transform;
            t.localScale=new Vector3(1.37f,PantryTop/.882f,1.11f);
            t.localPosition=World(ShopFloor.Milk+3.26f*t.localScale.x,0,ShopFloor.Bins-.02f+2.26f*t.localScale.z);
        }

        static void Keep(Mesh mesh, System.Func<Vector3,Vector3,Vector3,bool> visible)
        {
            var vertices=mesh.vertices;
            var faces=mesh.triangles;
            int count=0;
            for(int i=0;i<faces.Length;i+=3)
            {
                int a=faces[i], b=faces[i+1], c=faces[i+2];
                if(!visible(vertices[a],vertices[b],vertices[c])) continue;
                faces[count++]=a;
                faces[count++]=b;
                faces[count++]=c;
            }
            mesh.SetTriangles(faces,0,count,0);
        }

        // Move the two hand-painted eggs and their red ceramic dish from Bakehouse.glb
        // to the supply shelf. The islands sit clear of the cloth, jar and worktop.
        void EggDish(MeshFilter table)
        {
            var dish=Object.Instantiate(table,Root,false);
            dish.name="Pantry eggs";
            bool Dish(Vector3 p) => p.x>2.2f && p.x<2.64f && p.z>.31f && p.z<.73f && p.y>.56f;
            bool Plate(Vector3 a,Vector3 b,Vector3 c) => Dish(a) && Dish(b) && Dish(c);
            var china=Furnishing(dish);
            Keep(china,Plate);
            var wood=Furnishing(table);
            Keep(wood,(a,b,c)=>!Plate(a,b,c));
            // The old plate also cast a baked shadow into the worktop.
            var positions=wood.vertices;
            var paint=wood.colors;
            for (int i=0; i<positions.Length; i++)
            {
                var p=positions[i];
                if (Mathf.Abs(p.y-.559f)>.0004f || Mathf.Abs(p.x-2.421f)>.26f || Mathf.Abs(p.z-.521f)>.24f) continue;
                paint[i]=Color.Lerp(new Color(.94f,.59f,.259f),paint[i],.075f);
            }
            wood.colors=paint;
            const float width=2.05f;
            var swivel=Quaternion.Euler(0,-18,0);
            dish.transform.localScale=Vector3.one*width;
            dish.transform.SetPositionAndRotation(World(ShopFloor.Egg,PantryTop,ShopFloor.Bins)
                -swivel*new Vector3(2.421f,.562f,.521f)*width,swivel);
        }

        void MilkCrate(GameObject source)
        {
            // Lift the crate off its outdoor plinth. The grass and daisies in the
            // source mesh belong in the garden, not on the counter.
            var crate=Prop(source,ShopFloor.Milk,PantryTop-.247f,ShopFloor.Bins,1.72f,-5);
            LiftMilkCrate(crate);
            FixedBackdrop(crate);
        }

        void LiftMilkCrate(Transform crate)
        {
            var milk = Furnishing(crate.GetComponentInChildren<MeshFilter>());
            bool Bottle(Vector3 p) => Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z)) < .297f && p.y>.132f;
            Keep(milk, (a,b,c) => Bottle(a) && Bottle(b) && Bottle(c));
        }

        const int GardenLayer=28;
        internal const int GardenMask=1<<GardenLayer;

        // Only stationary, opaque pieces well outside the hearth light can
        // share the colour and depth of the planted border. Tag renderers
        // after making any movable copies, never the shared prefab.
        static void FixedBackdrop(Transform piece)
        {
            foreach (var r in piece.GetComponentsInChildren<MeshRenderer>()) r.gameObject.layer=GardenLayer;
        }

        void Garden(WorkshopArt art,Transform lawn)
        {
            var garden=Anchor("Outside the kitchen",Root);
            lawn.SetParent(garden,true);
            westGarden=Anchor("Orchard",garden);
            void East(GameObject source,float x,float y,float z,float size,float angle) =>
                Prop(source,x,y,z,size,angle).SetParent(garden,true);
            void West(GameObject source,float x,float y,float z,float size,float angle) =>
                Prop(source,x,y,z,size,angle).SetParent(westGarden,true);
            // The sides of the cutaway are two small gardens, not more walkable aisles.
            West(art.cobble,-9.53f,-.61f,.43f,5.85f,8);
            East(art.cobble,8.52f,-.61f,-.6f,5.37f,-15);
            West(art.whiteFence,-6.66f,0,.38f,3.3f,90);
            East(art.whiteFence,6.07f,0,.80f,3.45f,-90);
            West(art.cherryTree,-7.81f,-.12f,-1.5f,4.96f,34);
            East(art.appleTree,7.86f,-.15f,-1.35f,4.8f,-24);
            West(art.flowerHedge,-7.24f,-.08f,-.34f,1.92f,32);
            East(art.roseBush,6.53f,-.04f,-.73f,1.93f,-30);
            West(art.vegetables,-7.25f,-.05f,1.62f,2.32f,23);
            East(art.bakeryPost,6.57f,.05f,1.82f,1.64f,-6);
            East(art.gardenLight,7.69f,.10f,1.12f,2.12f,-45);
            West(art.flowerBed,-7.63f,-.01f,3.39f,3.74f,12);
            West(art.topiary,-7.29f,0,3.68f,2.01f,-7);
            East(art.flowerHedge,6.84f,-.04f,3.13f,2.78f,36);
            East(art.cherryTree,8.68f,-.01f,4.24f,4.87f,9);
            FixedBackdrop(garden);
        }

        void CatchSunlight()
        {
            // Only fixed furnishings cast onto the planks. Moving paws use the
            // existing contact lighting. Rebuild on a refit or after GPU context loss.
            if (!sunlight)
            {
                sunlight = new RenderTexture(1024,512,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
                {
                    name="Morning shadows", filterMode=FilterMode.Trilinear,
                    wrapMode=TextureWrapMode.Clamp, useMipMap=true, autoGenerateMips=false
                };
            }
            if (!sunlight.IsCreated() && !sunlight.Create()) return;
            var stamp = new Material(shader);
            stamp.EnableKeyword("BAKE_SHADOW");
            using (var draw = new CommandBuffer { name="Window light on shop floor" })
            {
                draw.SetRenderTarget(sunlight);
                draw.ClearRenderTarget(false,true,Color.black);
                foreach (var piece in fixedPieces)
                {
                    if (!piece.gameObject.activeInHierarchy) continue;
                    var m = piece.GetComponent<MeshFilter>();
                    draw.DrawMesh(m.sharedMesh,piece.localToWorldMatrix,stamp);
                }
                draw.GenerateMips(sunlight);
                Graphics.ExecuteCommandBuffer(draw);
            }
            Release(stamp);
            foreach (var f in floor) f.sharedMaterial.SetTexture(SunId,sunlight);
        }
    }
}
