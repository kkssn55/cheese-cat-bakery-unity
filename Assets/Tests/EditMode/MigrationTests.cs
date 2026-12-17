using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CheeseCat.Tests
{
    public sealed class MigrationTests
    {
        [Test]
        public void EntrySceneIsEnabledAndAvailable()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.That(scenes.Length, Is.GreaterThan(0));
            Assert.That(scenes[0].enabled, Is.True);
            Assert.That(scenes[0].path, Is.EqualTo("Assets/Scenes/Main.unity"));
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(scenes[0].path), Is.Not.Null);
        }

        [Test]
        public void MainSceneHasOneLinkedBakery()
        {
            var scene = EditorSceneManager.OpenPreviewScene(EditorBuildSettings.scenes[0].path);
            try
            {
                int count = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root), Is.Zero);
                    foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (behaviour.GetType().Name != "BakeryEntry") continue;
                        count++;
                        var fields = new SerializedObject(behaviour);
                        foreach (string field in new[] { "title", "wordmark", "bakery", "cheese", "open", "pressed", "jua" })
                            Assert.That(fields.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
                    }
                }
                Assert.That(count, Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(640, 360, 0, 0, 0, 1f)]
        [TestCase(852, 393, 59, 59, 21, 1f)]
        [TestCase(800, 450, 44, 0, 20, 1f)]
        [TestCase(800, 450, 0, 44, 20, 1f)]
        [TestCase(2556, 1179, 177, 177, 63, 3f)]
        [TestCase(1280, 720, 0, 0, 0, 1f)]
        public void SafeAreaFitsWordmarkAndAction(int width, int height, int left, int right,
                                                int bottom, float density)
        {
            int w = width - left - right;
            int h = height - bottom;
            var layout = new EntryLayout(w, h, density);
            Assert.That(layout.ButtonWidth, Is.InRange(44f * density, w - layout.Inset * 2));
            Assert.That(layout.ButtonHeight, Is.GreaterThanOrEqualTo(44f * density));
            Assert.That(layout.LogoWidth, Is.LessThanOrEqualTo(w - layout.Inset * 2));
            Assert.That(layout.LogoHeight + layout.ButtonHeight + 2 * layout.Inset, Is.LessThan(h));
            var uv = EntryLayout.Cover((float)width / height, 1672f / 941f);
            Assert.That(uv.x + uv.width, Is.LessThanOrEqualTo(1f));
            Assert.That(uv.y + uv.height, Is.LessThanOrEqualTo(1f));
            Assert.That(uv.width * 1672 / (uv.height * 941), Is.EqualTo((float)width / height).Within(.001));
        }

        [Test]
        public void AllInterfaceImagesAndKoreanFontImport()
        {
            var ids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Interface" });
            Assert.That(ids.Length, Is.EqualTo(811));
            foreach (string id in ids)
            {
                var path = AssetDatabase.GUIDToAssetPath(id);
                Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(path), Is.Not.Null, path);
            }
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Jua-Regular.ttf");
            Assert.That(font, Is.Not.Null);
            foreach (char letter in "치즈냥베이커리빵집문열기")
                Assert.That(font.HasCharacter(letter), Is.True, letter.ToString());
        }

        [Test]
        public void EverySourceModelImportsWithGeometry()
        {
            var files = System.IO.Directory.GetFiles("Assets/Models", "*.glb");
            Assert.That(files.Length, Is.EqualTo(331));
            foreach (string path in files)
            {
                string assetPath = path.Replace('\\', '/');
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                Assert.That(prefab, Is.Not.Null, assetPath);
                Assert.That(prefab.GetComponentsInChildren<Renderer>(true).Length,
                            Is.GreaterThan(0), assetPath);
            }
        }
    }
}
