using System.Collections.Generic;
using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CheeseCat.Tests
{
    public sealed class WorkshopTests
    {
        [TestCase(1f, .942f, 1)]
        [TestCase(326f / 160, 750f / 360, 2)]
        [TestCase(460f / 160, 1116f / 360, 3)]
        [TestCase(264f / 160, 2160f / 562, 2)]
        public void ShopperCannotClaimTheEdgeOfTheServingTarget(float density,float scale,int pointsToPixels)
        {
            float width=2*ShopHud.StationRadius(density,scale);
            Assert.That(width,Is.GreaterThanOrEqualTo(Acceptance.MinTouchPoints*pointsToPixels));
            Assert.That(Acceptance.FitsTouch(width,density));
        }

        [TestCase("KneadingTable")]
        [TestCase("Service")]
        public void FabricHasNoCoincidentTrianglesOnEitherSide(string part)
        {
            var room = WorkshopArt.Load().shop;
            var mesh = room.GetComponentsInChildren<MeshFilter>(true).Single(p => p.name == part).sharedMesh;
            // Ignore split normals, vertex order and winding. Match the 0.001-unit
            // coordinate precision of the room review, not just reused mesh indices.
            var points = mesh.vertices.Select(v => (
                System.Math.Round((double)v.x,3),
                System.Math.Round((double)v.y,3),
                System.Math.Round((double)v.z,3))).ToArray();
            var indices = mesh.triangles;
            Assert.That(indices.Length, Is.Positive);
            var seen = new HashSet<(int,int,int)>();
            var ids = points.Distinct().Select((point,id) => (point,id))
                .ToDictionary(p => p.point,p => p.id);
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = ids[points[indices[i]]], b = ids[points[indices[i+1]]], c = ids[points[indices[i+2]]];
                if (a > b) (a,b) = (b,a);
                if (b > c) (b,c) = (c,b);
                if (a > b) (a,b) = (b,a);
                if (!seen.Add((a,b,c))) Assert.Fail($"{part} duplicate triangle {i/3}");
            }
        }

        [Test]
        public void MainIsOneThreeDimensionalShopWithItsOwnCamera()
        {
            var path = EditorBuildSettings.scenes.First(s => s.enabled).path;
            Assert.That(path, Is.EqualTo("Assets/Scenes/Main.unity"));
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                Assert.That(roots.Sum(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount), Is.Zero);
                var entry = roots.SelectMany(r => r.GetComponentsInChildren<WorkshopEntry>(true)).Single();
                Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<BakeryEntry>(true)), Is.Empty);
                entry.BindArt();
                var data = new SerializedObject(entry);
                Assert.That(data.FindProperty("lens").objectReferenceValue,
                    Is.EqualTo(roots.SelectMany(r => r.GetComponentsInChildren<Camera>()).Single()));
                var field = data.FindProperty("art");
                foreach (var f in typeof(WorkshopArt).GetFields())
                {
                    var item = field.FindPropertyRelative(f.Name);
                    if (!f.FieldType.IsArray) Assert.That(item.objectReferenceValue, Is.Not.Null, f.Name);
                    else
                    {
                        Assert.That(item.arraySize, Is.Positive, f.Name);
                        for (int i = 0; i < item.arraySize; i++)
                            Assert.That(item.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null, f.Name);
                    }
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void PlayerPropsKeepTheOriginalMeshAndPaintButNoUnusedSourceMaps()
        {
            GameObject[] BaseProps(WorkshopArt art) => art.visitors.Concat(art.furniture).Concat(art.team).Concat(new[]
            {
                art.pot, art.mixingBowl, art.chalkboard, art.sunflowers, art.bakeryPost,
                art.cherryTree, art.appleTree, art.flowerHedge, art.whiteFence, art.roseBush,
                art.cobble, art.gardenLight, art.topiary, art.flowerBed, art.vegetables
            }).ToArray();

            var root = new GameObject("Build copy");
            try
            {
                var sourceArt = WorkshopArt.Load();
                var build = WorkshopArt.Load(root.transform);
                // Keep the original inventory pinned. The additional visitors and seat
                // upgrades must also pass every mesh, texture and visibility check below.
                var baseline = BaseProps(build);
                Assert.That(baseline.Length, Is.EqualTo(26));
                Assert.That(build.patrons.Length, Is.EqualTo(2));
                Assert.That(build.amenities.Length, Is.EqualTo(3));
                var originals = BaseProps(sourceArt).Concat(sourceArt.patrons).Concat(sourceArt.amenities).ToArray();
                var templates = baseline.Concat(build.patrons).Concat(build.amenities).ToArray();
                Assert.That(templates.Length, Is.EqualTo(31));
                Assert.That(originals.Length, Is.EqualTo(templates.Length));
                Assert.That(originals.Distinct().Count(), Is.EqualTo(templates.Length));
                Assert.That(build.visitors.Concat(build.patrons).Concat(build.team).Select(t =>
                    t.GetComponentInChildren<MeshFilter>(true).sharedMesh).Distinct().Count(), Is.EqualTo(7));
                Assert.That(build.amenities.Select(t =>
                    t.GetComponentInChildren<MeshFilter>(true).sharedMesh).Distinct().Count(), Is.EqualTo(3));
                Assert.That(build.team.Length, Is.EqualTo(2));
                Assert.That(build.shops.Length, Is.EqualTo(3));
                Assert.That(build.shopPaints.Length, Is.EqualTo(build.shops.Length));
                Assert.That(build.shops.Distinct().Count(), Is.EqualTo(3));
                Assert.That(build.visitors.Concat(build.team).Select(t =>
                    t.GetComponentInChildren<MeshFilter>(true).sharedMesh).Distinct().Count(), Is.EqualTo(5));
                Assert.That(root.GetComponentsInChildren<Renderer>(), Is.Empty);
                Assert.That(root.GetComponentsInChildren<MeshRenderer>(true).Length, Is.EqualTo(templates.Length));
                for (int i = 0; i < templates.Length; i++)
                {
                    var source = originals[i].GetComponentsInChildren<MeshRenderer>(true).Single();
                    var copy = templates[i].GetComponentsInChildren<MeshRenderer>(true).Single();
                    var name = originals[i].name;
                    Assert.That(templates[i].activeSelf, Is.True, name);
                    Assert.That(copy.gameObject.activeInHierarchy, Is.False, name);
                    Assert.That(copy.GetComponent<MeshFilter>().sharedMesh,
                        Is.EqualTo(source.GetComponent<MeshFilter>().sharedMesh), name);
                    var raw = source.sharedMaterial;
                    var paint = raw.HasProperty("baseColorTexture") ? raw.GetTexture("baseColorTexture") : raw.mainTexture;
                    Assert.That(paint, Is.Not.Null, name);
                    var material = copy.sharedMaterial;
                    Assert.That(material.shader, Is.EqualTo(build.biscuit), name);
                    Assert.That(material.mainTexture, Is.EqualTo(paint), name);
                    var kept = material.GetTexturePropertyNames().Select(slot => material.GetTexture(slot)).ToArray();
                    foreach (var slot in raw.GetTexturePropertyNames())
                    {
                        var map = raw.GetTexture(slot);
                        if (map && map != paint)
                            Assert.That(kept.Any(texture => texture == map), Is.False, name + " " + slot);
                    }
                }
            }
            finally
            {
                foreach (var part in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (part.sharedMaterial && !EditorUtility.IsPersistent(part.sharedMaterial))
                        Object.DestroyImmediate(part.sharedMaterial);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void IdleBakerLeavesTheCentreOfTheHotTrayVisible()
        {
            var art = WorkshopArt.Load();
            var parent = new GameObject("Oven sightline");
            var mesh = new Mesh();
            var camera = parent.AddComponent<Camera>();
            camera.enabled = false;
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    var safe = new Rect(0,0,Acceptance.CompactWidth,Acceptance.CompactHeight);
                    view.Frame(1,safe,safe.width,safe.height);
                    var path = new BakerPath();
                    path.Approach(Station.Hearth);
                    for (int i = 0; i < 240 && path.Travelling; i++) path.Advance(1f/60);
                    Assert.That(path.Travelling, Is.False);
                    view.Baker.SetPositionAndRotation(BakehouseView.World(path.X,0,path.Z),
                        Quaternion.Euler(0,-path.Yaw,0));
                    var tray = BakehouseView.World(BakerPath.HearthX,.717f,BakerPath.TrayZ);
                    var skins = view.Baker.GetComponentsInChildren<SkinnedMeshRenderer>();
                    Assert.That(skins, Has.Length.EqualTo(Acceptance.SkinnedParts));
                    var idle = art.clips.Single(c => c.name == "Idle");
                    // In the orthographic shop the camera's right vector gives projected x.
                    var right = camera.transform.right;
                    var rightmost = float.NegativeInfinity;
                    for (int i = 0; i < Acceptance.SamplesPerClip; i++)
                    {
                        view.Pose.Play("Idle",i*idle.length/Acceptance.SamplesPerClip,.2f);
                        foreach (var skin in skins)
                        {
                            skin.BakeMesh(mesh);
                            Assert.That(mesh.vertexCount, Is.Positive, skin.name);
                            var world = skin.localToWorldMatrix;
                            foreach (var v in mesh.vertices)
                                rightmost = Mathf.Max(rightmost,Vector3.Dot(world.MultiplyPoint3x4(v)-tray,right));
                        }
                    }
                    Assert.That(rightmost, Is.LessThan(0f), "The baker is in front of the pastry");
                }
            }
            finally { Object.DestroyImmediate(mesh); Object.DestroyImmediate(parent); }
        }

        [Test]
        public void ImportedRoomToolsGuestsAndRigShareTheSameFloor()
        {
            var art = WorkshopArt.Load();
            var parent = new GameObject("Atelier test");
            var camera = parent.AddComponent<Camera>();
            camera.enabled = false;
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    var renderers = view.Root.GetComponentsInChildren<Renderer>();
                    foreach (var label in new[] { "Fire", "Saffron", "Hearth", "Floorboards", "KneadingTable", "Service" })
                        Assert.That(renderers.Count(r => r.name == label), Is.EqualTo(1), label);
                    Assert.That(renderers.All(r => r.sharedMaterial.shader == art.biscuit));
                    Assert.That(renderers.Any(r => r.sharedMaterial.mainTexture != null), Is.True);
                    foreach (var name in new[] { "Pin", "Tray", "Dough", "MilkRoll", "Crescent", "BerryTart" })
                        Assert.That(view.Item(name).GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.Positive);
                    // Every loaf on the menu is a model of its own that stands on the shelf and fits a cubby.
                    var loaves = BakeryMenu.All.Select(r => view.Item(WorkshopArt.LoafModel(r.Id))
                        .GetComponent<MeshFilter>().sharedMesh).ToArray();
                    Assert.That(loaves.Distinct().Count(), Is.EqualTo(BakeryMenu.All.Count));
                    foreach (var loaf in loaves)
                    {
                        var size = loaf.bounds.size;
                        Assert.That(loaf.bounds.min.y, Is.EqualTo(0).Within(.001f), loaf.name);
                        Assert.That(Mathf.Max(size.x,size.z), Is.InRange(.3f,.42f), loaf.name);
                        Assert.That(size.y, Is.InRange(.05f,.3f), loaf.name);
                        Assert.That(loaf.GetIndexCount(0) / 3, Is.InRange(1500,6000), loaf.name);
                        Assert.That(loaf.colors32.Length, Is.EqualTo(loaf.vertexCount), loaf.name);
                    }
                    // What a shop guest wears or carries is modelled on a cat one unit tall standing on
                    // the origin, and changes the outline without hiding the cat.
                    var worn = System.Enum.GetNames(typeof(CustomerKind)).Select(k => view.Item(k)
                        .GetComponent<MeshFilter>().sharedMesh).ToArray();
                    Assert.That(worn.Distinct().Count(), Is.EqualTo(5));
                    foreach (var piece in worn)
                    {
                        var size = piece.bounds.size;
                        Assert.That(Mathf.Max(size.x,size.y,size.z), Is.InRange(.2f,1.05f), piece.name);
                        Assert.That(piece.bounds.min.y, Is.InRange(.01f,.9f), piece.name);
                        Assert.That(piece.GetIndexCount(0) / 3, Is.InRange(300,1200), piece.name);
                        Assert.That(piece.colors32.Length, Is.EqualTo(piece.vertexCount), piece.name);
                    }
                    for (int i = 0; i < art.visitors.Length; i++)
                    {
                        view.Guest(i);
                        // What is drawn of the guest is a skin on joints, not the rigid model under it.
                        var skins = view.Visitor.GetComponentsInChildren<SkinnedMeshRenderer>();
                        Assert.That(view.Visitor.GetComponentsInChildren<Renderer>().Where(r => r.enabled), Is.EquivalentTo(skins));
                        var points = skins.SelectMany(VisitorRigTests.Posed).ToArray();
                        var bounds = new Bounds(points[0], Vector3.zero);
                        foreach (var p in points) bounds.Encapsulate(p);
                        Assert.That(bounds.min.y, Is.EqualTo(0).Within(.001f));
                        Assert.That(bounds.max.y, Is.InRange(1,1.5f), "Guest " + i);
                        Assert.That(Vector3.Distance(bounds.center, view.Baker.position), Is.GreaterThan(1));
                    }
                    view.Guest(-1);
                    view.Pose.Play("Idle", 0, .2f);
                    var start = view.Pose.Paws;
                    view.Pose.Play("Carry", 0, .2f);
                    Assert.That(Vector3.Distance(view.Pose.Paws, start), Is.GreaterThan(.1f));
                    view.Pose.Play("Idle", 0, .2f);
                    Assert.That(Vector3.Distance(view.Pose.Paws, start), Is.LessThan(.001f));
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
