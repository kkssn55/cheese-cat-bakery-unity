using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static CheeseCat.Acceptance;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CheeseCat.Tests
{
    public sealed class BakeryViewTests
    {
        const long Start = 1700000000000;
        long now;
        Scene scene;
        bool closeScene;
        RectTransform safe;
        BakeryLoop loop;
        BakeryPanel view;
        string saved;
        BakeryEntry entry;

        [SetUp]
        public void OpenCounter()
        {
            now = Start;
            const string path = "Assets/Tests/Fixtures/CounterStudy.unity";
            scene = SceneManager.GetSceneByPath(path);
            closeScene = !scene.isLoaded;
            if (closeScene) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            entry = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<BakeryEntry>()).Single();
            safe = new GameObject("Test viewport", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.sizeDelta = new Vector2(CompactWidth, CompactHeight);
            loop = new BakeryLoop(now);
            saved = null;
            view = entry.CreateCounter(safe, loop, () => now,
                () => saved = JsonUtility.ToJson(loop.Snapshot()), () => { });
            view.Arrange(CompactWidth, CompactHeight);
        }

        [TearDown]
        public void CloseCounter()
        {
            if (safe != null) UnityEngine.Object.DestroyImmediate(safe.gameObject);
            if (closeScene && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }

        Button Find(string name) => safe.GetComponentsInChildren<Button>().Single(b => b.name == name);

        void Press(string name)
        {
            var b = Find(name);
            Assert.That(b.interactable && b.gameObject.activeInHierarchy, Is.True, name);
            b.onClick.Invoke();
        }

        void To(int ms)
        {
            now = Start + ms;
            view.Update(now, true);
        }

        Image Picture(string name) => safe.GetComponentsInChildren<Image>().Single(i => i.name == name);
        bool Visible(string name) => safe.GetComponentsInChildren<Image>().Any(i => i.name == name);
        string Message => safe.GetComponentsInChildren<Text>().Single(t => t.name == "Order").text;

        void Reopen()
        {
            UnityEngine.Object.DestroyImmediate(safe.GetChild(0).gameObject);
            loop = new BakeryLoop(now, JsonUtility.FromJson<BakerySave>(saved));
            view = entry.CreateCounter(safe, loop, () => now,
                () => saved = JsonUtility.ToJson(loop.Snapshot()), () => { });
            view.Arrange(safe.sizeDelta.x, safe.sizeDelta.y);
        }

        [Test]
        public void GuestCanReceiveOnlyTheFinishedOrderOnceAcrossRestarts()
        {
            var paper = new PaperContrast();
            Assert.That(Find("First guest").interactable, Is.False);
            Assert.That(Message, Does.Contain("치즈빵"));
            Press("밀가루");
            Assert.That(Message, Does.Contain("우유"));
            CheckLettering(paper);
            Press("우유");
            Press("Oven");
            To(3000);
            Assert.That(Picture("Heat").fillAmount, Is.EqualTo(.5f).Within(.001));
            Assert.That(Picture("Baker pose").sprite.name, Is.EqualTo("pose_oven"));
            Assert.That(Visible("Next action"), Is.False);
            To(5999);
            Reopen();
            Assert.That(Find("First guest").interactable, Is.False);
            To(6000);
            Reopen();
            Assert.That(Find("First guest").image.raycastTarget, Is.True);
            Assert.That(Picture("Baker pose").sprite.name, Is.EqualTo("pose_joy"));
            Assert.That(Picture("Next action").raycastTarget, Is.False);
            Assert.That(Message, Does.Contain("손님"));
            CheckLettering(paper);
            Press("First guest");
            Assert.That(Visible("Thanks"), Is.True);
            Assert.That(Find("First guest").interactable, Is.False);
            Find("First guest").onClick.Invoke();
            Assert.That(loop.Ingredients.Matches(default) && loop.Gold == 0, Is.True);
            To(7900);
            Assert.That(Visible("Thanks") || Visible("First guest"), Is.False);
            Reopen();
            Assert.That(Visible("First guest") || Visible("Next action"), Is.False);
            Assert.That(Message, Does.Contain("계산대"));
            // The last two cold starts restore checkpoints. Away time cannot count as live till ticks.
            To(7900 + 3 * BakeryLoop.TickMs);
            Assert.That(Visible("Next action"), Is.True);
            Assert.That(loop.Gold, Is.EqualTo(3));
            Press("Goal");
            Press("Goal");
            Press("Goal");
            Reopen();
            Assert.That(Message, Does.Contain("투자"));
            Assert.That(loop.Gold, Is.EqualTo(33));
            Press("Goal");
            Press("Select");
            Reopen();
            Assert.That(Visible("Next action") || Visible("First guest"), Is.False);
            Assert.That(loop.CounterUp && loop.Gold == 3, Is.True);
        }

        [Test]
        public void PuddingCannotBeGivenToTheStudentAsCheeseBread()
        {
            Press("우유");
            Press("달걀");
            Press("Oven");
            To(6000);
            Assert.That(Find("First guest").interactable, Is.False);
            Assert.That(Message, Does.Contain("달콤한 발견"));
            Press("Oven");
            Assert.That(Visible("Thanks"), Is.False);
            To(9000);
            Assert.That(Message, Does.Contain("치즈빵"));
            Assert.That(Visible("First guest") && !Visible("Practice"), Is.True);
        }

        [Test]
        public void GuestVisitUsesSceneArtAndRealButtonHandlers()
        {
            var node = Find("Oven");
            Press("밀가루");
            Press("우유");
            Press("Oven");
            Assert.That(Find("Oven").interactable, Is.False);
            To(5999);
            Assert.That(Find("Oven").interactable, Is.False);
            To(6000);
            Assert.That(Find("Oven"), Is.SameAs(node));
            Press("Oven");
            Assert.That(loop.Gold, Is.Zero);
            To(24000);
            Press("Goal");
            Assert.That(loop.Gold, Is.EqualTo(43));
            Press("Goal");
            Assert.That(loop.Gold, Is.EqualTo(3));
            Assert.That(safe.GetComponentsInChildren<Image>().Any(i => i.name == "Flower pot"), Is.True);
            Press("Goal");
            Assert.That(loop.Gold, Is.EqualTo(33));
            Press("Goal");
            Press("Select");
            var restored = new BakeryLoop(now, JsonUtility.FromJson<BakerySave>(saved));
            Assert.That(restored.CounterUp && restored.Plant && restored.Discovered(Bread.Cheese), Is.True);
            Assert.That(restored.Gold, Is.EqualTo(3));
            Assert.That(restored.ClaimIncome() || restored.ClaimPlant(), Is.False);
            Assert.That(Find("Oven"), Is.SameAs(node));
        }

        [Test]
        public void NotesCanFillTasteAndResumeWithoutASecondResult()
        {
            Press("Notes");
            Press("Select");
            Press("Oven");
            To(3400);
            Press("Notes");
            To(6000);
            Press("Close");
            var restored = new BakeryLoop(now, JsonUtility.FromJson<BakerySave>(saved));
            Assert.That(restored.Ready && restored.Serve(), Is.True);
            Assert.That(restored.Serve(), Is.False);
            Assert.That(restored.Gold, Is.Zero);
        }

        [Test]
        public void OfflineReceiptSurvivesAnotherPauseWithoutPayingAgain()
        {
            now += 1800000;
            view.Resume(now);
            var coins = loop.Gold;
            Assert.That(coins, Is.EqualTo(225));
            view.Resume(now + 10);
            Assert.That(safe.GetComponentsInChildren<Text>().Any(t => t.text.Contains("225골드")), Is.True);
            Press("Select");
            Assert.That(loop.Gold, Is.EqualTo(coins));
            Assert.That(view.Back(), Is.False);
        }

        [Test]
        public void PracticeEndsWithReceiptAndRetryWithoutPayingForScore()
        {
            Press("Oven");
            Press("Oven");
            To(6000);
            Press("Oven");
            Press("Practice");
            Press("Oven 0");
            Press("Oven 1");
            To(12000);
            Press("Oven 0");
            Press("Oven 1");
            To(66000);
            Assert.That(loop.BestScore, Is.EqualTo(4));
            Assert.That(loop.Gold, Is.EqualTo(8));
            Press("Select");
            Assert.That(Find("Oven 0").interactable, Is.True);
            Assert.That(view.Back(), Is.True);
            Assert.That(view.Back(), Is.False);
        }

        [TestCase(CompactWidth, CompactHeight, 0, 0, 0, 1)]
        [TestCase(CompactWidth, CompactHeight, CompactCutout, CompactCutout, BottomInset, 1)]
        [TestCase(WideWidth, WideHeight, WideCutout, WideCutout, BottomInset, 1)]
        [TestCase(2556, 1179, 177, 177, 63, 3)]
        [TestCase(1280, 720, 0, 0, 0, 1)]
        public void RealHitRectsStayInsideInsets(int width, int height, int left, int right, int bottom, int scale)
        {
            safe.sizeDelta = new Vector2(width - left - right, height - bottom);
            view.Arrange(safe.sizeDelta.x, safe.sizeDelta.y);
            AssertLayout(MinTouchPoints * scale);
            Press("Notes");
            foreach (var recipe in Recipe.All)
            {
                AssertLayout(MinTouchPoints * scale);
                Press("Next");
            }
            Press("Close");
            Press("Oven");
            Press("Oven");
            To(3000);
            AssertLayout(MinTouchPoints * scale);
            To(6000);
            AssertLayout(MinTouchPoints * scale);
            Press("Oven");
            AssertLayout(MinTouchPoints * scale);
            Press("Practice");
            AssertLayout(MinTouchPoints * scale);
            To(66000);
            AssertLayout(MinTouchPoints * scale);
        }

        void CheckLettering(PaperContrast paper)
        {
            foreach (var label in safe.GetComponentsInChildren<Text>())
            {
                var backing = label.transform.parent.GetComponent<Image>();
                if (backing == null)
                {
                    string name = label.name == "Gold" ? "Wallet" : label.name == "Order" ? "Order bubble"
                        : label.name == "Result" ? "Worktop" : "Paper";
                    backing = safe.GetComponentsInChildren<Image>().Single(i => i.name == name);
                }
                paper.Check(label, backing);
            }
        }

        [Test]
        public void ActualCaptionRectsStayOnLegibleOpaquePaper()
        {
            var paper = new PaperContrast();
            var fields = new SerializedObject(entry);
            foreach (var name in new[] { "open", "pressed" })
                paper.Check((Sprite)fields.FindProperty(name).objectReferenceValue,
                    BakeryEntry.StartCaption, BakeryEntry.StartInk, Color.white);
            CheckLettering(paper);
            Press("Notes");
            foreach (var r in Recipe.All)
            {
                CheckLettering(paper);
                Press("Next");
            }
            Press("Select");
            Press("Oven");
            CheckLettering(paper);
            To(6000);
            CheckLettering(paper);
            Press("Oven");
            CheckLettering(paper);
            Press("Practice");
            CheckLettering(paper);
            To(66000);
            CheckLettering(paper);
            Press("Close");
            Press("Goal");
            Press("Goal");
            Press("Goal");
            Press("Goal");
            CheckLettering(paper);
            Press("Next");
            CheckLettering(paper);
            paper.Report();
        }

        void AssertLayout(int minSize)
        {
            var areas = new List<Rect>();
            foreach (var button in safe.GetComponentsInChildren<Button>())
            {
                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Vector3 min = safe.InverseTransformPoint(corners[0]);
                Vector3 max = safe.InverseTransformPoint(corners[2]);
                var hit = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                Assert.That(Math.Min(hit.width, hit.height), Is.GreaterThanOrEqualTo(minSize), button.name);
                Assert.That(hit.xMin >= safe.rect.xMin && hit.yMin >= safe.rect.yMin &&
                            hit.xMax <= safe.rect.xMax && hit.yMax <= safe.rect.yMax, Is.True, button.name);
                foreach (var other in areas) Assert.That(hit.Overlaps(other), Is.False, button.name);
                areas.Add(hit);
            }
            Assert.That(areas, Is.Not.Empty);
            foreach (var image in safe.GetComponentsInChildren<Image>())
                Assert.That(image.sprite, Is.Not.Null, image.name);
            foreach (var label in safe.GetComponentsInChildren<Text>())
            {
                Assert.That(label.font, Is.Not.Null, label.name);
                Assert.That(label.raycastTarget, Is.False, label.name);
            }
        }
    }
}
