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
        public void MainIsOneThreeDimensionalShopWithItsOwnCamera()
        {
            var path = EditorBuildSettings.scenes.Single(s => s.enabled).path;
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
