using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CheeseCat.Tests
{
    public sealed class MigrationTests
    {
        [Test]
        public void ApplicationIdMatchesOnAllTargets()
        {
            const string expected = "com.studioashbell.cheesecatbakery";
            foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone })
                Assert.That(PlayerSettings.GetApplicationIdentifier(target), Is.EqualTo(expected), target.TargetName);
        }

        [Test]
        public void EntrySceneIsEnabledAndAvailable()
        {
            // The shop stays the entry scene. The town (TownTests) is the only other one.
            var scenes = EditorBuildSettings.scenes;
            Assert.That(scenes.Length, Is.EqualTo(2));
            Assert.That(scenes[0].enabled, Is.True);
            Assert.That(scenes[0].path, Is.EqualTo("Assets/Scenes/Main.unity"));
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(scenes[0].path), Is.Not.Null);
        }

        [Test]
        public void CounterStudyHasOneLinkedBakery()
        {
            const string path = "Assets/Tests/Fixtures/CounterStudy.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool openForTest = !scene.isLoaded;
            if (openForTest) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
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
                        foreach (var sprite in typeof(BakeryArt).GetFields())
                        {
                            var asset = fields.FindProperty("counter." + sprite.Name).objectReferenceValue;
                            Assert.That(asset, Is.InstanceOf<Sprite>(), sprite.Name);
                            Assert.That(AssetDatabase.GetAssetPath(asset), Does.Not.Contain("/breads/"));
                        }
                    }
                }
                Assert.That(count, Is.EqualTo(1));
            }
            finally
            {
                if (openForTest) EditorSceneManager.CloseScene(scene, true);
            }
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
