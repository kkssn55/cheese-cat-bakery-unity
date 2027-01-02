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
                    PaperContrast.Fit(hud,new Rect(0,0,Acceptance.CompactWidth, Acceptance.CompactHeight),
                        Acceptance.CompactWidth, Acceptance.CompactHeight,1);
                    hud.Connect(() => { }, () => { }, () => { }, () => { });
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
                            paper.Check(t,art.theme);
                        }
                    }
                    Check();
                    hud.Show(true);
                    var meter=hud.Safe.Find("Shift/Oven timer");
                    var heat=meter.Find("Remainder/Heat").GetComponent<PaperSurface>();
                    var band=meter.Find("Perfect interval").GetComponent<PaperSurface>();
                    var rest=meter.Find("Remainder").GetComponent<PaperSurface>();
                    var shade=hud.Safe.parent.Find("Receipt shade").GetComponent<Image>();
                    Assert.That(meter.GetComponent<PaperSurface>().role,Is.EqualTo(PaperRole.Chip));
                    Assert.That(band.fill,Is.EqualTo(Pigment.Mint500));
                    Assert.That(rest.fill,Is.EqualTo(Pigment.Cream200));
                    Assert.That(shade.sprite,Is.SameAs(art.receiptPaper));
                    Assert.That(shade.raycastTarget);
                    foreach (var track in new[]{rest,band})
                    {
                        Assert.That(track.Ground.sprite.texture,Is.SameAs(art.theme.capsule.texture));
                        Assert.That(track.Ground.hasBorder && !track.Ground.raycastTarget);
                        Assert.That(track.Ground.rectTransform.rect.height,Is.EqualTo(art.theme.gaugeHeight).Within(.01f));
                    }
                    foreach (var image in hud.Safe.parent.GetComponentsInChildren<Image>(true))
                        Assert.That(image.sprite,Is.Not.Null,image.name);
                    foreach (var image in hud.Safe.parent.GetComponentsInChildren<RawImage>(true))
                        Assert.That(image.texture,Is.Not.Null,image.name);
                    var face=hud.Action.GetComponent<PaperSurface>();
                    Assert.That(heat.Ground.sprite.texture,Is.SameAs(art.theme.capsule.texture));
                    Assert.That(heat.Ground.type,Is.EqualTo(Image.Type.Sliced));
                    float Portion() => heat.Ground.rectTransform.rect.width/rest.Ground.rectTransform.rect.width;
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
                        Assert.That(Portion(), Is.EqualTo(Mathf.Min(1f,(float)d.Elapsed/d.BakeMs)).Within(.0001f));
                        var zone=d.Heat==BakeGrade.Burnt ? Pigment.Cocoa600 :
                            d.Heat==BakeGrade.Over ? Pigment.Cheese600 : Pigment.Cheese400;
                        Assert.That(heat.fill,Is.EqualTo(zone));
                        Assert.That(heat.Ground.color,Is.EqualTo((Color)art.theme[zone]));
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
                    Assert.That(heat.Ground.color.g, Is.GreaterThan(.7f));
                    Assert.That(heat.Ground.color.b, Is.LessThan(.4f));
                    day.Advance(1);
                    // From 0.70T the tray can be taken out, so the raw grade is never offered.
                    CheckStep("빵 꺼내기");
                    Assert.That(day.Heat, Is.EqualTo(BakeGrade.Under));
                    Assert.That(face.fill,Is.EqualTo(Pigment.Cheese400));
                    Assert.That(stamp.gameObject.activeInHierarchy, Is.False);
                    day.Advance(day.Ticket.Seconds*Grading.PerfectStart-day.Elapsed);
                    CheckStep("빵 꺼내기");
                    Assert.That(day.Heat, Is.EqualTo(BakeGrade.Perfect));
                    Assert.That(face.fill,Is.EqualTo(Pigment.Mint500));
                    Assert.That(face.Ground.color,Is.EqualTo((Color)art.theme[Pigment.Mint500]));

                    // Probe the late zones on a copy, keeping the real tray perfect.
                    var probe = OvenDay.Restore(day.Snapshot(new BakerPath()),new BakerPath());
                    probe.Advance(day.Ticket.Seconds*Grading.PerfectEnd-probe.Elapsed+1);
                    CheckStep("빵 꺼내기",probe);
                    Assert.That(probe.Heat, Is.EqualTo(BakeGrade.Over));
                    Assert.That(face.fill,Is.EqualTo(Pigment.Cheese500));
                    paper.Check(hud.Action.GetComponentInChildren<Text>(),art.theme);
                    Assert.That(heat.Ground.color.r, Is.GreaterThan(.8f));
                    Assert.That(heat.Ground.color.g, Is.InRange(.5f,.75f));
                    probe.Advance(probe.BurnMs-probe.Elapsed);
                    CheckStep("버리기",probe);
                    Assert.That(probe.Heat, Is.EqualTo(BakeGrade.Burnt));
                    Assert.That(heat.Ground.color,Is.EqualTo((Color)art.theme[Pigment.Cocoa600]));
                    Assert.That(Portion(), Is.EqualTo(1f));

                    Assert.That(day.Use(Station.Hearth));
                    Assert.That(day.Grade, Is.EqualTo(BakeGrade.Perfect));
                    CheckStep("건네기");
                    Assert.That(stamp.GetComponent<PaperSurface>().role,Is.EqualTo(PaperRole.Icon));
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
                        Assert.That(shade.color.a, Is.EqualTo(art.theme.dimOpacity).Within(.002f));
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
                    // The rush menu, like settlement, dims the existing room.
                    Assert.That(shade.gameObject.activeInHierarchy);
                    Assert.That(shade.color.a,Is.EqualTo(art.theme.dimOpacity).Within(.002f));
                    Assert.That(hud.Open.gameObject.activeInHierarchy);
                    Assert.That(hud.Tomorrow.gameObject.activeInHierarchy,Is.False);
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

        [TestCase(Acceptance.CompactWidth, Acceptance.CompactHeight, 1f)]
        [TestCase(Acceptance.WideWidth, Acceptance.WideHeight, 1f)]
        [TestCase(1136, 640, 2.0375f)]
        [TestCase(2622, 1206, 3f)]
        public void HapticsToggleFollowsTheSoundToggle(int width, int height, float density)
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
                    PaperContrast.Fit(hud,new Rect(0,0,width,height),width,height,density);
                    hud.Connect(() => { }, () => { }, () => sounds++, () => pulses++);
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
                        Assert.That(Mathf.Min(mine.width,mine.height), Is.GreaterThanOrEqualTo(art.theme.touch*density-.01f));
                        // Fixed-anchor neighbours only. The paw guide follows the 3D camera, which is not
                        // framed here; the player check counts overlaps of every button on real frames.
                        foreach (var other in new[] { hud.Home, hud.Sound, hud.Action })
                            if (other.gameObject.activeInHierarchy)
                            {
                                var box=Bounds(other);
                                float gap=Mathf.Max(mine.xMin-box.xMax,box.xMin-mine.xMax);
                                Assert.That(gap+.1f,Is.GreaterThanOrEqualTo(art.theme.gap*hud.Safe.lossyScale.x),
                                    other.name+" in "+day.Phase);
                            }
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
        public void ArchivedPaperMasksKeepTheirOriginalArtwork()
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
