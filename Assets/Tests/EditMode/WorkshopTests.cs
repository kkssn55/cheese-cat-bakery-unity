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
        [Test]
        public void ShopSpritesMatchTheMenuAndGlazedControlsHaveSliceBorders()
        {
            var art = WorkshopArt.Load();
            Assert.That(art.menu.Length, Is.EqualTo(ShopMenu.All.Count));
            foreach (var recipe in ShopMenu.All)
            {
                var sprite = art.MenuPicture(recipe.Id);
                Assert.That(sprite.name, Is.EqualTo(recipe.Id.ToString()));
                Assert.That(AssetDatabase.GetAssetPath(sprite), Is.EqualTo("Assets/Art/Atelier/BakeryBreads.png"));
            }
            var keys = new[] { "ivory", "honey", "mint", "rose", "sky", "maple" };
            var icons = new[] { "flour", "milk", "egg", "book", "coin", "close", "star", "gear", "check",
                "clock", "basket", "oven", "paw", "shop", "outlet", "crew_cookie", "crew_pepper", "calico",
                "round_table", "dessert_counter", "brick_oven", "pose_kneading", "frame_cream", "tray",
                "pose_idle", "pose_wave", "pose_sleepy", "pose_surprise", "pose_serve" };
            CollectionAssert.AreEquivalent(keys.Concat(icons), art.tools.Select(sprite => sprite.name));
            foreach (var key in keys)
            {
                var sprite = art.Tool(key);
                Assert.That(sprite.border.x > 0 && sprite.border.y > 0 &&
                    sprite.border.z > 0 && sprite.border.w > 0, Is.True, key);
            }
            foreach (var group in art.tools.Concat(art.menu).GroupBy(sprite => sprite.texture))
            {
                Assert.That(group.Key.isReadable, Is.False, "Keep the atlases off the CPU");
                var used = new List<Rect>();
                foreach (var sprite in group)
                {
                    Assert.That(used.Any(rect => rect.Overlaps(sprite.rect)), Is.False, sprite.name);
                    used.Add(sprite.rect);
                }
            }
            Assert.That(art.shopBoard, Is.Not.EqualTo(art.paper));
            Assert.That(art.shopBubble, Is.Not.EqualTo(art.speech));
        }

        [Test]
        public void TheNotebookPantryAndOpeningUseTheReviewedIllustrations()
        {
            var art=WorkshopArt.Load();
            const string root="Assets/Art/Interface/";
            Assert.That(AssetDatabase.GetAssetPath(art.openingArt),Is.EqualTo(root+"ui/loading.png"));
            Assert.That(art.notebook.Length,Is.EqualTo(ShopMenu.All.Count));
            Assert.That(art.RecipePicture(Bread.None),Is.Null);
            var extras=new Dictionary<Bread,string>
            {
                {Bread.Pudding,"pudding"}, {Bread.Cookie,"cookie"}, {Bread.Loaf,"bread_loaf"}
            };
            foreach (var recipe in ShopMenu.All)
            {
                var picture=art.RecipePicture(recipe.Id);
                var path=extras.TryGetValue(recipe.Id,out string name)
                    ? root+"desserts/"+name+".png" : "Assets/Art/"+WorkshopArt.OrderFile(recipe.Id)+".png";
                Assert.That(AssetDatabase.GetAssetPath(picture),Is.EqualTo(path),recipe.Id.ToString());
                Assert.That(art.MenuPicture(recipe.Id),Is.Not.EqualTo(picture));
            }
            foreach (Ingredient item in System.Enum.GetValues(typeof(Ingredient)))
                Assert.That(AssetDatabase.GetAssetPath(art.IngredientPicture(item)),
                    Is.EqualTo(root+"ingredients/"+item.ToString().ToLowerInvariant()+".png"));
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
            GameObject[] Props(WorkshopArt art) => art.visitors.Concat(art.furniture).Concat(new[]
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
                Assert.That(Props(build).Length, Is.EqualTo(24));
                Assert.That(build.team.Length, Is.EqualTo(2));
                Assert.That(build.shops.Length, Is.EqualTo(3));
                Assert.That(build.shopPaints.Length, Is.EqualTo(build.shops.Length));
                Assert.That(build.shops.Distinct().Count(), Is.EqualTo(3));
                Assert.That(build.shopPaints.Distinct().Count(), Is.EqualTo(3));
                var scenery=VillageSquare.Surroundings.Concat(VillageSquare.BeforeOpening)
                    .Select(piece=>"town_"+piece.Model).Append("town_"+VillageSquare.Ground).Distinct().ToArray();
                Assert.That(build.villagePaints.Select(p=>p.name),Is.EquivalentTo(scenery));
                Assert.That(build.village.Distinct().Count(),Is.EqualTo(scenery.Length));
                Assert.That(build.village[0].bounds.size.z,Is.EqualTo(TownPlan.GroundDeep).Within(.002f));
                var squareSource=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(build.square));
                squareSource.GetSourceTextureWidthAndHeight(out int pixelWidth,out int pixelHeight);
                Assert.That(pixelWidth,Is.EqualTo(1448));
                Assert.That(pixelHeight,Is.EqualTo(1086));
                Assert.That(build.villageButton.texture.width,Is.LessThanOrEqualTo(256));
                Assert.That(build.villageGround.name,Is.EqualTo("CheeseCat/VillageGround"));
                Assert.That(build.visitors.Concat(build.team).Select(t =>
                    t.GetComponentInChildren<MeshFilter>(true).sharedMesh).Distinct().Count(), Is.EqualTo(5));
                // The village adds four residents and three fixtures. Two neighbours
                // and the lantern already have source models in the shop.
                GameObject[] Packed(WorkshopArt art) => Props(art).Concat(art.team).Concat(art.residents)
                    .Append(art.marketStall).Append(art.gardenFountain).Append(art.stationClock).Distinct().ToArray();
                var originals = Packed(sourceArt);
                var templates = Packed(build);
                Assert.That(templates.Length, Is.EqualTo(33));
                Assert.That(originals.Length, Is.EqualTo(templates.Length));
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

        [TestCase(false)]
        [TestCase(true)]
        public void OnlyTheFireAndFloorUseTheirOwnLightingPasses(bool overhead)
        {
            var art=WorkshopArt.Load();
            Assert.That(art.biscuit.isSupported);
            Assert.That(ShaderUtil.ShaderHasError(art.biscuit),Is.False);
            var parent=new GameObject("Warm shop");
            var camera=parent.AddComponent<Camera>();
            camera.enabled=false;
            try
            {
                using (var view=new BakehouseView(art,parent.transform,camera,overhead))
                {
                    var items=view.Root.GetComponentsInChildren<Renderer>();
                    var fire=items.Where(r=>r.name=="Fire").Select(r=>r.sharedMaterial).Distinct().Single();
                    var floor=items.Single(r=>r.name=="Floorboards").sharedMaterial;
                    var oven=items.Where(r=>r.name=="Hearth").Select(r=>r.sharedMaterial).Distinct().Single();
                    Assert.That(fire.IsKeywordEnabled("BAKE_FIRE"));
                    Assert.That(floor.IsKeywordEnabled("BAKE_FLOOR"));
                    Assert.That(items.Single(r=>r.name=="Saffron").sharedMaterial.IsKeywordEnabled("BAKE_FLOOR"));
                    Assert.That(!fire.IsKeywordEnabled("BAKE_FLOOR") && !floor.IsKeywordEnabled("BAKE_FIRE"));
                    Assert.That(!oven.IsKeywordEnabled("BAKE_FLOOR") && !oven.IsKeywordEnabled("BAKE_FIRE"));
                    Assert.That(!items.Any(r=>r.sharedMaterial.IsKeywordEnabled("BAKE_SHADOW")));
                    foreach (var material in items.Select(r=>r.sharedMaterial).Distinct())
                    {
                        if (material.shader!=art.biscuit) continue;
                        if (material.mainTexture && !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(material.mainTexture)))
                            Assert.That(!material.IsKeywordEnabled("BAKE_PLAIN"));
                    }
                    if (overhead)
                    {
                        var grass=items.Single(r=>r.name=="Kitchen garden").sharedMaterial;
                        Assert.That(grass.IsKeywordEnabled("BAKE_GARDEN"));
                    }
                    view.Illuminate(0,false);
                    Assert.That(oven.GetVector("_Work").x,Is.EqualTo(.83f).Within(.0001f));
                    view.Illuminate(2.8f,true);
                    var work=fire.GetVector("_Work");
                    Assert.That(work.x,Is.EqualTo(1.09f+.064f*Mathf.Sin(16.8f)+.037f*Mathf.Sin(26.32f)).Within(.0001f));
                    Assert.That(work.y,Is.EqualTo(overhead ? 1f : 0f));
                    Assert.That(work.z,Is.EqualTo(2.8f));
                    Assert.That(floor.GetVector("_Work"),Is.EqualTo(work));
                }
            }
            finally { Object.DestroyImmediate(parent); }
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
                    for (int i = 0; i < art.visitors.Length; i++)
                    {
                        view.Guest(i);
                        var bounds = view.Visitor.GetComponentInChildren<Renderer>().bounds;
                        Assert.That(bounds.min.y, Is.EqualTo(0).Within(.001f));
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
