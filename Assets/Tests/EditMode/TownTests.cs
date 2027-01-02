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
    public sealed class TownTests
    {
        const string ScenePath = "Assets/Scenes/Town.unity";

        [Test]
        public void TownIsTheSecondSceneWithItsOwnCameraAndNothingOfTheShop()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.That(scenes.Select(s => s.path), Is.EqualTo(new[] { "Assets/Scenes/Main.unity", ScenePath }));
            Assert.That(scenes.All(s => s.enabled));
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Assert.That(scene.name, Is.EqualTo(TownEntry.SceneName));
                var roots = scene.GetRootGameObjects();
                Assert.That(roots.Sum(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount), Is.Zero);
                var entry = roots.SelectMany(r => r.GetComponentsInChildren<TownEntry>(true)).Single();
                Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<WorkshopEntry>(true)), Is.Empty);
                entry.BindArt();
                var data = new SerializedObject(entry);
                Assert.That(data.FindProperty("lens").objectReferenceValue,
                    Is.EqualTo(roots.SelectMany(r => r.GetComponentsInChildren<Camera>()).Single()));
                var field = data.FindProperty("art");
                foreach (var name in new[] { "paint", "haze", "day", "night", "shade", "lanes", "paper" })
                    Assert.That(field.FindPropertyRelative(name).objectReferenceValue, Is.Not.Null, name);
                var meshes = field.FindPropertyRelative("meshes");
                var paints = field.FindPropertyRelative("paints");
                Assert.That(meshes.arraySize, Is.EqualTo(TownPlan.ModelCount));
                Assert.That(paints.arraySize, Is.EqualTo(TownPlan.ModelCount));
                for (int i = 0; i < TownPlan.ModelCount; i++)
                {
                    var model = TownPlan.Model(i);
                    Assert.That(meshes.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null, model.Name);
                    Assert.That(paints.GetArrayElementAtIndex(i).objectReferenceValue != null, Is.EqualTo(model.Painted), model.Name);
                }
                // Checklist 4-8: the lighter meshes are bound with the rest.
                var lighter = field.FindPropertyRelative("lighter");
                Assert.That(lighter.arraySize, Is.EqualTo(TownPlan.ModelCount * TownDetail.Levels));
                for (int i = 0; i < lighter.arraySize; i++)
                    Assert.That(lighter.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null, i.ToString());
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        // The plan was fitted to the model files. The imported mesh must be that mesh, mirrored in x.
        [Test]
        public void EveryModelOfThePlanIsBoundToTheMeshItWasFittedTo()
        {
            var art = TownArt.Load();
            art.Require();
            for (int i = 0; i < TownPlan.ModelCount; i++)
            {
                var model = TownPlan.Model(i);
                var mesh = art.meshes[i];
                Assert.That(mesh.subMeshCount, Is.EqualTo(1), model.Name);
                Assert.That((int)mesh.GetIndexCount(0) / 3, Is.EqualTo(model.Triangles), model.Name);
                var bounds = mesh.bounds;
                Assert.That(bounds.min.x, Is.EqualTo(-model.MaxX).Within(1e-3f), model.Name);
                Assert.That(bounds.max.x, Is.EqualTo(-model.MinX).Within(1e-3f), model.Name);
                Assert.That(bounds.min.y, Is.EqualTo(model.MinY).Within(1e-3f), model.Name);
                Assert.That(bounds.max.y, Is.EqualTo(model.MaxY).Within(1e-3f), model.Name);
                Assert.That(bounds.min.z, Is.EqualTo(model.MinZ).Within(1e-3f), model.Name);
                Assert.That(bounds.max.z, Is.EqualTo(model.MaxZ).Within(1e-3f), model.Name);
                if (!model.Painted) continue;
                var paint = art.paints[i];
                Assert.That(paint.width, Is.EqualTo(512), model.Name);
                Assert.That(paint.height, Is.EqualTo(512), model.Name);
                // The ground reads mip level GroundSoft of its paint.
                Assert.That(paint.mipmapCount, Is.GreaterThan((int)TownPlan.GroundSoft), model.Name);
            }
            Assert.That(art.paint.name, Is.EqualTo("CheeseCat/TownPaint"));
            Assert.That(art.haze.name, Is.EqualTo("Hidden/CheeseCat/TownHaze"));
            Assert.That(art.paint.isSupported && art.haze.isSupported);
        }

        // The share of triangles that face the way the normals of their corners point.
        static float Facing(Vector3[] points, Vector3[] normals, int[] list)
        {
            int agree = 0, counted = 0;
            for (int i = 0; i < list.Length; i += 3)
            {
                Vector3 a = points[list[i]], b = points[list[i + 1]], c = points[list[i + 2]];
                var face = Vector3.Cross(b - a, c - a);
                if (face.sqrMagnitude < 1e-16f) continue;
                counted++;
                if (Vector3.Dot(face, normals[list[i]] + normals[list[i + 1]] + normals[list[i + 2]]) > 0) agree++;
            }
            return counted == 0 ? .5f : agree / (float)counted;
        }

        // Checklist 4-8: a lighter mesh joins corners of the imported model anew. No corner moves, none
        // is made up, and the mesh faces the way the model does.
        [Test]
        public void LighterMeshesAreCutFromTheImportedModels()
        {
            var art = TownArt.Load();
            art.Require();
            Assert.That(art.Lightened);
            var corners = new HashSet<(Vector3, Vector3, Vector2)>();
            for (int i = 0; i < TownPlan.ModelCount; i++)
            {
                var model = TownPlan.Model(i);
                var full = art.meshes[i];
                Vector3[] points = full.vertices, normals = full.normals;
                Vector2[] coords = full.uv;
                corners.Clear();
                for (int v = 0; v < points.Length; v++) corners.Add((points[v], normals[v], coords[v]));
                bool outward = Facing(points, normals, full.triangles) > .5f;
                var reach = full.bounds;
                reach.Expand(1e-3f);
                for (int level = 1; level <= TownDetail.Levels; level++)
                {
                    string name = model.Name + " level " + level;
                    var mesh = art.lighter[i * TownDetail.Levels + level - 1];
                    Assert.That(mesh.subMeshCount, Is.EqualTo(1), name);
                    Assert.That((int)mesh.GetIndexCount(0) / 3, Is.EqualTo(TownDetail.Triangles(i, level)), name);
                    Vector3[] p = mesh.vertices, n = mesh.normals;
                    Vector2[] c = mesh.uv;
                    int[] list = mesh.triangles;
                    Assert.That(p.Length, Is.InRange(3, points.Length), name);
                    Assert.That(n.Length, Is.EqualTo(p.Length), name);
                    Assert.That(c.Length, Is.EqualTo(p.Length), name);
                    var used = new bool[p.Length];
                    foreach (int corner in list) used[corner] = true;
                    int strangers = 0, idle = 0;
                    for (int v = 0; v < p.Length; v++)
                    {
                        if (!used[v]) idle++;
                        if (!corners.Contains((p[v], n[v], c[v]))) strangers++;
                    }
                    Assert.That(idle, Is.Zero, name);
                    Assert.That(strangers, Is.Zero, name);
                    Assert.That(reach.Contains(mesh.bounds.min) && reach.Contains(mesh.bounds.max), name);
                    Assert.That(Facing(p, n, list) > .5f, Is.EqualTo(outward), name);
                }
            }
        }

        [Test]
        public void StageGivesEveryPieceTheMeshItsSizeOnTheScreenCallsFor()
        {
            var art = TownArt.Load();
            var holder = new GameObject("Town test");
            var lens = new GameObject("Town test lens").AddComponent<Camera>();
            TownStage stage = null;
            try
            {
                stage = new TownStage(art, holder.transform, lens);
                int hills = Enumerable.Range(0, TownPlan.PieceCount)
                    .Count(i => TownPlan.Piece(i).Model == TownPlan.GroundModel);
                Assert.That(hills, Is.GreaterThan(0));
                Assert.That(stage.ShadowCasters, Is.EqualTo(TownPlan.PieceCount - hills));
                Assert.That(stage.Shown, Is.EqualTo(TownPlan.Triangles));
                Assert.That(stage.Lightened, Is.Zero);
                // Pixels per ground unit, from the compact check screen zoomed out to a tablet zoomed in.
                foreach (float pixels in new[] { 13f, 16.4f, 40f, 49f, 128f, 400f })
                {
                    stage.Detail(pixels);
                    Assert.That(stage.Shown, Is.EqualTo(TownDetail.Shown(pixels)));
                    int light = 0;
                    for (int i = 0; i < TownPlan.PieceCount; i++)
                    {
                        var piece = TownPlan.Piece(i);
                        int level = TownDetail.Level(piece, pixels);
                        var mesh = stage.Root.GetChild(i + 1).GetComponent<MeshFilter>().sharedMesh;
                        Assert.That(mesh, Is.SameAs(level == 0 ? art.meshes[piece.Model]
                            : art.lighter[piece.Model * TownDetail.Levels + level - 1]), i.ToString());
                        if (level > 0) light++;
                    }
                    Assert.That(stage.Lightened, Is.EqualTo(light));
                    // The ground is laid across the whole island and always keeps its full mesh.
                    Assert.That(stage.Ground.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(art.meshes[TownPlan.GroundModel]));
                }
                Assert.That(stage.Lightened, Is.Zero);
                stage.Detail(13f);
                Assert.That(stage.Lightened, Is.GreaterThan(TownPlan.PieceCount / 2));
                Assert.That(stage.Detail(13f), Is.False);
                stage.Full = true;
                Assert.That(stage.Detail(13f), Is.True);
                Assert.That(stage.Lightened, Is.Zero);
                Assert.That(stage.Shown, Is.EqualTo(TownPlan.Triangles));
                stage.Full = false;
                Assert.That(stage.Detail(13f), Is.True);
                Assert.That(stage.Shown, Is.EqualTo(TownDetail.Shown(13f)));
            }
            finally
            {
                stage?.Dispose();
                Object.DestroyImmediate(lens.gameObject);
                Object.DestroyImmediate(holder);
            }
        }

        // Checklist 4-9: the Editor has no device setting to follow; the player's own switch still counts.
        [Test]
        public void ReduceMotionFollowsTheDeviceOrThePlayersOwnSwitch()
        {
            Assert.That(SystemMotion.Reduced(), Is.False);
            Assert.That(SystemMotion.Wanted(false, false), Is.False);
            Assert.That(SystemMotion.Wanted(true, false));
            Assert.That(SystemMotion.Wanted(false, true));
            Assert.That(SystemMotion.Wanted(true, true));
        }

        [Test]
        public void StageStandsEveryPieceAndTheLensAgreesWithTheCoreCamera()
        {
            var art = TownArt.Load();
            var holder = new GameObject("Town test");
            var lens = new GameObject("Town test lens").AddComponent<Camera>();
            TownStage stage = null;
            RenderTexture target = null;
            try
            {
                stage = new TownStage(art, holder.transform, lens);
                Assert.That(stage.Root.childCount, Is.EqualTo(TownPlan.PieceCount + 1));
                Assert.That(stage.Pieces, Is.EqualTo(TownPlan.PieceCount));
                Assert.That(stage.Triangles, Is.EqualTo(TownPlan.Triangles));
                foreach (var renderer in stage.Root.GetComponentsInChildren<MeshRenderer>())
                {
                    Assert.That(renderer.sharedMaterial.shader, Is.EqualTo(art.paint), renderer.name);
                    Assert.That(renderer.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null, renderer.name);
                }

                // The ground reaches past the island outline on every side, and its crown is level
                // with the feet of the models to within its own small rise.
                var ground = stage.Ground.GetComponent<MeshRenderer>().bounds;
                Assert.That(ground.max.y, Is.EqualTo(TownPlan.GroundRise * .5f).Within(.01f));
                Assert.That(ground.min.y, Is.EqualTo(-TownPlan.GroundRise * .5f).Within(.01f));
                for (int i = 0; i < 360; i += 15)
                {
                    float t = i * Mathf.Deg2Rad;
                    TownMap.FromView(TownPlan.IsleA * Mathf.Cos(t), TownPlan.IsleB * Mathf.Sin(t), out float dx, out float dz);
                    var rim = TownStage.Scene(TownPlan.IsleX + dx, 0, TownPlan.IsleZ + dz);
                    Assert.That(ground.Contains(new Vector3(rim.x, 0, rim.z)), "Ground stops short at " + i);
                }

                // Feet on the ground: nothing but the sunk hills starts below it, nothing floats.
                for (int i = 0; i < TownPlan.PieceCount; i++)
                {
                    var piece = TownPlan.Piece(i);
                    var bounds = stage.Root.GetChild(i + 1).GetComponent<MeshRenderer>().bounds;
                    Assert.That(bounds.center.x, Is.EqualTo(-piece.X).Within(Mathf.Max(bounds.extents.x, .01f)), i.ToString());
                    if (piece.Model == TownPlan.GroundModel) continue;
                    Assert.That(bounds.min.y, Is.InRange(-1f, .75f), TownPlan.Model(piece.Model).Name);
                }

                foreach (var size in new[] { new Vector3(640, 360, 44), new Vector3(852, 393, 59), new Vector3(2520, 1080, 132) })
                {
                    target = new RenderTexture((int)size.x, (int)size.y, 24);
                    lens.targetTexture = target;
                    var safe = new Rect(size.z, Acceptance.BottomInset, size.x - 2 * size.z, size.y - Acceptance.BottomInset);
                    var view = new TownCamera();
                    view.Screen(size.x, size.y, safe.center.x, size.y - safe.center.y);
                    foreach (float zoom in new[] { TownPlan.ZoomMin, 1f, TownPlan.ZoomMax })
                    {
                        view.Place(6, -11, zoom);
                        stage.Frame(view, size.x, size.y, safe);
                        Assert.That(lens.orthographic);
                        Assert.That(lens.orthographicSize, Is.EqualTo(TownPlan.ViewUnits * .5f / zoom).Within(1e-4f));
                        var focus = lens.WorldToScreenPoint(TownStage.Scene(view.FocusX, 0, view.FocusZ));
                        Assert.That(Vector2.Distance(focus, safe.center), Is.LessThan(.05f));
                        for (int i = 0; i < TownPlan.PieceCount; i += 9)
                        {
                            var piece = TownPlan.Piece(i);
                            var seen = lens.WorldToScreenPoint(TownStage.Scene(piece.X, piece.Y, piece.Z));
                            view.Project(piece.X, piece.Y, piece.Z, out float px, out float py);
                            Assert.That(seen.x, Is.EqualTo(px).Within(.05f));
                            Assert.That(size.y - seen.y, Is.EqualTo(py).Within(.05f));
                            Assert.That(seen.z, Is.InRange(lens.nearClipPlane, lens.farClipPlane));
                        }
                    }
                    lens.targetTexture = null;
                    Object.DestroyImmediate(target);
                    target = null;
                }

                stage.SetNight(1);
                Assert.That(lens.backgroundColor.a, Is.Zero);
                Assert.That(lens.backgroundColor.b, Is.EqualTo(TownPlan.FogNight[2]).Within(1e-3f));
                stage.SetNight(0);
                Assert.That(lens.backgroundColor.r, Is.EqualTo(TownPlan.FogDay[0]).Within(1e-3f));
            }
            finally
            {
                lens.targetTexture = null;
                if (target) Object.DestroyImmediate(target);
                stage?.Dispose();
                Object.DestroyImmediate(lens.gameObject);
                Object.DestroyImmediate(holder);
            }
        }
    }
}
