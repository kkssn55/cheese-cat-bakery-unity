using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CheeseCat.Tests
{
    public sealed class ShopPaperTests
    {
        [Test]
        public void CaptionsStayOnOpaquePaperWithPressedAndDisabledColours()
        {
            var parent = new GameObject("HUD review");
            var camera = parent.AddComponent<Camera>();
            camera.enabled = false;
            var art = WorkshopArt.Load();
            var paper = new PaperContrast();
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    var day = new OvenDay();
                    using var hud = new ShopHud(parent.transform, art, () => { }, () => { });
                    hud.Connect(() => { }, () => { }, () => { }, () => { });
                    hud.Fit(new Rect(0,0,Acceptance.CompactWidth, Acceptance.CompactHeight),
                        Acceptance.CompactWidth, Acceptance.CompactHeight,1);
                    hud.SoundLabel(true);
                    hud.HapticsLabel(true);
                    void Check()
                    {
                        Canvas.ForceUpdateCanvases();
                        var labels = hud.Safe.GetComponentsInChildren<Text>();
                        Assert.That(labels, Is.Not.Empty);
                        foreach (var t in labels)
                        {
                            Assert.That(t.text, Is.Not.Empty);
                            var under = t.transform.parent.GetComponent<Image>();
                            Assert.That(under, Is.Not.Null, t.name);
                            paper.Check(t,under);
                        }
                    }
                    Check();
                    paper.Check(art.down,Rect.MinMaxRect(.18f,.18f,.82f,.52f),ShopHud.Ink,Color.white);
                    hud.Show(true);
                    var meter = hud.Safe.Find("Shift/Oven timer");
                    var heat = meter.Find("Heat").GetComponent<Image>();
                    var band = meter.Find("Perfect interval").GetComponent<RawImage>();
                    var shade = hud.Safe.parent.Find("Receipt shade").GetComponent<Image>();
                    Assert.That(meter.GetComponent<Image>().sprite, Is.SameAs(art.bar));
                    const string paperPath = "Assets/Art/Interface/interface/";
                    Assert.That(UnityEditor.AssetDatabase.GetAssetPath(art.bar.texture), Is.EqualTo(paperPath+"oven_track.png"));
                    Assert.That(UnityEditor.AssetDatabase.GetAssetPath(art.fill.texture), Is.EqualTo(paperPath+"oven_fill.png"));
                    var remainder = meter.Find("Remainder").GetComponent<RawImage>();
                    Assert.That(remainder.texture, Is.SameAs(art.remainder.texture));
                    Assert.That(band.texture, Is.SameAs(art.perfect.texture));
                    Assert.That(shade.sprite, Is.SameAs(art.receiptPaper));
                    Assert.That(shade.raycastTarget, Is.True);
                    // The last three grey columns still need both stitched rows at 5500 ms.
                    // The two sheets have different motifs. Check their crops independently
                    // against the approved 350px source, without rounding the screen rect.
                    Assert.That(remainder.texture.width, Is.EqualTo(350), remainder.name);
                    Assert.That(remainder.texture.height, Is.EqualTo(133), remainder.name);
                    Assert.That(remainder.uvRect,
                        Is.EqualTo(new Rect(136f/350f, .195f, (283f-136f)/350f, .43f)), remainder.name);
                    Assert.That(band.uvRect, Is.EqualTo(new Rect(.38f,.195f,.434f,.43f)), band.name);
                    foreach (var segment in new[] { remainder, band })
                    {
                        Assert.That(segment.texture.width, Is.EqualTo(art.bar.texture.width), segment.name);
                        Assert.That(segment.texture.height, Is.EqualTo(art.bar.texture.height), segment.name);
                        Assert.That(segment.color, Is.EqualTo(Color.white), segment.name);
                        Assert.That(segment.raycastTarget, Is.False, segment.name);
                    }
                    foreach (var image in hud.Safe.parent.GetComponentsInChildren<Image>(true))
                        Assert.That(image.sprite, Is.Not.Null, image.name);
                    foreach (var image in hud.Safe.parent.GetComponentsInChildren<RawImage>(true))
                        Assert.That(image.texture, Is.Not.Null, image.name);
                    Assert.That(heat.sprite.texture, Is.SameAs(art.fill.texture));
                    Assert.That(heat.type, Is.EqualTo(Image.Type.Filled));
                    Assert.That(heat.fillMethod, Is.EqualTo(Image.FillMethod.Horizontal));
                    var stamp = hud.Safe.Find("Shift/Goal").GetComponent<Image>();
                    void CheckStep(string action, OvenDay shown = null)
                    {
                        var d = shown ?? day;
                        hud.Display(d,view,0);
                        Check();
                        Assert.That(shade.gameObject.activeInHierarchy, Is.EqualTo(d.Settling));
                        Assert.That(meter.gameObject.activeInHierarchy, Is.EqualTo(d.Phase == Service.Baking));
                        Assert.That(hud.Action.gameObject.activeInHierarchy, Is.EqualTo(action.Length > 0));
                        Assert.That(hud.Action.GetComponentInChildren<Text>(true).text, Is.EqualTo(action));
                        Assert.That(hud.Safe.Find("Shift/Today").GetComponentInChildren<Text>(true).text,
                            Is.EqualTo($"{d.Round}판 {(d.RoundLeftMs+999)/1000}초"));
                        if (d.Phase == Service.Baking && action.Length > 0)
                        {
                            Assert.That(hud.Action.image.rectTransform.anchorMin.x, Is.EqualTo(.5f));
                            Assert.That(hud.Action.image.rectTransform.anchoredPosition.x, Is.Zero);
                        }
                        if (d.Phase != Service.Baking) return;
                        Assert.That(heat.fillAmount, Is.EqualTo(Mathf.Min(1f,(float)d.Elapsed/d.BakeMs)).Within(.0001f));
                        Assert.That(heat.color, Is.EqualTo((Color)ShopHud.FillColour(d.Heat)));
                        Assert.That(meter.GetComponentInChildren<Text>().text,
                            Is.EqualTo(Mathf.CeilToInt(d.RemainingMs/1000f)+"초"));
                    }
                    // Day 1 opens with exactly one cheese guest (issue #4 §3).
                    Assert.That(day.Waiting, Is.EqualTo(1));
                    CheckStep("반죽하기");
                    Assert.That(hud.Safe.GetComponentsInChildren<Text>().Count(
                        label => label.text == day.Ticket.Name + " 주세요"), Is.EqualTo(1));
                    Assert.That(day.Use(Station.Board));
                    CheckStep("");
                    day.Advance(OvenDay.KneadMs);
                    CheckStep("오븐에 쏙");
                    Assert.That(day.Use(Station.Hearth));
                    CheckStep("");
                    day.Advance(730);
                    CheckStep("");
                    day.Advance(OvenDay.FanGapMs-730);
                    CheckStep("부채질");
                    Assert.That(day.Use(Station.Hearth));
                    CheckStep("");
                    day.Advance(day.UnderMs-day.Elapsed-1);
                    CheckStep("부채질");
                    Assert.That(heat.color.g, Is.GreaterThan(.7f));
                    Assert.That(heat.color.b, Is.LessThan(.4f));
                    day.Advance(1);
                    // From 0.70T the tray can be taken out, so the raw grade is never offered.
                    CheckStep("빵 꺼내기");
                    Assert.That(day.Heat, Is.EqualTo(BakeGrade.Under));
                    Assert.That(hud.Action.image.sprite, Is.SameAs(art.honey));
                    Assert.That(stamp.gameObject.activeInHierarchy, Is.False);
                    day.Advance(day.Ticket.Seconds*Grading.PerfectStart-day.Elapsed);
                    CheckStep("빵 꺼내기");
                    Assert.That(day.Heat, Is.EqualTo(BakeGrade.Perfect));
                    Assert.That(hud.Action.image.sprite, Is.SameAs(art.mint));
                    Assert.That(hud.Action.image.color, Is.EqualTo(Color.white));

                    // Probe the late zones on a copy, keeping the real tray perfect.
                    var probe = OvenDay.Restore(day.Snapshot(new BakerPath()),new BakerPath());
                    probe.Advance(day.Ticket.Seconds*Grading.PerfectEnd-probe.Elapsed+1);
                    CheckStep("빵 꺼내기",probe);
                    Assert.That(probe.Heat, Is.EqualTo(BakeGrade.Over));
                    var tint = hud.Action.image.color;
                    Assert.That(tint.r, Is.GreaterThan(tint.g));
                    paper.Check(art.honey,Rect.MinMaxRect(.24f,.23f,.89f,.74f),ShopHud.Ink,
                        tint * hud.Action.colors.pressedColor);
                    Assert.That(heat.color.r, Is.GreaterThan(.8f));
                    Assert.That(heat.color.g, Is.InRange(.5f,.75f));
                    probe.Advance(probe.BurnMs-probe.Elapsed);
                    CheckStep("버리기",probe);
                    Assert.That(probe.Heat, Is.EqualTo(BakeGrade.Burnt));
                    Assert.That(heat.color.r, Is.GreaterThan(.8f));
                    Assert.That(heat.color.g, Is.LessThan(.4f));
                    Assert.That(heat.fillAmount, Is.EqualTo(1f));

                    Assert.That(day.Use(Station.Hearth));
                    Assert.That(day.Grade, Is.EqualTo(BakeGrade.Perfect));
                    CheckStep("건네기");
                    Assert.That(stamp.color, Is.EqualTo(Color.white));
                    Assert.That(day.Use(Station.Counter));
                    CheckStep("");
                    day.Advance(OvenDay.ServeMs);
                    CheckStep("");
                    day.Advance(OvenDay.CheerMs);
                    // No guest is waiting, so there is no bubble and no action.
                    CheckStep("");
                    Assert.That(hud.Safe.Find("Shift/Ticket").gameObject.activeInHierarchy, Is.False);
                    Assert.That(hud.Safe.Find("Shift/Sales").GetComponentInChildren<Text>().text,
                        Is.EqualTo(day.RoundTally.gold.ToString()));

                    void Settled(string title, string button)
                    {
                        CheckStep("");
                        Assert.That(hud.Tomorrow.gameObject.activeInHierarchy);
                        Assert.That(shade.color.a, Is.EqualTo(.35f).Within(.001f));
                        Assert.That(shade.transform.GetSiblingIndex(), Is.LessThan(hud.Safe.GetSiblingIndex()));
                        Assert.That(hud.Safe.GetComponentsInChildren<Button>(), Is.EquivalentTo(new[] { hud.Tomorrow }));
                        var texts = hud.Safe.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();
                        Assert.That(texts, Does.Contain(title));
                        Assert.That(texts, Does.Contain(button));
                        Assert.That(texts, Does.Contain(ShopHud.Receipt(day,out _,out _)));
                    }
                    day.Advance(day.RoundLeftMs);
                    Assert.That(day.Phase, Is.EqualTo(Service.Recess));
                    Settled("1판 정산","다음 판 시작");
                    Assert.That(ShopHud.Receipt(day,out _,out _), Does.StartWith("빵 1개 · 최고 콤보 1 · 평판 그대로\n완벽 1 · 보통 0 · 덜 익음 0 · 타 버림 0\n"));
                    Assert.That(hud.Safe.Find("Shift/Sales").gameObject.activeInHierarchy, Is.False);
                    hud.Show(false);
                    Assert.That(shade.gameObject.activeInHierarchy, Is.False);
                    hud.Show(true);
                    Assert.That(day.NextRound());
                    Assert.That(day.Round, Is.EqualTo(2));
                    // Leave rounds two and three unattended: guests leave, and the day still closes.
                    while (!day.Closed)
                    {
                        if (day.Phase == Service.Recess) Assert.That(day.NextRound());
                        else day.Advance(1000);
                    }
                    Settled("1일째 영업 끝","내일 문 열기");
                    // Unattended rounds lose guests: the card names the change and who left,
                    // spells grades out and keeps single spaces between items.
                    string card = ShopHud.Receipt(day,out _,out _);
                    Assert.That(day.DayTally.left, Is.GreaterThan(0));
                    Assert.That(card, Does.Contain($"평판 {day.DayTally.reputation} (떠난 손님 {day.DayTally.left}명)"));
                    Assert.That(card, Does.Not.Contain("  "));
                    Assert.That(card, Does.Not.Contain("날빵").And.Not.Contain(" 탐 "));
                    Assert.That(day.Tomorrow());
                    CheckStep("반죽하기");

                    // Two cards can have exactly the same totals. Still update the heading and action.
                    for (int n = 1; n <= OvenDay.Rounds; n++)
                    {
                        var saved = new DaySave { round = n, phase = n == OvenDay.Rounds ? Service.Closed : Service.Recess,
                            clock = OvenDay.RoundMs, nextGuest = -2 };
                        day = OvenDay.Restore(saved, new BakerPath());
                        Settled(n == OvenDay.Rounds ? "1일째 영업 끝" : n + "판 정산",
                            n == OvenDay.Rounds ? "내일 문 열기" : "다음 판 시작");
                    }
                    paper.Report();
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(Acceptance.CompactWidth, Acceptance.CompactHeight)]
        [TestCase(Acceptance.WideWidth, Acceptance.WideHeight)]
        public void HapticsToggleFollowsTheSoundToggle(int width, int height)
        {
            var parent = new GameObject("Haptics review");
            var camera = parent.AddComponent<Camera>();
            camera.enabled = false;
            var art = WorkshopArt.Load();
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    int sounds = 0, pulses = 0;
                    using var hud = new ShopHud(parent.transform, art, () => { }, () => { });
                    hud.Connect(() => { }, () => { }, () => sounds++, () => pulses++);
                    hud.Fit(new Rect(0,0,width,height),width,height,1);
                    hud.Show(true);

                    // Same paper and size as the sound toggle; the label names the current state.
                    Assert.That(hud.Haptics.name, Is.EqualTo("Haptics"));
                    Assert.That(hud.Haptics.image.sprite, Is.SameAs(hud.Sound.image.sprite));
                    Assert.That(hud.Haptics.image.rectTransform.sizeDelta, Is.EqualTo(hud.Sound.image.rectTransform.sizeDelta));
                    var label = hud.Haptics.GetComponentInChildren<Text>(true);
                    hud.HapticsLabel(true);
                    Assert.That(label.text, Is.EqualTo("진동 켜짐"));
                    hud.HapticsLabel(false);
                    Assert.That(label.text, Is.EqualTo("진동 꺼짐"));
                    hud.SoundLabel(true);
                    Assert.That(hud.Sound.GetComponentInChildren<Text>(true).text, Is.EqualTo("소리 켜짐"));

                    // Its own handler, not the sound one.
                    hud.Haptics.onClick.Invoke();
                    Assert.That((sounds, pulses), Is.EqualTo((0, 1)));
                    hud.Sound.onClick.Invoke();
                    Assert.That((sounds, pulses), Is.EqualTo((1, 1)));

                    static Rect Bounds(Component c)
                    {
                        var v = new Vector3[4];
                        ((RectTransform)c.transform).GetWorldCorners(v);
                        return Rect.MinMaxRect(v[0].x,v[0].y,v[2].x,v[2].y);
                    }
                    var day = new OvenDay();
                    void NoOverlap()
                    {
                        hud.Display(day,view,0);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(hud.Haptics.gameObject.activeInHierarchy, Is.True, day.Phase.ToString());
                        var mine = Bounds(hud.Haptics);
                        Assert.That(Mathf.Min(mine.width,mine.height), Is.GreaterThanOrEqualTo(Acceptance.MinTouchPoints));
                        // Fixed-anchor neighbours only. The paw guide follows the 3D camera, which is not
                        // framed here; the player check counts overlaps of every button on real frames.
                        foreach (var other in new[] { hud.Home, hud.Sound, hud.Action })
                            if (other.gameObject.activeInHierarchy)
                                Assert.That(mine.Overlaps(Bounds(other)), Is.False, other.name + " in " + day.Phase);
                    }
                    NoOverlap();
                    Assert.That(day.Use(Station.Board));
                    day.Advance(OvenDay.KneadMs);
                    NoOverlap();
                    Assert.That(day.Use(Station.Hearth));
                    // Fan-ready (3,733ms, as in the player's fan-ready shot): the centred oven action
                    // is the closest neighbour at 640 wide.
                    day.Advance(3733);
                    Assert.That(day.CanFan);
                    hud.Display(day,view,0);
                    Assert.That(hud.Action.gameObject.activeInHierarchy);
                    NoOverlap();

                    // Like the sound toggle, it leaves the settlement card with only its button.
                    var idle = new OvenDay();
                    for (int s = 0; !idle.Settling; s++)
                    {
                        Assert.That(s, Is.LessThan(120));
                        idle.Advance(1000);
                    }
                    hud.Display(idle,view,0);
                    Assert.That(hud.Haptics.gameObject.activeInHierarchy, Is.False);
                    Assert.That(hud.Sound.gameObject.activeInHierarchy, Is.False);
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void ShiftUsesTheReviewedPaperAndUntintedStitches()
        {
            var art = WorkshopArt.Load();
            void Verify(Sprite sprite, string name, string digest)
            {
                string path = UnityEditor.AssetDatabase.GetAssetPath(sprite.texture);
                Assert.That(path, Is.EqualTo("Assets/Art/Atelier/" + name + ".png"));
                var settings = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
                Assert.That(settings.textureCompression, Is.EqualTo(UnityEditor.TextureImporterCompression.Uncompressed));
                Assert.That(settings.mipmapEnabled, Is.False);
                Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Bilinear));
                using var sha = System.Security.Cryptography.SHA256.Create();
                string hash = System.BitConverter.ToString(sha.ComputeHash(System.IO.File.ReadAllBytes(path)));
                Assert.That(hash.Replace("-","").ToLowerInvariant(), Is.EqualTo(digest), path);
            }
            Verify(art.remainder, "OvenRemainder", "71676bea01701e896fd861c32b5daab8e104120a9d3d0e9cf9dd8b5ca11432fc");
            Verify(art.perfect, "OvenPerfect", "f078c375dda589a48d6353fbd06cdd30d7de56661860816aef9108e9b2a60ae9");
            Verify(art.receiptPaper, "ReceiptPaper", "f341b0a58e5f7d7065ca0729de18bf193ca133cb4fd1b844eee962bb3c021940");

            // Palette is now baked into the pixels. Check colour and constant chroma
            // throughout the interior, not the RawImage's (white) vertex colour.
            foreach (var sprite in new[] { art.remainder, art.perfect })
            {
                var png = new Texture2D(2,2,TextureFormat.RGBA32,false);
                try
                {
                    string path = UnityEditor.AssetDatabase.GetAssetPath(sprite.texture);
                    Assert.That(png.LoadImage(System.IO.File.ReadAllBytes(path)), Is.True);
                    var pixels = png.GetPixels32();
                    var interior = pixels.Where((p,i) => i%png.width >= 133 && i%png.width < 285 &&
                        i/png.width >= 34 && i/png.width < 75).ToArray();
                    Assert.That(interior, Is.Not.Empty);
                    Assert.That(interior.All(p => p.a == 255), Is.True);
                    Assert.That(interior.Max(p => p.g) - interior.Min(p => p.g), Is.GreaterThan(15));
                    Assert.That(interior.Max(p => p.g-p.r) - interior.Min(p => p.g-p.r), Is.LessThanOrEqualTo(1));
                    Assert.That(interior.Max(p => p.g-p.b) - interior.Min(p => p.g-p.b), Is.LessThanOrEqualTo(1));
                    if (sprite == art.perfect)
                        Assert.That(interior.All(p => p.g > p.r+30 && p.g > p.b+20), Is.True);
                    else
                        Assert.That(interior.All(p => Mathf.Abs(p.r-p.g)<24 && Mathf.Abs(p.g-p.b)<24 && p.r<160), Is.True);
                }
                finally { Object.DestroyImmediate(png); }
            }
        }

        [Test]
        public void JsonCheckpointResumesWithDoughAndMatchingLocation()
        {
            var day = new OvenDay();
            var path = new BakerPath();
            path.Restore(BakerPath.BoardX, BakerPath.BoardZ, -90);
            day.Use(Station.Board);
            day.Advance(OvenDay.KneadMs);
            var json = JsonUtility.ToJson(day.Snapshot(path));
            var resume = new BakerPath();
            var copy = OvenDay.Restore(JsonUtility.FromJson<DaySave>(json),resume);
            Assert.That(copy.Phase, Is.EqualTo(Service.Dough));
            Assert.That(copy.Target, Is.EqualTo(Station.Hearth));
            Assert.That(resume.X, Is.EqualTo(path.X));
            Assert.That(resume.Z, Is.EqualTo(path.Z));
            Assert.That(resume.Yaw, Is.EqualTo(path.Yaw));
        }
    }
}
