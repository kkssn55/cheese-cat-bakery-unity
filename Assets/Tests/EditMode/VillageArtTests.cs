using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CheeseCat.Tests
{
    public sealed class VillageArtTests
    {
        [Test]
        public void InkIsBoundOnlyToVillageMeshesAndAllCoatsAreOriginal()
        {
            var art=WorkshopArt.Load();
            Assert.That(art.villagePencil.name,Is.EqualTo("CheeseCat/VillagePencil"));
            Assert.That(art.villagePencil.isSupported && art.villageGround.isSupported);
            Assert.That(ShaderUtil.ShaderHasError(art.villagePencil),Is.False);
            Assert.That(ShaderUtil.ShaderHasError(art.villageGround),Is.False);
            Assert.That(art.station.width,Is.EqualTo(1536));
            Assert.That(art.station.height,Is.EqualTo(1024));
            foreach (var colour in art.shopPaints)
            {
                Assert.That(colour.width,Is.EqualTo(1024));
                Assert.That(AssetDatabase.GetAssetPath(colour),Does.EndWith(".glb"));
            }
            Assert.That(art.residents.Length,Is.EqualTo(VillageSquare.Residents));
            Assert.That(art.residents.Distinct().Count(),Is.EqualTo(VillageSquare.Residents));
            Assert.That(art.residents[0],Is.SameAs(art.visitors[0]));
            Assert.That(art.residents[4],Is.SameAs(art.visitors[1]));
            var models=VillageSquare.Fixtures.Select(p=>"town_"+p.Model).Distinct();
            var sources=new[] { art.gardenFountain,art.marketStall,art.gardenLight,art.stationClock };
            Assert.That(sources.Select(item=>System.IO.Path.GetFileNameWithoutExtension(
                AssetDatabase.GetAssetPath(item))),Is.EquivalentTo(models));
            foreach (var item in sources.Concat(art.residents))
                Assert.That(item.GetComponentInChildren<MeshFilter>(true).sharedMesh.vertexCount,Is.GreaterThan(500));
        }

        [Test]
        public void OnlyTheGardenAndFixedKitchenPiecesShareTheBackdrop()
        {
            var art=WorkshopArt.Load();
            var parent=new GameObject("Kitchen border test");
            var lens=StreetCamera(parent);
            try
            {
                using (var room=new BakehouseView(art,parent.transform,lens,true))
                {
                    var border=room.Root.Find("Outside the kitchen");
                    var lawn=border.Find("Kitchen garden");
                    var orchard=border.Find("Orchard");
                    Assert.That(lawn && orchard);
                    int layer=lawn.gameObject.layer;
                    Assert.That(layer,Is.GreaterThan(0));
                    var pieces=border.GetComponentsInChildren<Renderer>(true);
                    Assert.That(pieces.Length,Is.GreaterThan(10));
                    Assert.That(pieces.All(r=>r is MeshRenderer && r.gameObject.layer==layer));
                    Assert.That(pieces.Any(r=>r.transform.IsChildOf(orchard)));
                    // The shop uses the same props for fixed shelves, movable
                    // tables and expansion wings. Match instances, not meshes.
                    var shell=room.Root.Find(art.shop.name);
                    var fixedNames=new[]{"KneadingTable","Door","Service","BackDresser","Wainscoting"};
                    var permanent=shell.GetComponentsInChildren<MeshRenderer>(true)
                        .Where(r=>fixedNames.Contains(r.name)).ToList();
                    Assert.That(permanent.Select(r=>r.name),Is.EquivalentTo(fixedNames));
                    // The panelling and orchard move with the number of bays.
                    // Restoring a smaller shop must also restore both extents.
                    var wall=permanent.Single(r=>r.name=="Wainscoting");
                    var shop=new BakeryBusiness();
                    shop.StartService();
                    var cutout=new Rect(59,21,734,372);
                    float original=0;
                    foreach (int level in new[]{0,1,2,0})
                    {
                        var book=shop.Snapshot();
                        book.floor=level;
                        Assert.That(BakeryBusiness.TryRestore(book,out var grown));
                        room.FitKitchen(grown,cutout,852,393,null,56,new Rect(59,80,734,250),new Vector2(100,56));
                        if (original==0) original=wall.bounds.size.x;
                        float extra=level*ShopFloor.WingWidth;
                        Assert.That(room.AddedWidth,Is.EqualTo(extra).Within(.001f));
                        Assert.That(wall.bounds.size.x,Is.EqualTo(original+extra).Within(.01f));
                        Assert.That(orchard.localPosition.x,Is.EqualTo(extra).Within(.001f));
                    }
                    foreach (var model in new[]{art.furniture[3],art.furniture[4],art.furniture[5],art.sunflowers,art.pot})
                    {
                        var pivot=room.Root.Cast<Transform>().Single(t=>t.name==model.name && t!=room.Pot);
                        var parts=pivot.GetComponentsInChildren<MeshRenderer>(true);
                        Assert.That(parts.Length,Is.Positive,model.name);
                        permanent.AddRange(parts);
                    }
                    // The garden and the exact static pieces above must exhaust
                    // the layer, even after residents and their street are loaded.
                    room.Street(true,false,new Rect(59,21,734,372),852,393,0,true);
                    var all=room.Root.GetComponentsInChildren<Renderer>(true);
                    Assert.That(all.Any(r=>r is SkinnedMeshRenderer));
                    Assert.That(all.Count(r=>r.name=="Linen and oak"),Is.GreaterThanOrEqualTo(4));
                    Assert.That(all.Where(r=>r.gameObject.layer==layer),Is.EquivalentTo(pieces.Concat(permanent)));
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void RealSkinnedPawsMoveInMeshSpaceAndTheSameStreetReopens()
        {
            var art=WorkshopArt.Load();
            var parent=new GameObject("Village skin test");
            var lens=StreetCamera(parent);
            var scratch=new Mesh();
            try
            {
                using (var room=new BakehouseView(art,parent.transform,lens,true))
                {
                    void Draw(float dt,bool show=true) =>
                        room.Street(show,false,new Rect(59,21,734,372),852,393,dt,true);
                    Draw(0);
                    var street=room.Root.Find("Riverside village");
                    var skins=street.GetComponentsInChildren<SkinnedMeshRenderer>()
                        .Where(s=>s.sharedMaterial.name!=VillageSquare.Windmill).ToArray();
                    Assert.That(skins.Length,Is.EqualTo(VillageSquare.Residents));
                    foreach (var skin in skins)
                    {
                        Assert.That(skin.bones.Length,Is.EqualTo(15));
                        Assert.That(skin.quality,Is.EqualTo(SkinQuality.Bone4));
                        Assert.That(skin.sharedMaterial.shader,Is.SameAs(art.villagePencil));
                        Assert.That(skin.sharedMesh.bindposes.Length,Is.EqualTo(skin.bones.Length));
                        Assert.That(skin.bones.Single(t=>t.name=="Paw L").parent.name,Is.EqualTo("Knee L"));
                        Assert.That(skin.bones.Single(t=>t.name=="Elbow R").parent.name,Is.EqualTo("Shoulder R"));
                        Assert.That(skin.bones.Single(t=>t.name=="Look").parent.name,Is.EqualTo("Chest"));
                        VerifyStitches(skin);
                    }
                    var source=art.residents[0].GetComponentInChildren<MeshFilter>(true).sharedMesh;
                    var cat=skins.Single(s=>s.sharedMaterial.name==art.residents[0].name);
                    Assert.That(cat.sharedMesh,Is.Not.SameAs(source));
                    var bones=cat.bones;
                    var weights=cat.sharedMesh.boneWeights;
                    SkinPositions(cat,scratch,out var start);
                    float lift=0, swing=0;
                    for (int frame=0;frame<54;frame++)
                    {
                        Draw(1f/24);
                        SkinPositions(cat,scratch,out var pose);
                        for (int i=0;i<weights.Length;i++)
                        {
                            string joint=bones[weights[i].boneIndex0].name;
                            float motion=Vector3.Distance(pose[i],start[i]);
                            if (joint=="Paw L" || joint=="Paw R") lift=Mathf.Max(lift,motion);
                            if (joint=="Elbow L" || joint=="Elbow R") swing=Mathf.Max(swing,motion);
                        }
                    }
                    Assert.That(lift,Is.GreaterThan(.025f));
                    Assert.That(swing,Is.GreaterThan(.025f));
                    Draw(0,false);
                    Assert.That(street.gameObject.activeSelf,Is.False);
                    Draw(0);
                    Assert.That(room.Root.Find("Riverside village"),Is.SameAs(street));
                    Assert.That(art.visitors[0].GetComponentInChildren<SkinnedMeshRenderer>(true),Is.Null);
                }
            }
            finally { Object.DestroyImmediate(scratch); Object.DestroyImmediate(parent); }
        }

        [Test]
        public void AReplyStaysBesideTheEarWhenPannedAgainstTheMapButton()
        {
            var art=WorkshopArt.Load();
            var parent=new GameObject("Crowded corner");
            var lens=StreetCamera(parent);
            var screen=new RenderTexture(667,375,0);
            lens.targetTexture=screen;
            lens.orthographic=true;
            try
            {
                using (var room=new BakehouseView(art,parent.transform,lens,true))
                {
                    var safe=new Rect(0,0,667,375);
                    var corner=new Vector2(415,317);
                    room.Street(true,true,safe,667,375,1.61f,true);
                    var heart=room.Root.Find("Riverside village").GetComponentsInChildren<SpriteRenderer>()
                        .Single(s=>s.sprite==art.greeting && s.enabled);
                    var original=heart.transform.position;
                    room.FrameGreetings(safe,corner);
                    Assert.That(heart.transform.position,Is.EqualTo(original));
                    // The upper edge would now be inside the button.
                    var crowded=new Vector3(467,corner.y-3,lens.WorldToScreenPoint(original).z);
                    heart.transform.position=lens.ScreenToWorldPoint(crowded);
                    room.FrameGreetings(safe,corner);
                    var at=lens.WorldToScreenPoint(heart.transform.position);
                    Assert.That(at.x,Is.LessThan(crowded.x-5));
                    Assert.That(at.z,Is.EqualTo(crowded.z).Within(.001f));
                    Assert.That(heart.color.a,Is.GreaterThan(.9f));
                    var bounds=heart.localBounds;
                    for (int i=0;i<4;i++)
                    {
                        var sign=new Vector3((i&1)==0 ? -1 : 1,(i&2)==0 ? -1 : 1,0);
                        var vertex=bounds.center+Vector3.Scale(bounds.extents,sign);
                        var p=lens.WorldToScreenPoint(heart.transform.TransformPoint(vertex));
                        Assert.That(p.y,Is.LessThan(corner.y));
                    }
                }
            }
            finally
            {
                lens.targetTexture=null;
                Object.DestroyImmediate(screen);
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void FourSailsTurnWithoutPullingTheDoorOrTheRoof()
        {
            var art=WorkshopArt.Load();
            var parent=new GameObject("Mill test");
            var lens=StreetCamera(parent);
            var scratch=new Mesh();
            try
            {
                using (var room=new BakehouseView(art,parent.transform,lens,true))
                {
                    void Draw(float dt) => room.Street(true,false,new Rect(0,0,852,393),852,393,dt,true);
                    Draw(0);
                    var mill=room.Root.Find("Riverside village/"+VillageSquare.Windmill);
                    var skin=mill.GetComponentInChildren<SkinnedMeshRenderer>();
                    Assert.That(skin.bones.Length,Is.EqualTo(2));
                    SkinPositions(skin,scratch,out var start);
                    Draw(2);
                    SkinPositions(skin,scratch,out var end);
                    var weights=skin.sharedMesh.boneWeights;
                    var blades=new int[4];
                    float wall=0;
                    var centre=skin.bones[1].localPosition;
                    for (int i=0;i<start.Length;i++)
                    {
                        var delta=start[i]-centre;
                        float movement=Vector3.Distance(start[i],end[i]);
                        if (weights[i].boneIndex0==0) wall=Mathf.Max(wall,movement);
                        else if (movement>.18f) blades[(delta.x>0 ? 1 : 0)+(delta.y>0 ? 2 : 0)]++;
                    }
                    TestContext.WriteLine($"Turning blade samples {string.Join("/",blades)}, wall motion {wall:F6}");
                    Assert.That(wall,Is.LessThan(.0001f));
                    Assert.That(blades.Min(),Is.GreaterThan(25));
                    // Only faces inside the axle may bridge moving and fixed wood.
                    var triangles=skin.sharedMesh.triangles;
                    for (int i=0;i<triangles.Length;i+=3)
                    {
                        int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                        int moving=weights[a].boneIndex0+weights[b].boneIndex0+weights[c].boneIndex0;
                        if (moving==0 || moving==3) continue;
                        for (int j=0;j<3;j++)
                            Assert.That(((Vector2)(start[triangles[i+j]]-centre)).magnitude,Is.LessThan(.12f));
                    }
                }
            }
            finally { Object.DestroyImmediate(scratch); Object.DestroyImmediate(parent); }
        }

        [Test]
        public void BothPawsLandOnTheActualPlanksInBothDirections()
        {
            var art=WorkshopArt.Load();
            var parent=new GameObject("Bridge crossing");
            var lens=StreetCamera(parent);
            var scratch=new Mesh();
            try
            {
                using (var room=new BakehouseView(art,parent.transform,lens,true))
                {
                    void Draw(float dt) =>
                        room.Street(true,false,new Rect(0,0,852,393),852,393,dt,true);
                    Draw(0);
                    var street=room.Root.Find("Riverside village");
                    var boards=street.GetComponentsInChildren<MeshFilter>().Single(f=>f.name==VillageSquare.Bridge);
                    Assert.That(Vector3.Dot(boards.transform.up,Vector3.up),Is.GreaterThan(.999f));
                    // Independently raycast the posed sole against the actual surface.
                    // The collider exists only in this test.
                    var wood=boards.gameObject.AddComponent<MeshCollider>();
                    wood.sharedMesh=boards.sharedMesh;
                    Physics.SyncTransforms();
                    const int id=VillageSquare.BridgeWalker;
                    var cat=street.GetComponentsInChildren<SkinnedMeshRenderer>()
                        .Single(s=>s.sharedMaterial.name==art.residents[id].name);
                    var rest=cat.sharedMesh.vertices;
                    var box=cat.sharedMesh.bounds;
                    var bones=cat.bones;
                    var weights=cat.sharedMesh.boneWeights;
                    var bind=cat.sharedMesh.bindposes;
                    var matrices=new Matrix4x4[bones.Length];
                    // The GLB has a scaled child under the walker. Apply the
                    // actual bind matrices once, directly into world space.
                    Vector3 Sole(int i)
                    {
                        BoneWeight w=weights[i];
                        Vector3 P(int j) => matrices[j].MultiplyPoint3x4(rest[i]);
                        return w.weight0*P(w.boneIndex0)+w.weight1*P(w.boneIndex1)+
                            w.weight2*P(w.boneIndex2)+w.weight3*P(w.boneIndex3);
                    }
                    float time=0, worst=0, skinError=0;
                    var contacts=new int[4];
                    var seen=new System.Collections.Generic.HashSet<int>();
                    for (int frame=0;frame<17*60;frame++)
                    {
                        float t=frame/60f;
                        var path=VillageSquare.Walk(id,t);
                        float step=path.Steps*12;
                        int index=Mathf.FloorToInt(step);
                        if (Mathf.Abs(path.Z-VillageSquare.Stream)>1.37f ||
                            Mathf.Abs(step-index-.5f)>.05f || !seen.Add(index)) continue;
                        Draw(t-time);
                        time=t;
                        SkinPositions(cat,scratch,out var posed);
                        for (int i=0;i<matrices.Length;i++) matrices[i]=bones[i].localToWorldMatrix*bind[i];
                        bool right=(index&1)!=0;
                        float gap=float.PositiveInfinity;
                        for (int i=0;i<rest.Length;i++)
                        {
                            if ((rest[i].x>box.center.x)!=right || rest[i].y>box.min.y+box.size.y*.045f) continue;
                            var p=cat.transform.TransformPoint(posed[i]);
                            skinError=Mathf.Max(skinError,Vector3.Distance(p,Sole(i)));
                            if (wood.Raycast(new Ray(p+Vector3.up,Vector3.down),out var hit,2))
                                gap=Mathf.Min(gap,p.y-hit.point.y);
                        }
                        worst=Mathf.Max(worst,Mathf.Abs(gap));
                        TestContext.WriteLine($"Board {index} z={path.Z:F3} gap={gap:F5}");
                        contacts[(right ? 1 : 0)+(path.Yaw>90 ? 2 : 0)]++;
                    }
                    Assert.That(contacts,Has.All.GreaterThanOrEqualTo(4));
                    TestContext.WriteLine($"Bridge sole contacts {contacts.Sum()}, greatest gap {worst:F5}");
                    TestContext.WriteLine($"BakeMesh and bind matrices differ by at most {skinError:F6}");
                    Assert.That(skinError,Is.LessThan(.0001f));
                    Assert.That(worst,Is.LessThanOrEqualTo(.032f));
                }
            }
            finally { Object.DestroyImmediate(scratch); Object.DestroyImmediate(parent); }
        }

        static void VerifyStitches(SkinnedMeshRenderer skin)
        {
            var mesh=skin.sharedMesh;
            var points=mesh.vertices;
            var weights=mesh.boneWeights;
            Assert.That(weights.Length,Is.EqualTo(points.Length));
            var seen=new System.Collections.Generic.Dictionary<Vector3,BoneWeight>();
            for (int i=0;i<points.Length;i++)
            {
                var w=weights[i];
                float sum=w.weight0+w.weight1+w.weight2+w.weight3;
                if (!(Mathf.Abs(sum-1)<.0001f && w.weight0>=w.weight1 &&
                    w.weight1>=w.weight2 && w.weight2>=w.weight3 && w.weight3>=0))
                    Assert.Fail($"Invalid influence on {mesh.name} at {i}");
                if (seen.TryGetValue(points[i],out var other) && !other.Equals(w))
                    Assert.Fail($"Split seam on {mesh.name} at {i}");
                seen[points[i]]=w;
            }
            Assert.That(seen.Count,Is.LessThan(points.Length));
        }

        // As in Main, moving the lens must never rotate the street.
        static Camera StreetCamera(GameObject parent)
        {
            var lens=new GameObject("Street camera").AddComponent<Camera>();
            lens.transform.SetParent(parent.transform,false);
            lens.enabled=false;
            return lens;
        }

        static void SkinPositions(SkinnedMeshRenderer skin,Mesh scratch,out Vector3[] pose)
        {
            // BakeMesh(false) omits the renderer's own scale, but the scale of
            // its parent GLB and placement is already in these offsets. Undo it
            // to compare against the original vertices and the local mill hub.
            skin.BakeMesh(scratch,false);
            pose=scratch.vertices;
            var scale=skin.transform.parent.lossyScale;
            var inverse=new Vector3(1/scale.x,1/scale.y,1/scale.z);
            for (int i=0;i<pose.Length;i++) pose[i]=Vector3.Scale(pose[i],inverse);
        }

        [Test]
        public void GreetingRequiresASingleTapNotAPinchPanHoldOrCancellation()
        {
            int count=0;
            var controls=new TownControls(new VillageCamera(),_=>count++);
            Vector2 here=new Vector2(250,140);
            void Touch(int n,float y=0,float dt=.016f) =>
                controls.Feed(n,here+Vector2.up*y,here+Vector2.right*30,dt);
            Touch(1); Touch(2); Touch(1); Touch(0);
            Touch(1); Touch(1,22); Touch(1); Touch(0);
            Touch(1); Touch(1,0,1); Touch(0);
            Touch(1); controls.Cancel();
            Assert.That(count,Is.Zero);
            Touch(1); Touch(1,1); Touch(0); Touch(0);
            Assert.That(count,Is.EqualTo(1));
        }
    }
}
