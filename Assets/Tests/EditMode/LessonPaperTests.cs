using System.Collections.Generic;
using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CheeseCat.Tests
{
    // Issue #14: the onboarding keeps the shop's paper rules (contrast 4.5 on opaque paper, 44 px
    // targets, no overlaps) at the compact 640×360 size, in every lesson state.
    public sealed class LessonPaperTests
    {
        static Rect Bounds(Component c)
        {
            var v = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(v);
            return Rect.MinMaxRect(v[0].x,v[0].y,v[2].x,v[2].y);
        }

        [Test]
        public void LessonsUseReviewedPaperReadableLetteringAndClearSpace()
        {
            var parent = new GameObject("Lesson review");
            var camera = parent.AddComponent<Camera>();
            camera.enabled = false;
            var art = WorkshopArt.Load();
            var paper = new PaperContrast();
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    using var hud = new ShopHud(parent.transform, art, () => { }, () => { });
                    hud.Connect(() => { }, () => { }, () => { }, () => { });
                    hud.ConnectLessons(() => { }, () => { }, () => { });
                    hud.Fit(new Rect(0,0,Acceptance.CompactWidth,Acceptance.CompactHeight),
                        Acceptance.CompactWidth,Acceptance.CompactHeight,1);
                    hud.SoundLabel(true);
                    hud.HapticsLabel(true);
                    var lessons = new Onboarding();
                    var day = new OvenDay();
                    var parts = new[] { "Profile card", "Skip lessons", "Coach", "Skip", "Lesson card" };

                    void Check(bool inside)
                    {
                        hud.Show(inside);
                        if (inside) hud.Display(day,view,0);
                        hud.ShowLessons(lessons,day,inside);
                        Canvas.ForceUpdateCanvases();
                        foreach (var t in hud.Safe.GetComponentsInChildren<Text>())
                        {
                            Assert.That(t.text, Is.Not.Empty, t.transform.parent.name);
                            var under = t.transform.parent.GetComponent<Image>();
                            Assert.That(under, Is.Not.Null, t.transform.parent.name);
                            paper.Check(t,under);
                        }
                        foreach (var b in hud.Safe.GetComponentsInChildren<Button>())
                        {
                            var r = Bounds(b);
                            Assert.That(Acceptance.FitsTouch(Mathf.Min(r.width,r.height),1), Is.True, b.name);
                        }
                        // No lesson element touches another visible control or label. The floating
                        // guides and the oven gauge follow the 3D camera, so the player check covers them.
                        var layer = hud.Safe.Find(inside ? "Shift" : "Welcome");
                        var camera3D = new[] { "Ticket", "Goal", "Oven timer" };
                        var visible = layer.Cast<Transform>().Where(t => t.gameObject.activeSelf && !camera3D.Contains(t.name)).ToList();
                        foreach (var part in visible.Where(t => parts.Contains(t.name)))
                            foreach (var other in visible.Where(o => o != part))
                                Assert.That(Bounds(part).Overlaps(Bounds(other)), Is.False, part.name + " / " + other.name);
                    }

                    Transform Find(string path) => hud.Safe.Find(path);
                    bool Shown(string path) => Find(path).gameObject.activeInHierarchy;
                    string Coach() => Find("Shift/Coach").GetComponentInChildren<Text>().text;

                    // Welcome: name, five coats and skip.
                    Check(false);
                    Assert.That(Shown("Welcome/Profile card") && Shown("Welcome/Skip lessons"));
                    Assert.That(hud.Coats.Length, Is.EqualTo(5));
                    for (int i = 0; i < hud.Coats.Length; i++)
                    {
                        Assert.That(hud.Coats[i].image.sprite, Is.SameAs(art.coats[i]));
                        Assert.That(hud.Coats[i].image.preserveAspect);
                    }
                    hud.Choose(Coat.Calico);
                    var ticks = hud.Coats.Select(c => c.transform.Find("Chosen").gameObject.activeSelf).ToArray();
                    Assert.That(ticks, Is.EqualTo(new[] { false, true, false, false, false }));
                    Assert.That(hud.Coats[1].transform.Find("Chosen").GetComponent<Image>().sprite, Is.SameAs(art.tick));
                    Assert.That(hud.NameField.characterLimit, Is.EqualTo(Onboarding.MaxName));
                    Assert.That(hud.NameField.text, Is.EqualTo(Onboarding.DefaultName));
                    Assert.That(hud.NameField.onValidateInput("",0,'\uD83D'), Is.EqualTo('\0'));
                    Assert.That(hud.NameField.onValidateInput("",0,'\n'), Is.EqualTo('\0'));
                    Assert.That(hud.NameField.onValidateInput("",0,'보'), Is.EqualTo('보'));
                    var field = Bounds(hud.NameField);
                    Assert.That(Acceptance.FitsTouch(Mathf.Min(field.width,field.height),1), Is.True, "Name field");
                    Assert.That(art.ribbon, Is.SameAs(hud.NameField.targetGraphic.GetComponent<Image>().sprite));
                    paper.Check(art.honey,Rect.MinMaxRect(.24f,.23f,.89f,.74f),ShopHud.Ink,new Color(.89f,.89f,.89f,1));

                    // Shift: one coach line per step of the first order.
                    Assert.That(lessons.Begin("보리",hud.Chosen));
                    var seen = new List<string>();
                    void Step(string expected)
                    {
                        lessons.Follow(day);
                        day.AssistMs = lessons.Assist(day);
                        Check(true);
                        Assert.That(Shown("Shift/Coach"), Is.EqualTo(expected.Length > 0));
                        if (expected.Length > 0) Assert.That(Coach(), Is.EqualTo(expected));
                        Assert.That(Shown("Shift/Skip"), Is.EqualTo(!day.Settling && day.Phase != Service.Baking));
                        seen.Add(expected);
                    }
                    Step("반죽부터 해요");
                    Assert.That(day.Use(Station.Board));
                    Step("반죽하고 있어요");
                    day.Advance(OvenDay.KneadMs);
                    Step("오븐에 넣어요");
                    Assert.That(day.Use(Station.Hearth));
                    Step("조금만 기다려요");
                    day.Advance(OvenDay.FanGapMs);
                    Step("부채질해 봐요");
                    day.Advance(day.UnderMs - day.Elapsed);
                    Step("조금 더 구워요");
                    day.Advance(4900 - day.Elapsed);
                    Step("지금 꺼내요!");
                    Assert.That(hud.Action.image.sprite, Is.SameAs(art.mint));
                    Assert.That(day.Use(Station.Hearth));
                    Step("손님께 건네요");
                    Assert.That(day.Use(Station.Counter));
                    Step("손님이 기뻐해요");
                    day.Advance(OvenDay.ServeMs + OvenDay.CheerMs);
                    Step("곧 첫 정산해요");
                    day.Advance(day.RoundLeftMs);
                    Step("");
                    Assert.That(Shown("Shift/Till receipt"));
                    Assert.That(hud.Tomorrow.GetComponentInChildren<Text>().text, Is.EqualTo(ShopHud.PaydayWords));

                    // First settlement cards: gift and pot, decoration, share. The room stays unshaded.
                    var shade = hud.Safe.parent.Find("Receipt shade");
                    Assert.That(lessons.Collect(day));
                    Check(true);
                    Assert.That(Shown("Shift/Lesson card") && !Shown("Shift/Till receipt") && !shade.gameObject.activeSelf);
                    Assert.That(hud.Go.GetComponentInChildren<Text>().text, Is.EqualTo("화분 놓기"));
                    Assert.That(hud.Later.GetComponentInChildren<Text>().text, Is.EqualTo(ShopHud.SkipWords));
                    Assert.That(hud.Go.interactable);
                    Assert.That(lessons.PlacePot(day));
                    Check(true);
                    Assert.That(hud.Go.GetComponentInChildren<Text>().text, Is.EqualTo("보상 받기"));
                    Assert.That(lessons.ClaimDecor(day));
                    Check(true);
                    Assert.That(Shown("Shift/Lesson card/Portrait"));
                    Assert.That(Find("Shift/Lesson card/Portrait").GetComponent<Image>().sprite, Is.SameAs(art.coats[(int)Coat.Calico]));
                    Assert.That(hud.Go.GetComponentInChildren<Text>().text, Is.EqualTo("공유하기"));
                    Assert.That(hud.Later.GetComponentInChildren<Text>().text, Is.EqualTo("다음에"));
                    Assert.That(ShopHud.LessonBody(lessons,day), Is.EqualTo("보리\n1일째 첫 영업\n완벽 1, 골드 17"));
                    Assert.That(lessons.Share(false));
                    Check(true);
                    Assert.That(Shown("Shift/Till receipt") && !Shown("Shift/Lesson card") && shade.gameObject.activeSelf);
                    Assert.That(hud.Tomorrow.GetComponentInChildren<Text>().text, Is.EqualTo("다음 판 시작"));

                    // A pot that cannot be paid shows a disabled button on the same reviewed paper.
                    var poor = new Onboarding();
                    var empty = new OvenDay();
                    Assert.That(poor.Begin("",Coat.Milk));
                    empty.Advance(OvenDay.RoundMs);
                    Assert.That(poor.Follow(empty) && poor.Collect(empty) && empty.Spend(empty.Gold));
                    lessons = poor;
                    day = empty;
                    Check(true);
                    Assert.That(hud.Go.interactable, Is.False);

                    // Returning players and skipped lessons show none of it.
                    lessons = Onboarding.Finished();
                    Check(false);
                    Assert.That(!Shown("Welcome/Profile card") && !Shown("Welcome/Skip lessons"));
                    Check(true);
                    Assert.That(!Shown("Shift/Coach") && !Shown("Shift/Skip") && !Shown("Shift/Lesson card"));

                    foreach (var image in hud.Safe.parent.GetComponentsInChildren<Image>(true))
                        Assert.That(image.sprite, Is.Not.Null, image.name);
                    Assert.That(art.pot, Is.Not.Null);
                    Assert.That(view.Pot.gameObject.activeSelf, Is.False);
                    Assert.That(view.Pot.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterial.shader == art.biscuit));
                    paper.Report();
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
