using System;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;

namespace CheeseCat.Tests
{
    public class BakeryThemeTests
    {
        readonly string[] inks = { "FFF9EF", "FFF1D6", "FFE3B3", "FFC93C", "FFB340", "E8930C",
            "4A3428", "7A5C48", "C9A689", "E56B8C", "6FBF9A", "7EC3E8", "D9534F" };

        [Test]
        public void OneBoundPaletteAndOneFontAtEverySize()
        {
            var library=WorkshopArt.Load();
            var style=library.theme;
            Assert.That(style.Colours, Is.EqualTo(inks.Length));
            Assert.That(Enum.GetValues(typeof(Pigment)).Length, Is.EqualTo(inks.Length));
            for (int i=0;i<inks.Length;i++)
                Assert.That(ColorUtility.ToHtmlStringRGB(style[(Pigment)i]), Is.EqualTo(inks[i]));
            Assert.That(style.typeface, Is.EqualTo(library.jua));
            Assert.That(AssetDatabase.GetAssetPath(style.typeface),Is.EqualTo("Assets/Fonts/BakeryPaper-Regular.ttf"));
            foreach (var mark in "·×→‘’")
                Assert.That(style.typeface.HasCharacter(mark),Is.True,mark.ToString());
            Assert.That(style.fibre, Is.EqualTo(library.stationery));
            Assert.That(style.print && style.capsule && style.calendar && style.letter && style.padlock && style.gift, Is.True);
            Assert.That(ShaderUtil.ShaderHasError(style.print), Is.False);
            Assert.That(style.reference, Is.EqualTo(new Vector2(1920,1080)));
            Assert.That(style.match, Is.EqualTo(.5f));
            Assert.That(new[] { style.panelRadius,style.cardRadius,style.buttonRadius }, Is.EqualTo(new[] {24,20,16}));
            Assert.That(new[] { style.heading,style.title,style.body,style.button,style.caption,style.minimum },
                Is.EqualTo(new[] {40,32,24,26,20,18}));
            Assert.That(new[] {style.actionHeight,style.iconSize,style.rowHeight,style.smallButton},
                Is.EqualTo(new[] {72,64,72,22}));
            Assert.That(new[] {style.cardWidth,style.cardGap,style.padding,style.popupWidth},
                Is.EqualTo(new[] {300,24,24,720}));
            Assert.That(new[] {style.tabHeight,style.chipHeight,style.gaugeHeight,style.thumb},
                Is.EqualTo(new[] {60,48,24,44}));
            Assert.That(new[] {style.toggleWidth,style.toggleHeight,style.dialogueHeight,style.portrait,style.charactersPerSecond},
                Is.EqualTo(new[] {96,52,220,160,30}));
            Assert.That(style.keyDrop,Is.EqualTo(4));
            Assert.That(style.pressedDrop,Is.EqualTo(1));
            Assert.That(style.leading,Is.EqualTo(1.35f));
            Assert.That(style.tracking,Is.EqualTo(-.01f));
            Assert.That(style.touch, Is.EqualTo(56));
            Assert.That(style.inset, Is.EqualTo(48));
            Assert.That(style.pressScale, Is.EqualTo(.96f));
            Assert.That(style.minContrast, Is.EqualTo(4.5f));
            Assert.That(style.gap, Is.EqualTo(16));
            Assert.That(style.panelShadow,Is.EqualTo(new Vector3(8,24,.18f)));
            Assert.That(style.cardShadow,Is.EqualTo(new Vector3(4,12,.12f)));
            Assert.That(new[] {style.panelEdge,style.cardEdge,style.chosenEdge},Is.EqualTo(new[] {3,2,4}));
            Assert.That(style.hudOpacity,Is.EqualTo(.92f));
            Assert.That(style.dimOpacity,Is.EqualTo(.45f));
        }

        [TestCase(2360,1640,1.65f,2f,2f)]
        [TestCase(2622,1206,2.038f,3f,3f)]
        [TestCase(2340,1080,2.038f,3f,3f)]
        [TestCase(1334,750,2.038f,2f,2.038f)]
        [TestCase(2622,1206,0f,0f,3f)]
        [TestCase(1920,1080,0f,0f,1f)]
        public void PointMinimumUsesTheViewEvenWhenDpiIsLower(int width,int height,
            float physical,float view,float expected)
        {
            var density=ShopHud.TouchDensity(width,height,physical,view);
            Assert.That(density,Is.EqualTo(expected).Within(.0001f));
            var parent=new GameObject("Point scale");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,width,height),width,height,density);
                var scale=hud.Safe.GetComponentInParent<Canvas>().scaleFactor;
                Assert.That(hud.Touch*scale,Is.GreaterThanOrEqualTo(56*expected-.001f));
                foreach (var key in new[] {hud.Open,hud.Home})
                {
                    var area=((RectTransform)key.transform).rect;
                    Assert.That(Mathf.Min(area.width,area.height)*scale/expected,
                        Is.GreaterThanOrEqualTo(55.999f),key.name);
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,1f)]
        [TestCase(640,360,1f)]
        [TestCase(852,393,1f)]
        [TestCase(1024,768,1f)]
        [TestCase(1136,640,2.0375f)]
        [TestCase(1280,720,2f)]
        [TestCase(1920,1080,1f)]
        [TestCase(2622,1206,3f)]
        public void BothWalletsKeepNineDigitsAndRushShrinksBackAtFive(int w,int h,float density)
        {
            var parent=new GameObject("Till limits");
            try
            {
                var camera=parent.AddComponent<Camera>();
                camera.enabled=false;
                var art=WorkshopArt.Load();
                using var view=new BakehouseView(art,parent.transform,camera);
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,w,h),w,h,density);
                hud.Connect(()=>{},()=>{},()=>{},()=>{});
                var book=new ShopBook {cash=999999999,opening=999999999};
                Assert.That(BakeryBusiness.TryRestore(book,out var store));
                store.StartService();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});

                float Read(string path,string expected)
                {
                    Canvas.ForceUpdateCanvases();
                    var label=hud.Safe.Find(path).GetComponentInChildren<Text>();
                    Assert.That(label.text,Is.EqualTo(expected));
                    using var letters=new TextGenerator();
                    var size=label.rectTransform.rect.size;
                    letters.Populate(label.text,label.GetGenerationSettings(size));
                    Assert.That(letters.lineCount,Is.EqualTo(1),path);
                    Assert.That(letters.characterCountVisible,Is.EqualTo(expected.Length),path);
                    int pixels=letters.fontSizeUsedForBestFit;
                    Assert.That(pixels/label.pixelsPerUnit,Is.GreaterThanOrEqualTo(art.theme.minimum-.01f),path);
                    float span=0;
                    for (int i=0;i<expected.Length;i++)
                        span+=expected[i]==',' ? letters.characters[i].charWidth : Mathf.Ceil(.64f*pixels);
                    Assert.That(span,Is.LessThanOrEqualTo(size.x*label.pixelsPerUnit+.01f),path);
                    return size.x;
                }

                hud.MainStore(false);
                Read("Storefront/Balance","999,999,999");
                hud.Challenge();
                hud.Show(true);
                var day=new OvenDay();
                Assert.That(day.Earn(OvenDay.MaxGold));
                day.RoundTally.gold=15;
                hud.Display(day,view,0);
                float wide=Read("Shift/Sales","999,999,999");
                day.RoundTally.gold=0;
                Assert.That(day.Spend(OvenDay.MaxGold-99999));
                hud.Display(day,view,0);
                Assert.That(Read("Shift/Sales","99,999"),Is.LessThan(wide));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(Pigment.Cream50,Pigment.Cream200)]
        [TestCase(Pigment.Cream100,Pigment.Cream200)]
        [TestCase(Pigment.Cream200,Pigment.Cheese500)]
        [TestCase(Pigment.Cheese400,Pigment.Cheese500)]
        [TestCase(Pigment.Cheese500,Pigment.Cheese600)]
        [TestCase(Pigment.Mint500,Pigment.Cheese600)]
        public void PressHasItsOwnDarkerInkAndCancelRestoresThePaper(Pigment rest,Pigment down)
        {
            var parent=new GameObject("Press ink");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                var key=hud.Open;
                var surface=key.GetComponent<PaperSurface>();
                surface.Paint(rest);
                var start=surface.Ground.color;
                var pointer=new PointerEventData(EventSystem.current) {pointerId=9,eligibleForClick=true};
                key.OnPointerDown(pointer);
                var actual=surface.Ground.color;
                Assert.That(surface.Pressed,Is.True);
                Assert.That((Color32)actual,Is.EqualTo(art.theme[down]));
                Assert.That(PaperContrast.Darker(actual,start),Is.True);
                new PaperContrast().Check(key.GetComponentInChildren<Text>(),art.theme);
                key.OnPointerExit(pointer);
                key.OnPointerUp(pointer);
                Assert.That(pointer.eligibleForClick,Is.False);
                Assert.That(surface.Ground.color,Is.EqualTo(start));
                Assert.That(surface.Face.localScale,Is.EqualTo(Vector3.one));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(1920,1080,1)]
        [TestCase(1024,768,1)]
        [TestCase(2360,1640,2)]
        [TestCase(2622,1206,3)]
        public void MenuButtonTypeKeepsTheReadingFloorEvenAtFullPress(int w,int h,int density)
        {
            var parent=new GameObject("Press type");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,w,h),w,h,density);
                var store=new BakeryBusiness();
                store.StartService();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                Canvas.ForceUpdateCanvases();
                var recipe=Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name=="Recipes");
                var surface=recipe.GetComponent<PaperSurface>();
                var start=surface.Ground.color;
                Assert.That(start.a,Is.EqualTo(art.theme.hudOpacity).Within(.002f));
                var pointer=new PointerEventData(EventSystem.current){pointerId=5,eligibleForClick=true};
                recipe.OnPointerDown(pointer);
                Assert.That(surface.Pressed,Is.True);
                Assert.That(surface.Ground.color.a,Is.EqualTo(1));
                float scale=Mathf.Sqrt(w*h/(1920f*1080));
                var labels=recipe.GetComponentsInChildren<Text>();
                Assert.That(labels.Length,Is.EqualTo(2));
                var contrast=new PaperContrast();
                foreach (var t in labels)
                {
                    var min=Mathf.Floor(t.resizeTextMinSize*scale+.0001f);
                    Assert.That(min*surface.Face.localScale.y/scale,Is.GreaterThanOrEqualTo(art.theme.minimum));
                    contrast.Check(t,art.theme);
                }
                recipe.OnPointerExit(pointer);
                recipe.OnPointerUp(pointer);
                Assert.That(surface.Ground.color,Is.EqualTo(start));
                foreach (var id in new[]{"Ledger","Mission","Calendar"})
                {
                    var button=Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==id);
                    Assert.That(button,Is.Not.Null,id);
                    var skin=button.GetComponent<PaperSurface>();
                    var drop=skin.Drop;
                    var down=new PointerEventData(EventSystem.current){pointerId=8,eligibleForClick=true};
                    button.OnPointerDown(down);
                    Assert.That(skin.Pressed,Is.True,id);
                    Assert.That(skin.Drop,Is.EqualTo(art.theme.pressedDrop),id);
                    button.OnPointerExit(down);
                    button.OnPointerUp(down);
                    Assert.That(skin.Drop,Is.EqualTo(drop),id);
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(1920,1080,1)]
        [TestCase(852,393,1)]
        [TestCase(2622,1206,3)]
        public void OnlyHiddenCentresAreSkippedAndResizingRestoresTheSlices(int w,int h,int density)
        {
            var parent=new GameObject("Paper coverage");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,w,h),w,h,density);
                var store=new BakeryBusiness();
                store.StartService();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                Canvas.ForceUpdateCanvases();

                void Check(PaperSurface face,bool filled)
                {
                    Assert.That(face.Ground.fillCenter,Is.True,face.name);
                    Assert.That(face.Rim.fillCenter,Is.EqualTo(filled),face.name);
                    Assert.That(face.Shadow.fillCenter,Is.EqualTo(filled),face.name);
                    Assert.That(face.Rim.type,Is.EqualTo(Image.Type.Sliced));
                    Assert.That(face.Shadow.type,Is.EqualTo(Image.Type.Sliced));
                }

                var balance=hud.Safe.Find("Storefront/Balance").GetComponent<PaperSurface>();
                Assert.That(balance.Ground.color.a,Is.LessThan(1));
                Check(balance,true);
                hud.BackPage();
                Canvas.ForceUpdateCanvases();
                var papers=hud.Safe.GetComponentsInChildren<PaperSurface>();
                var panel=Array.Find(papers,p=>p.role==PaperRole.Panel);
                Assert.That(panel,Is.Not.Null);
                Assert.That(panel.Ground.color.a,Is.EqualTo(1));
                Check(panel,false);
                Check(Array.Find(papers,p=>p.name=="Close page"),true);

                var rect=(RectTransform)panel.transform;
                var size=rect.sizeDelta;
                rect.sizeDelta=Vector2.one*panel.Radius;
                Check(panel,true);
                rect.sizeDelta=size;
                Check(panel,false);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,1)]
        [TestCase(852,393,1)]
        [TestCase(1920,1080,1)]
        [TestCase(2622,1206,3)]
        public void ButtonCornersFollowTheTypeAndReturnToTheReferenceSize(int w,int h,int density)
        {
            var parent=new GameObject("Corner review");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                void CheckSize(int width,int height,int points)
                {
                    PaperContrast.Fit(hud,new Rect(0,0,width,height),width,height,points);
                    var face=hud.Open.GetComponent<PaperSurface>();
                    Assert.That(hud.PaperScale,Is.GreaterThanOrEqualTo(1));
                    if (height<=393) Assert.That(hud.PaperScale,Is.GreaterThan(1));
                    Assert.That(face.Radius/hud.PaperScale,Is.EqualTo(16).Within(.001f));
                    Assert.That(face.Thickness/hud.PaperScale,Is.EqualTo(2).Within(.001f));
                    Assert.That(face.Rim.sprite.border.x/face.Rim.pixelsPerUnitMultiplier,
                        Is.EqualTo(face.Radius).Within(.001f));
                    Assert.That(face.Ground.sprite.border.x/face.Ground.pixelsPerUnitMultiplier,
                        Is.EqualTo(face.Radius-face.Thickness).Within(.001f));
                }
                CheckSize(w,h,density);
                CheckSize(1920,1080,1);
                Assert.That(hud.PaperScale,Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void PressMovesAnOpaqueKeyWithoutRebuildingItsBorderOrShadow()
        {
            var parent=new GameObject("Press layers");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,1920,1080),1920,1080,1);
                var key=hud.Open;
                var paper=key.GetComponent<PaperSurface>();
                var tap=new PointerEventData(EventSystem.current) {pointerId=8,eligibleForClick=true};
                int border=0,shadow=0,fill=0;
                paper.Rim.RegisterDirtyVerticesCallback(()=>border++);
                paper.Shadow.RegisterDirtyVerticesCallback(()=>shadow++);
                paper.Ground.RegisterDirtyVerticesCallback(()=>fill++);
                var rect=paper.Shadow.rectTransform;
                var size=rect.sizeDelta;
                var start=rect.anchoredPosition;
                key.OnPointerDown(tap);
                Assert.That(paper.Pressed && rect.sizeDelta==size && rect.anchoredPosition!=start);
                Assert.That(fill,Is.GreaterThan(0));
                Assert.That(border,Is.Zero);
                Assert.That(shadow,Is.Zero);
                key.OnPointerExit(tap);
                key.OnPointerUp(tap);
                Assert.That(!tap.eligibleForClick && rect.sizeDelta==size && rect.anchoredPosition==start);
                Assert.That(border,Is.Zero);
                Assert.That(shadow,Is.Zero);
                // A genuine radius change must still reach the sliced sprite.
                var normal=paper.Ground.pixelsPerUnitMultiplier;
                paper.Paint(Pigment.Cream100,true);
                Assert.That(paper.Ground.pixelsPerUnitMultiplier,Is.GreaterThan(normal));
                paper.Paint(Pigment.Cream100);
                Assert.That(paper.Ground.pixelsPerUnitMultiplier,Is.EqualTo(normal));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void PressMovesThePrintAndKeepsTheOriginalTouchArea()
        {
            var parent=new GameObject("Press review");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,1920,1080),1920,1080,1);
                var key=hud.Open;
                var skin=key.GetComponent<PaperSurface>();
                var area=((RectTransform)key.transform).rect;
                var tap=new PointerEventData(EventSystem.current) {button=PointerEventData.InputButton.Left};
                Assert.That(area.height,Is.EqualTo(art.theme.actionHeight));
                Assert.That(skin.Radius,Is.EqualTo(16));
                Assert.That(skin.Rim.sprite.texture,Is.SameAs(art.theme.capsule.texture));
                Assert.That(skin.Ground.sprite,Is.SameAs(skin.Rim.sprite));
                Assert.That(skin.Rim.sprite.border.x/skin.Rim.pixelsPerUnitMultiplier,Is.EqualTo(16).Within(.01f));
                Assert.That(skin.Ground.sprite.border.x/skin.Ground.pixelsPerUnitMultiplier,
                    Is.EqualTo(16-art.theme.cardEdge).Within(.01f));
                key.OnPointerDown(tap);
                Assert.That(skin.Pressed);
                Assert.That(skin.Face.localScale.x,Is.EqualTo(.96f));
                Assert.That(((RectTransform)key.transform).rect,Is.EqualTo(area));
                Assert.That(skin.Drop,Is.EqualTo(1));
                Assert.That((Color32)skin.Ground.color,Is.EqualTo(art.theme[Pigment.Cheese500]));
                key.OnPointerUp(tap);
                Assert.That(skin.Pressed,Is.False);
                Assert.That(skin.Face.localScale,Is.EqualTo(Vector3.one));
                Assert.That(skin.Drop,Is.EqualTo(4));
                key.interactable=false;
                Assert.That(skin.Shadow.enabled,Is.False);
                Assert.That((Color32)skin.Ground.color,Is.EqualTo(art.theme[Pigment.Cream200]));
                new PaperContrast().Check(key.GetComponentInChildren<Text>(),art.theme);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,true)]
        [TestCase(640,360,44,21,true)]
        [TestCase(852,393,59,21,false)]
        [TestCase(1920,1080,0,0,false)]
        public void ReturnColumnsKeepEveryTotalThroughAResize(int w,int h,int inset,int below,bool split)
        {
            var parent=new GameObject("Account slip");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                var safe=new Rect(inset,below,w-2*inset,h-below);
                PaperContrast.Fit(hud,safe,w,h,1);
                var store=new BakeryBusiness();
                store.StartService();
                var run=new ShopRun(store);
                run.Automate(true);
                const long start=1700000000;
                run.Checkpoint(start);
                Assert.That(run.ResumeShop(start+9*3600));
                var slip=store.ReturnSlip;
                Assert.That(slip.Capped && slip.costs>0 && slip.sold>0);
                int cash=store.Cash;
                int saves=0;
                hud.ConnectBakery(run,()=>saves++,v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);

                void Check(bool stacked)
                {
                    Canvas.ForceUpdateCanvases();
                    Assert.That(store.ReturnSlip.Pending && hud.Blocked);
                    // Resizing rebuilds the slip. Runtime destruction of the
                    // previous hidden sheet may be deferred to end of frame.
                    var receipt=Array.Find(hud.Safe.GetComponentsInChildren<PaperSurface>(),p=>p.name=="Bakery Return");
                    Assert.That(receipt,Is.Not.Null);
                    void Read(string title,string amount)
                    {
                        var tile=receipt.transform.Find(title);
                        var labels=tile.GetComponentsInChildren<Text>();
                        Assert.That(labels.Length,Is.EqualTo(stacked ? 2 : 1),title);
                        Assert.That(labels[0].text,Is.EqualTo(stacked ? title : title+" "+amount));
                        if (!stacked) return;
                        Assert.That(labels[1].text,Is.EqualTo(amount));
                        var heading=labels[0].rectTransform;
                        var value=labels[1].rectTransform;
                        Assert.That(heading.anchorMin.y,Is.GreaterThan(value.anchorMin.y));
                        Assert.That(heading.anchorMin.x,Is.GreaterThan(value.anchorMin.x));
                        Assert.That(value.anchorMin.x,Is.GreaterThan(.05f));
                        Assert.That(value.anchorMax.x,Is.LessThan(.95f));
                    }
                    string Count(int amount) => amount.ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
                    Read("판매",Count(slip.sold)+"개");
                    Read("매출",Count(slip.revenue));
                    Read("재료비",Count(slip.costs));
                    Assert.That(store.Cash,Is.EqualTo(cash));
                    Assert.That(saves,Is.Zero);
                }
                Check(split);
                PaperContrast.Fit(hud,new Rect(0,0,1920,1080),1920,1080,1);
                Check(false);
                PaperContrast.Fit(hud,safe,w,h,1);
                Check(split);
                hud.BackPage();
                Assert.That(!store.ReturnSlip.Pending && !hud.Blocked);
                Assert.That(saves,Is.EqualTo(1));
                Assert.That(store.Cash,Is.EqualTo(cash));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        // The ledger has its own lane now. A second line is only
        // necessary on the shortest phone with both side cutouts.
        [TestCase(568,320,59,21,true)]
        [TestCase(640,360,73,21,false)]
        [TestCase(640,360,44,21,false)]
        [TestCase(1920,1080,0,0,false)]
        public void SecondOvenAndLongDateReflowWhileTheSameBatchBakes(int w,int h,int inset,int below,bool wraps)
        {
            var parent=new GameObject("Two clocks");
            try
            {
                var camera=parent.AddComponent<Camera>();
                camera.enabled=false;
                var art=WorkshopArt.Load();
                using var room=new BakehouseView(art,parent.transform,camera);
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                var full=new Rect(0,0,w,h);
                var safe=new Rect(inset,below,w-2*inset,h-below);
                PaperContrast.Fit(hud,full,w,h,1);
                var book=new ShopBook { opening=325,cash=325,equipment=4 };
                Assert.That(BakeryBusiness.TryRestore(book,out var store));
                store.StartService();
                book=store.Snapshot();
                book.floor=1;
                book.day=10000000;
                Assert.That(BakeryBusiness.TryRestore(book,out store));
                var run=new ShopRun(store);
                run.Automate(true);
                Assert.That(store.Improve(FitOut.SideOven));
                Assert.That(store.SetPortions(3) && store.Add(Ingredient.Flour) && store.Add(Ingredient.Milk) && store.Knead());
                store.Advance(store.Remaining);
                Assert.That(store.UseOven());
                run.Tick(.02f);
                Assert.That(run.SideStarted);
                var side=store.SideBatch;
                hud.ConnectBakery(run,()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                var other=hud.Safe.Find("Storefront/Baking/Second oven").GetComponent<Text>();
                var date=hud.Safe.Find("Storefront/Calendar").GetComponentInChildren<BakeryText>();
                foreach (var area in new[]{full,safe,full})
                {
                    PaperContrast.Fit(hud,area,w,h,1);
                    hud.DrawBakery(room,0,0,false);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(date.text,Is.EqualTo("10,000,000일"));
                    Assert.That(date.Tracking,Is.LessThan(0));
                    Assert.That(other.isActiveAndEnabled);
                    string gap=wraps && area==safe ? "\n" : " ";
                    Assert.That(other.text,Does.EndWith("크루아상"+gap+((side.left+999)/1000)+"초"),area.ToString());
                    using var letters=new TextGenerator();
                    letters.Populate(other.text,other.GetGenerationSettings(other.rectTransform.rect.size));
                    Assert.That(letters.characterCountVisible,Is.EqualTo(other.text.Length));
                    Assert.That(letters.lineCount,Is.EqualTo(gap=="\n" ? 2 : 1));
                    Assert.That(store.SideBatch.left,Is.EqualTo(side.left));
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(2622,1206,186,60,3)]
        public void CalendarSeparatesTheLoafReserveFromThePurchaseAmountAtAllDates(
            int w,int h,int inset,int below,int density)
        {
            var parent=new GameObject("Next loaf and next table");
            try
            {
                var camera=parent.AddComponent<Camera>();
                camera.enabled=false;
                var art=WorkshopArt.Load();
                using var room=new BakehouseView(art,parent.transform,camera);
                var seed=new BakeryBusiness();
                seed.StartService();
                var full=new Rect(0,0,w,h);
                var safe=new Rect(inset,below,w-2*inset,h-below);
                foreach (int day in new[]{1,10,1905,9999,10000000})
                {
                    using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                    PaperContrast.Fit(hud,safe,w,h,density);
                    var book=seed.Snapshot();
                    book.day=day;
                    book.cash=book.opening=32;
                    Assert.That(BakeryBusiness.TryRestore(book,out var store));
                    hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                    hud.MainStore(false);
                    foreach (var area in new[]{safe,full,safe})
                    {
                        PaperContrast.Fit(hud,area,w,h,density);
                        hud.DrawBakery(room,0,0,false);
                        Canvas.ForceUpdateCanvases();
                        var card=hud.Safe.Find("Storefront/Calendar").GetComponent<PaperSurface>();
                        var labels=card.GetComponentsInChildren<BakeryText>();
                        string text=string.Join(" ",Array.ConvertAll(labels,t=>t.text)).Replace('\n',' ');
                        int gap=store.BudgetFor(FitOut.Tables).Missing;
                        Assert.That(gap,Is.GreaterThan(0));
                        Assert.That(card.fill==Pigment.Cream100 && card.Hint.Contains($"원가 {gap}골드 부족"));
                        Assert.That(text,Does.Contain(day.ToString("N0",System.Globalization.CultureInfo.InvariantCulture)+"일"));
                        Assert.That(text,Does.Contain($"사면 원가 {gap} 부족"));
                        Assert.That(text,Does.Contain("테이블 30골드"));
                        foreach (var label in labels)
                        {
                            using var glyphs=new TextGenerator();
                            glyphs.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));
                            Assert.That(glyphs.characterCountVisible,Is.EqualTo(label.text.Length),text);
                            Assert.That(glyphs.lineCount,Is.EqualTo(label.text.Contains("\n") ? 2 : 1),text);
                        }
                        Assert.That(store.Cash==32 && store.Purchases==0 && store.Completed==0);
                    }
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(1136,640,0,0,2)]
        [TestCase(2622,1206,186,60,3)]
        public void SpendingAcrossAMillionRestoresBodySizeInsideTheSameChip(int w,int h,int inset,int below,int density)
        {
            var parent=new GameObject("Wallet after a purchase");
            try
            {
                var camera=parent.AddComponent<Camera>();
                camera.enabled=false;
                var art=WorkshopArt.Load();
                using var room=new BakehouseView(art,parent.transform,camera);
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(inset,below,w-2*inset,h-below),w,h,density);
                var seed=new BakeryBusiness();
                seed.StartService();
                var book=seed.Snapshot();
                book.cash=book.opening=1000044;
                Assert.That(BakeryBusiness.TryRestore(book,out var store));
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                hud.DrawBakery(room,0,0,false);
                Canvas.ForceUpdateCanvases();
                var wallet=hud.Safe.Find("Storefront/Balance").GetComponent<PaperSurface>();
                var amount=Array.Find(wallet.GetComponentsInChildren<BakeryText>(),v=>v.text=="1,000,044");
                Assert.IsNotNull(amount);
                var initial=wallet.Face.rect.size;
                var date=hud.Safe.Find("Storefront/Calendar");
                var origin=date.position;
                Assert.That(amount.MinimumPoints,Is.EqualTo(BakeryTheme.LabelPoints));
                Assert.That(store.Improve(FitOut.Showcase));
                hud.DrawBakery(room,0,0,false);
                hud.DrawBakery(room,.3f,.3f,false);
                Canvas.ForceUpdateCanvases();
                Assert.That(amount.text,Is.EqualTo("999,999"));
                Assert.That(amount.MinimumPoints,Is.EqualTo(BakeryTheme.BodyPoints));
                using var glyphs=new TextGenerator();
                glyphs.Populate(amount.text,amount.GetGenerationSettings(amount.rectTransform.rect.size));
                Assert.That(glyphs.fontSizeUsedForBestFit,Is.GreaterThanOrEqualTo(16*density));
                Assert.That(glyphs.characterCountVisible,Is.EqualTo(amount.text.Length));
                Assert.That(wallet.role,Is.EqualTo(PaperRole.Chip));
                Assert.That(wallet.Face.rect.size,Is.EqualTo(initial));
                Assert.That(date.position,Is.EqualTo(origin));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,1)]
        [TestCase(640,360,73,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(852,393,59,21,1)]
        [TestCase(1920,1080,0,0,1)]
        [TestCase(2622,1206,186,60,3)]
        [TestCase(2360,1640,0,40,2)]
        public void WalletAndDatePrintEveryDigitAndKeepTheSameControlRoles(int w,int h,int inset,int below,int density)
        {
            var parent=new GameObject("Counter limits");
            try
            {
                var camera=parent.AddComponent<Camera>();
                camera.enabled=false;
                var art=WorkshopArt.Load();
                using var room=new BakehouseView(art,parent.transform,camera);
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                var area=new Rect(inset,below,w-2*inset,h-below);
                PaperContrast.Fit(hud,area,w,h,density);
                var seed=new BakeryBusiness();
                seed.StartService();
                var book=seed.Snapshot();
                book.cash=book.opening=999999999;
                book.day=10000000;
                Assert.That(BakeryBusiness.TryRestore(book,out var store));
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                hud.DrawBakery(room,0,0,false);
                Canvas.ForceUpdateCanvases();
                PaperSurface Surface(string key) => hud.Safe.Find("Storefront/"+key).GetComponent<PaperSurface>();
                void Row(string key,string text)
                {
                    var label=Array.Find(Surface(key).GetComponentsInChildren<BakeryText>(),x=>x.text==text);
                    Assert.IsNotNull(label,text);
                    using var run=new TextGenerator();
                    var layout=label.GetGenerationSettings(label.rectTransform.rect.size);
                    run.Populate(text,layout);
                    Assert.That(run.lineCount,Is.EqualTo(1),text);
                    Assert.That(run.characterCountVisible,Is.EqualTo(text.Length),text);
                }
                Row("Balance","999,999,999");
                Row("Balance","분당 0");
                Row("Calendar","10,000,000일");
                var wallet=Surface("Balance");
                Assert.That(wallet.role,Is.EqualTo(PaperRole.Chip));
                Assert.That(wallet.Radius,Is.EqualTo(wallet.Face.rect.height*.5f).Within(.01f));
                Assert.That(wallet.Drop,Is.Zero);
                var coin=wallet.transform.Find("coin").GetComponent<RectTransform>();
                Assert.That(coin.anchoredPosition.y+coin.rect.height*.5f,Is.LessThanOrEqualTo(.01f),
                    "A nine-digit balance must own the top line without the coin");
                Assert.That(Surface("Task").role,Is.EqualTo(PaperRole.Card));
                Assert.That(Surface("Baking").role,Is.EqualTo(PaperRole.Card));
                var reference=Surface("Options").Face;
                void Shortcut(string key,string caption,string picture)
                {
                    var surface=Surface(key);
                    Assert.That(surface.role,Is.EqualTo(PaperRole.Icon),key);
                    if (key=="Ledger")
                    {
                        Assert.That(surface.Face.rect.height,Is.EqualTo(reference.rect.height),key);
                        Assert.That(surface.Face.rect.width,Is.GreaterThanOrEqualTo(reference.rect.width),key);
                    }
                    else Assert.That(surface.Face.rect.size,Is.EqualTo(reference.rect.size),key);
                    var symbol=surface.Face.Find("Tool").GetComponent<Image>();
                    Assert.That(symbol.sprite,Is.EqualTo(art.Tool(picture)),key);
                    var baseline=reference.Find("Tool").GetComponent<Image>().rectTransform.rect.size;
                    Assert.That(symbol.rectTransform.rect.width,Is.EqualTo(baseline.x).Within(.01f),key);
                    Assert.That(symbol.rectTransform.rect.height,Is.EqualTo(baseline.y).Within(.01f),key);
                    Row(key,caption);
                }
                Shortcut("Ledger","직접 운영","oven");
                Shortcut("Day","장부","book");
                Shortcut("Options","설정","gear");
                Shortcut("Arrange","배치","round_table");
                Shortcut("Village","마을","shop");
                var corner=Surface("Options").transform.position;
                var ledger=Surface("Day").transform.position;
                var layout=Surface("Arrange").transform.position;
                Assert.That(Surface("Ledger").transform.position.y,Is.EqualTo(corner.y).Within(.01f));
                Assert.That(ledger.x,Is.EqualTo(corner.x).Within(.01f));
                Assert.That(ledger.y,Is.LessThan(corner.y));
                Assert.That(layout.x,Is.EqualTo(corner.x).Within(.01f));
                Assert.That(layout.y,Is.EqualTo(Surface("Village").transform.position.y).Within(.01f));
                Assert.That(layout.y,Is.LessThan(ledger.y));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,1)]
        [TestCase(640,360,73,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(852,393,59,21,1)]
        [TestCase(1920,1080,0,0,1)]
        [TestCase(2360,1640,0,40,2)]
        [TestCase(2622,1206,186,60,3)]
        public void ShiftReviewKeepsTheLastLostOrderAndTheEntireInvestmentVisible(
            int w,int h,int inset,int bottom,int density)
        {
            var shop=new BakeryBusiness();
            shop.StartService();
            var day=shop.Snapshot();
            day.opening=day.cash=1800;
            day.floor=day.staff=2;
            day.day=21;
            day.dining.moreTables=true;
            day.team[0].fatigue=80*BakeryBusiness.WorkPerPoint;
            day.unlocked=1<<(int)Bread.Cake;
            day.change=new CounterSample { kind=ChangeKind.Price, bread=Bread.Cake, before=120, after=100,
                guests=4, orders=4, bought=1, tooDear=2, empty=1, receipts=28 };
            Assert.That(BakeryBusiness.TryRestore(day,out var store));
            Assert.That(store.TrackProject(FitOut.Showcase));
            var parent=new GameObject("Review a busy counter");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(inset,bottom,w-inset*2,h-bottom),w,h,density);
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                hud.Safe.Find("Storefront/Calendar").GetComponent<PaperButton>().onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                var keys=hud.Safe.GetComponentsInChildren<PaperButton>();
                var shift=Array.Find(keys,k=>k.name=="Review shift");
                Assert.That(shift,Is.Not.Null);
                var canvasScale=Mathf.Sqrt((float)w*h/(art.theme.reference.x*art.theme.reference.y));
                foreach (var id in new[]{"Letter","Compare projects","Special"})
                {
                    var key=Array.Find(keys,k=>k.name==id);
                    var icon=key.GetComponent<PaperSurface>().Face.Find("Action picture") as RectTransform;
                    Assert.That(icon,Is.Not.Null,id);
                    Assert.That(icon.rect.height*canvasScale/density,Is.GreaterThanOrEqualTo(BakeryTheme.KeyArtPoints-.01f),id);
                    Assert.That(icon.rect.width,Is.EqualTo(icon.rect.height),id);
                }
                var reaction=Array.Find(keys,k=>k.name=="Read reaction");
                Assert.That(reaction,Is.Not.Null);
                CheckHeaderInk(reaction);
                var visitorLabels=reaction.GetComponentsInChildren<BakeryText>();
                Assert.That(Array.Exists(visitorLabels,t=>t.text=="손님 반응"));
                Assert.That(Array.Exists(visitorLabels,t=>t.text=="4/4명"));
                var menu=Array.Find(keys,k=>k.name=="Edit menu");
                Assert.That(reaction.GetComponent<RectTransform>().rect.size,
                    Is.EqualTo(menu.GetComponent<RectTransform>().rect.size));
                var texts=hud.Safe.GetComponentsInChildren<BakeryText>();
                BakeryText Row(string prefix,string suffix)
                {
                    var label=Array.Find(texts,t=>t.text.StartsWith(prefix) && t.text.EndsWith(suffix));
                    Assert.That(label,Is.Not.Null,prefix);
                    string value=label.text;
                    using var run=new TextGenerator();
                    run.Populate(value,label.GetGenerationSettings(label.rectTransform.rect.size));
                    Assert.That(run.characterCountVisible,Is.EqualTo(value.Length),value);
                    Assert.That(run.lineCount,Is.EqualTo(1),value);
                    Assert.That(run.fontSizeUsedForBestFit,Is.GreaterThanOrEqualTo(BakeryTheme.BodyPoints*density),value);
                    return label;
                }
                var sample=Row("딸기 케이크","예산 초과 2건");
                Assert.That(sample.text.Contains("판매 1/4") || sample.text.Contains("4건 중 1건 판매"));
                var project=Row("지금 0/6칸","설치하면 10칸");
                var box=RectTransformUtility.CalculateRelativeRectTransformBounds(hud.Safe,project.rectTransform);
                var review=RectTransformUtility.CalculateRelativeRectTransformBounds(hud.Safe,shift.transform);
                Assert.That(box.max.y,Is.LessThanOrEqualTo(review.min.y+.1f));
                reaction.onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                texts=hud.Safe.GetComponentsInChildren<BakeryText>();
                Row("판매 1건","28골드");
                Row("제값","1건");
                Row(BakeryBusiness.TagPrice(Bread.Cake,120)+"골드","복구");
                Row(BakeryBusiness.TagPrice(Bread.Cake,100)+"골드","유지");
                Row("예산 초과 2","품절 1");
                Assert.That(store.RecentChange,Is.EqualTo(day.change));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(1136,640,0,0,2,true)]
        [TestCase(1920,1080,0,0,1,true)]
        [TestCase(2622,1206,186,60,3,false)]
        [TestCase(568,320,59,21,1,false)]
        [TestCase(852,393,59,21,1,true)]
        public void CollectEitherRewardThenReloadTheOtherWithoutRepaying(int w,int h,int inset,int bottom,
            int density,bool dailyFirst)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.missionProgress=seed.Mission.Target;
            book.visits=new VisitBook { date=20100, stamps=7, sold=VisitBook.Orders, displayed=VisitBook.Trays,
                revenue=VisitBook.Earnings, festival=VisitBook.FestivalOrders };
            var reward=seed.Mission.Reward;
            int daily=book.visits.Reward;
            Assert.That(daily,Is.EqualTo(19));
            int initial=book.cash;
            for (int visit=0;visit<2;visit++)
            {
                Assert.That(BakeryBusiness.TryRestore(book,out var store));
                var parent=new GameObject("Two rewards, visit "+visit);
                try
                {
                    using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                    PaperContrast.Fit(hud,new Rect(inset,bottom,w-inset*2,h-bottom),w,h,density);
                    hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                    hud.MainStore(false);
                    void Click(string id)
                    {
                        Canvas.ForceUpdateCanvases();
                        var key=Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),k=>k.name==id);
                        Assert.That(key,Is.Not.Null,id);
                        Assert.That(key.interactable,Is.True,id);
                        key.onClick.Invoke();
                    }
                    Click("Mission");
                    var labels=Array.ConvertAll(hud.Safe.GetComponentsInChildren<Text>(),t=>t.text);
                    bool takeDaily=visit==0 ? dailyFirst : !dailyFirst;
                    if (visit==0)
                    {
                        var dailyKey=Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),k=>k.name=="Today");
                        Assert.That(dailyKey.GetComponent<PaperSurface>().Chosen,Is.True);
                        CheckHeaderInk(dailyKey);
                        CollectionAssert.Contains(labels,"보상 보기");
                        CollectionAssert.Contains(labels,"19골드");
                        CollectionAssert.Contains(labels,$"목표 {reward}골드 받기");
                        Assert.That(store.Cash,Is.EqualTo(initial));
                    }
                    else
                    {
                        Assert.That(store.Mission.Ready,Is.EqualTo(!takeDaily));
                        Assert.That(store.Visits.Reward,Is.EqualTo(takeDaily ? daily : 0));
                        CollectionAssert.DoesNotContain(labels,"위의 보상은 하루 기록에서 따로 받아요.");
                    }
                    if (takeDaily)
                    {
                        Click("Today");
                        Assert.That(store.Cash,Is.EqualTo(book.cash),"Preview must not pay");
                        var receipt=Array.ConvertAll(hud.Safe.GetComponentsInChildren<Text>(),t=>t.text);
                        CollectionAssert.Contains(receipt,"하루 14골드와 장터 5골드를 함께 받아요.");
                        CollectionAssert.Contains(receipt,"합계 19골드 받기");
                        Click("Claim today");
                        Assert.That(store.CollectVisit(book.visits.date,daily),Is.False);
                        if (visit==0)
                        {
                            Click("See goal");
                            Assert.That(store.Mission.Ready);
                            Assert.That(store.CanCollectVisit,Is.False);
                        }
                    }
                    else
                    {
                        Click("Claim mission");
                        Assert.That(store.ClaimMission(seed.Mission.Id),Is.False);
                    }
                    Assert.That(store.Cash,Is.EqualTo(book.cash+(takeDaily ? daily : reward)));
                    book=store.Snapshot();
                }
                finally { Object.DestroyImmediate(parent); }
            }
            Assert.That(BakeryBusiness.TryRestore(book,out var final));
            Assert.That(final.Cash,Is.EqualTo(initial+daily+reward));
            Assert.That(final.CanClaimMission || final.CanCollectVisit,Is.False);
            Assert.That(final.Mission.Id,Is.EqualTo(seed.Mission.Id+1));
        }

        static void CheckHeaderInk(PaperButton key)
        {
            var skin=key.GetComponent<PaperSurface>();
            var pointer=new PointerEventData(EventSystem.current){pointerId=4,eligibleForClick=true};
            key.OnPointerDown(pointer);
            Canvas.ForceUpdateCanvases();
            Assert.That(skin.Pressed,Is.True,key.name);
            var rect=skin.Face.rect;
            var core=rect.size*.5f-Vector2.one*skin.Radius;
            foreach (var label in key.GetComponentsInChildren<Text>())
            {
                using var letters=new TextGenerator();
                letters.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));
                Assert.That(letters.characterCountVisible,Is.EqualTo(label.text.Length),label.text);
                // Spaces count as characters but may have no glyph quad.
                // Inspect every printed corner in the moving button's space.
                var vertices=letters.verts;
                Assert.That(vertices.Count,Is.GreaterThanOrEqualTo(label.text.Replace(" ","").Length*4));
                foreach (var vertex in vertices)
                {
                    var world=label.transform.TransformPoint(vertex.position/label.pixelsPerUnit);
                    var v=(Vector2)skin.Face.InverseTransformPoint(world)-rect.center;
                    var corner=Vector2.Max(Vector2.zero,new Vector2(Mathf.Abs(v.x),Mathf.Abs(v.y))-core);
                    Assert.That(skin.Radius-skin.Thickness-corner.magnitude,Is.GreaterThan(.5f),label.text);
                }
            }
            key.OnPointerExit(pointer);
            key.OnPointerUp(pointer);
            Assert.That(skin.Pressed,Is.False);
        }

        [Test]
        public void MilkSetCaptionStaysInsideTheSelectedRimWhilePressed()
        {
            var parent=new GameObject("Milk key");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,1920,1080),1920,1080,1);
                var store=new BakeryBusiness();
                store.StartService();
                Assert.That(store.Improve(FitOut.Tables));
                store.SetMilk(true);
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                hud.Safe.Find("Storefront/Calendar").GetComponent<PaperButton>().onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                var key=Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name=="Milk sets");
                var skin=key.GetComponent<PaperSurface>();
                var label=key.GetComponentInChildren<Text>();
                Assert.That(label.text,Is.EqualTo("세트"));
                Assert.That(skin.Chosen);
                Assert.That(Mathf.Min(skin.Face.rect.width,skin.Face.rect.height),Is.AtLeast(56));
                CheckHeaderInk(key);
                Assert.That(skin.Chosen && !skin.Pressed);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,true)]
        [TestCase(568,320,0,0,false)]
        [TestCase(640,360,44,21,false)]
        [TestCase(852,393,59,21,false)]
        [TestCase(1920,1080,0,0,false)]
        public void TightCountersKeepTheRecipeAndCentredRushActionClear(int w,int h,int inset,int below,bool wraps)
        {
            var parent=new GameObject("Tight counter");
            try
            {
                var camera=parent.AddComponent<Camera>();
                camera.enabled=false;
                var art=WorkshopArt.Load();
                using var view=new BakehouseView(art,parent.transform,camera);
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(inset,below,w-2*inset,h-below),w,h,1);
                hud.Connect(()=>{},()=>{},()=>{},()=>{});
                hud.ConnectLessons(()=>{},()=>{},()=>{});
                var store=new BakeryBusiness();
                store.StartService();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});

                var corners=new Vector3[4];
                Rect Bounds(Component key)
                {
                    ((RectTransform)key.transform).GetWorldCorners(corners);
                    var a=hud.Safe.InverseTransformPoint(corners[0]);
                    var b=hud.Safe.InverseTransformPoint(corners[2]);
                    var r=Rect.MinMaxRect(a.x,a.y,b.x,b.y);
                    if (key.GetComponent<Selectable>())
                        Assert.That(Mathf.Min(r.width,r.height),Is.AtLeast(hud.Touch-.01f),key.name);
                    return r;
                }
                void Separate(Component a,Component b)
                {
                    var x=Bounds(a);
                    var y=Bounds(b);
                    float gap=Mathf.Max(x.xMin-y.xMax,y.xMin-x.xMax,x.yMin-y.yMax,y.yMin-x.yMax);
                    Assert.That(gap,Is.AtLeast(art.theme.gap-.01f),a.name+" and "+b.name);
                }

                hud.MainStore(false);
                Canvas.ForceUpdateCanvases();
                var arrange=hud.Safe.Find("Storefront/Arrange");
                var batch=hud.Safe.Find("Storefront/Recipes");
                Assert.That(hud.Safe.Find("Storefront/Batch"),Is.Null);
                Separate(arrange,batch);
                Separate(arrange,hud.Safe.Find("Storefront/Shop door"));
                Separate(arrange,hud.Safe.Find("Storefront/Day"));
                Assert.That(Bounds(arrange).yMin,Is.GreaterThan(Bounds(batch).yMax));

                hud.Challenge();
                hud.Show(false);
                var day=new OvenDay();
                hud.ShowLessons(new Onboarding(),day,false);
                Canvas.ForceUpdateCanvases();
                for (int i=0;i<hud.Coats.Length;i++)
                {
                    hud.Choose((Coat)i);
                    for (int j=0;j<hud.Coats.Length;j++)
                    {
                        var paper=hud.Coats[j].GetComponent<PaperSurface>();
                        var marker=paper.Face.Find("Chosen");
                        Assert.That(paper.Chosen,Is.EqualTo(i==j));
                        Assert.That(marker.gameObject.activeSelf,Is.EqualTo(i==j));
                        if (i!=j) continue;
                        var face=Bounds(paper.Face.Find("Portrait"));
                        Assert.That(Bounds(marker).xMin-face.xMax,
                            Is.AtLeast(BakeryTheme.Tight*hud.PaperScale-.01f),paper.name);
                    }
                }
                Separate(hud.Open,hud.Coats[2]);
                Separate(hud.Open,hud.NameField);
                Separate(hud.Safe.Find("Welcome/Profile card"),hud.Safe.Find("Welcome/치즈냥 베이커리"));

                hud.Show(true);
                hud.Display(day,view,0);
                Canvas.ForceUpdateCanvases();
                Separate(hud.Home,hud.Sound);
                Separate(hud.Haptics,hud.Action);
                Assert.That(Bounds(hud.Action).center.x,Is.EqualTo(hud.Safe.sizeDelta.x*.5f).Within(.01f));
                Assert.That(Bounds(hud.Home).yMin>Bounds(hud.Sound).yMax,Is.EqualTo(wraps));
                if (wraps)
                {
                    PaperContrast.Fit(hud,new Rect(0,0,w,h),w,h,1);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(Bounds(hud.Home).yMin,Is.EqualTo(Bounds(hud.Sound).yMin).Within(.01f));
                    Assert.That(Bounds(arrange).yMin,Is.GreaterThan(Bounds(batch).yMax));
                    Separate(arrange,hud.Safe.Find("Storefront/Shop door"));
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void ClosingWithAFingerDownDoesNotReprintReleasedPaper()
        {
            var parent=new GameObject("Close during press");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,1920,1080),1920,1080,1);
                var key=hud.Open;
                var skin=key.GetComponent<PaperSurface>();
                var sprite=skin.Ground.sprite;
                var material=skin.Ground.material;
                key.OnPointerDown(new PointerEventData(EventSystem.current)
                    { button=PointerEventData.InputButton.Left });
                Assert.That(skin.Pressed);
                Assert.That(sprite && material);

                // The parent owns the canvas and can outlive the HUD resources.
                hud.Dispose();
                Assert.That(!sprite && !material);
                ((RectTransform)key.transform).sizeDelta+=Vector2.one;
                parent.SetActive(false);
                Assert.That(skin.Pressed,Is.False);
                Assert.That(skin.Ground.sprite==null);
                Assert.That(art.theme.capsule!=null);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(1136,640,0,0,2)]
        [TestCase(2622,1206,186,60,3)]
        public void GrowthDebitAndReceiptUseTheSameClockEvenWhenReadingBackPixels(
            int w,int h,int sides,int bottom,int density)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.cash=book.opening=200;
            Assert.That(BakeryBusiness.TryRestore(book,out var store));
            var parent=new GameObject("Read the expansion receipt");
            try
            {
                double now=100;
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{},()=>now);
                var safe=new Rect(sides,bottom,w-2*sides,h-bottom);
                void Read() => PaperContrast.Fit(hud,safe,w,h,density);
                void Click(string name) =>
                    Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==name).onClick.Invoke();
                bool Starts(string value) => Array.Exists(hud.Safe.GetComponentsInChildren<Text>(),
                    t=>t.text.StartsWith(value,StringComparison.Ordinal));

                Read();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                Click("Ledger");
                Click("Growth");
                Click("Grow Floor");
                Click("Confirm growth");
                Assert.That(store.Cash,Is.EqualTo(80));
                Assert.That(store.Purchases,Is.EqualTo(120));
                var notice=hud.Safe.Find("Notice");
                Assert.That(notice.gameObject.activeSelf);
                for (int i=0;i<12;i++) Read();
                var wallet=Array.Find(hud.Safe.GetComponentsInChildren<PaperSurface>(),s=>s.name=="Available gold");
                var coin=(RectTransform)wallet.transform.Find("coin");
                Assert.That(wallet.role==PaperRole.Chip && coin.anchoredPosition.y>0 && Starts("보유 80골드"));
                now+=.14;
                Read();
                Assert.That(coin.anchoredPosition.y<0 && Starts("보유 80골드"));
                now+=.86;
                Read();
                Assert.That(coin.anchoredPosition.y,Is.EqualTo(0f).Within(.01f));
                Assert.That(Starts("보유 80골드"));
                Assert.That(notice.gameObject.activeSelf);
                now+=1.25;
                Read();
                Assert.That(!notice.gameObject.activeSelf);
                Assert.That(Starts("보유 80골드"));
                Assert.That(store.Purchases,Is.EqualTo(120));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(640,360,44,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(2622,1206,186,60,3)]
        public void ExpansionCardsLeaveTheCrewRowClearAndShortfallIsAPreview(
            int w,int h,int sides,int bottom,int density)
        {
            var store=new BakeryBusiness();
            store.StartService();
            var parent=new GameObject("Choose an expansion without spending");
            var art=WorkshopArt.Load();
            try
            {
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(sides,bottom,w-2*sides,h-bottom),w,h,density);
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                PaperButton Find(string name) =>
                    Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==name);
                void Click(string name)
                {
                    var key=Find(name);
                    Assert.That(key && key.IsInteractable(),Is.True,name);
                    key.onClick.Invoke();
                    Canvas.ForceUpdateCanvases();
                }
                Rect Bounds(Component target)
                {
                    var corners=new Vector3[4];
                    ((RectTransform)target.transform).GetWorldCorners(corners);
                    var a=hud.Safe.InverseTransformPoint(corners[0]);
                    var b=hud.Safe.InverseTransformPoint(corners[2]);
                    return Rect.MinMaxRect(a.x,a.y,b.x,b.y);
                }
                Click("Ledger");
                Click("Growth");
                foreach (var name in new[]{"Grow Floor","Grow Staff","Grow Branch"})
                {
                    var card=Bounds(Find(name));
                    Assert.That(card.height,Is.AtLeast(hud.Touch-.01f));
                    foreach (var link in new[]{"Team","Dispatch"})
                    {
                        var footer=Bounds(Find(link));
                        Assert.That(footer.height,Is.AtLeast(hud.Touch-.01f));
                        Assert.That(card.yMin-footer.yMax,Is.AtLeast(art.theme.gap-.1f),name);
                    }
                }
                Click("Grow Floor");
                var pay=Find("Confirm growth");
                var paper=pay.GetComponent<PaperSurface>();
                var symbol=Array.Find(paper.Face.GetComponentsInChildren<Image>(),i=>i.sprite==art.theme.padlock);
                var words=Bounds(paper.Face.GetComponentInChildren<Text>());
                Assert.That(!pay.interactable && paper.Inactive && !paper.Shadow.enabled && symbol);
                Assert.That(paper.role,Is.EqualTo(PaperRole.Secondary));
                Assert.That(paper.Hint,Does.Contain("80골드"));
                Assert.That(Bounds(symbol).xMax,Is.LessThan(words.xMin));
                Assert.That(Bounds(symbol).center.y,Is.EqualTo(words.center.y).Within(.1f));
                Assert.That(Find("Track expansion").GetComponent<PaperSurface>().role,Is.EqualTo(PaperRole.Primary));
                Click("Track expansion");
                Assert.That(Find("Track expansion").GetComponent<PaperSurface>().role,Is.EqualTo(PaperRole.Secondary));
                Assert.That(store.TrackedProject==FitOut.Floor && store.Cash==40 && !store.Expanded);
                Assert.That(BakeryBusiness.TryRestore(store.Snapshot(),out var saved));
                Assert.That(saved.TrackedProject==FitOut.Floor && saved.Cash==40 && saved.Purchases==0);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(1136,640,0,0,2,0,0,0,true)]
        [TestCase(2622,1206,186,60,3,0,0,0,true)]
        [TestCase(1136,640,0,0,2,1,0,0,true)]
        [TestCase(2622,1206,186,60,3,1,1,0,false)]
        [TestCase(1136,640,0,0,2,2,1,1,true)]
        public void AGoalFromALockedExpansionRetainsTheOriginalQuote(
            int w,int h,int sides,int bottom,int density,int floor,int staff,int branches,bool outlet)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.floor=floor;
            book.staff=staff;
            book.branches=branches;
            book.opening=book.cash=500;
            Assert.That(BakeryBusiness.TryRestore(book,out var store));
            var parent=new GameObject("Follow a locked expansion");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                var safe=new Rect(sides,bottom,w-2*sides,h-bottom);
                void Fit(int shift=0) => PaperContrast.Fit(hud,new Rect(safe.x+shift,safe.y,
                    safe.width-2*shift,safe.height),w,h,density);
                PaperButton Find(string title) => Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==title);
                void Click(string title)
                {
                    var key=Find(title);
                    Assert.That(key && key.IsInteractable(),Is.True,title);
                    key.onClick.Invoke();
                    Canvas.ForceUpdateCanvases();
                }
                Fit();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                Click("Ledger");
                Click("Growth");
                var request=outlet ? FitOut.Branch : FitOut.Staff;
                var step=store.ExpansionStep(request).Value;
                bool Goal(string text) => Array.Exists(Find("Track expansion").GetComponentsInChildren<Text>(),
                    t=>t.text==text);
                Assert.That(store.TrackProject(FitOut.Showcase));
                Click("Grow "+request);
                Assert.That(Find("Confirm growth")==null && Find("Track expansion")==null);
                Click("Required estimate");
                Assert.That(Find("Confirm growth") && store.TrackedProject==FitOut.Showcase && Goal("목표 변경"));
                Click("Track expansion");
                Assert.That(Goal("목표 해제"));
                Assert.That(store.TrackedProject,Is.EqualTo(step));
                Assert.That(store.Cash==500 && !store.Expanded && store.Purchases==0);
                Fit(2*density);
                Click("Keep shop");
                Assert.That(Find("Required estimate") && Find("Confirm growth")==null);
                Click("Close page");
                Click("Grow "+step);
                Click("Track expansion");
                Assert.That(!store.TrackedProject.HasValue && store.Cash==500 && !store.Expanded);
                Assert.That(Goal("달력에 표시"));
                Click("Track expansion");
                Click("Confirm growth");
                Assert.That(store.Expanded && !store.TrackedProject.HasValue);
                Assert.That(store.Cash,Is.EqualTo(500-store.Purchases));
                Assert.That(store.Level(step),Is.EqualTo(step==FitOut.Floor ? floor+1 : staff+1));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,1)]
        [TestCase(640,360,44,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(2436,1125,132,63,3)]
        [TestCase(2622,1206,186,60,3)]
        [TestCase(2360,1640,0,40,2)]
        public void MenuAndRefillReserveAFullLineForPricesAndSelectedTargets(
            int w,int h,int sides,int bottom,int density)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.floor=2;
            book.equipment=7;
            book.unlocked=120;
            book.opening=book.cash=23456;
            Assert.That(BakeryBusiness.TryRestore(book,out var store));
            Assert.That(store.SetGoal(Bread.Cake,10) && store.SetTag(Bread.Cake,160));
            var run=new ShopRun(store);
            run.Automate(true);
            var parent=new GameObject("Menu fit");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                PaperButton Key(string name) => Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==name);
                void Click(string name) => Key(name).onClick.Invoke();
                void Check(Bread id,string words,bool chosen)
                {
                    Canvas.ForceUpdateCanvases();
                    var key=Key("Recipe "+id);
                    Assert.That(key.GetComponent<PaperSurface>().Chosen,Is.EqualTo(chosen));
                    var labels=key.GetComponentsInChildren<Text>();
                    Assert.That(labels[1].text,Is.EqualTo(words));
                    foreach (var label in labels)
                    {
                        using var letters=new TextGenerator();
                        letters.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));
                        Assert.That(letters.lineCount,Is.EqualTo(1),label.text);
                        Assert.That(letters.characterCountVisible,Is.EqualTo(label.text.Length),label.text);
                    }
                }
                PaperContrast.Fit(hud,new Rect(sides,bottom,w-2*sides,h-bottom),w,h,density);
                hud.ConnectBakery(run,()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                Click("Ledger");
                Click("Growth");
                Click("Grow Floor");
                Click("Recipe Cake");
                Check(Bread.Cake,"192 · 목표 10개",true);
                Click("Recipe Cake");
                Assert.That(store.SetGoal(Bread.Cheese,0));
                Click("Recipe Cheese");
                Click("Post menu");
                Check(Bread.Cheese,"10 · 목표 0개",false);
                Click("Recipe Cheese");
                Check(Bread.Cheese,"10 · 목표 1개",true);
                Assert.That(store.Goal(Bread.Cheese)==0 && store.MenuSelection==0);
                Click("Post goals");
                Assert.That(store.Goal(Bread.Cheese)==1 && store.MenuSelection==2 && Key("Grow Floor"));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        // The trial previews a value or restores the posted one. Only the
        // recipe or the quick price on the board can carry a selection mark.
        static void CheckTrial(PaperButton key,string context,string action,string hint)
        {
            Canvas.ForceUpdateCanvases();
            Assert.That(key && key.interactable);
            var paper=key.GetComponent<PaperSurface>();
            Assert.That(paper.role,Is.EqualTo(PaperRole.Secondary),key.name);
            Assert.That(paper.Chosen,Is.False,key.name);
            var badge=paper.Face.Find("Chosen");
            Assert.That(!badge || !badge.gameObject.activeInHierarchy,key.name);
            Assert.That(paper.Hint,Is.EqualTo(hint),key.name);
            var labels=key.GetComponentsInChildren<Text>();
            Assert.That(labels.Length,Is.EqualTo(2),key.name);
            Assert.That(labels[0].text,Is.EqualTo(context),key.name);
            Assert.That(labels[1].text,Is.EqualTo(action),key.name);
            foreach (var t in labels)
            {
                using var letters=new TextGenerator();
                letters.Populate(t.text,t.GetGenerationSettings(t.rectTransform.rect.size));
                Assert.That(letters.lineCount,Is.EqualTo(1),t.text);
                Assert.That(letters.characterCountVisible,Is.EqualTo(t.text.Length),t.text);
            }
        }

        [TestCase(568,320,59,21,1)]
        [TestCase(640,360,44,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(2436,1125,132,63,3)]
        [TestCase(2622,1206,186,60,3)]
        [TestCase(2360,1640,0,40,2)]
        public void CompareADifferentLoafAndUndoWithoutLosingTheQuotedPrice(
            int w,int h,int sides,int bottom,int density)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.day=12;
            book.floor=2;
            book.equipment=7;
            book.unlocked=120;
            book.opening=book.cash=0;
            Assert.That(BakeryBusiness.TryRestore(book,out var s));
            Assert.That(s.SetGoal(Bread.Cake,1) && s.SetTag(Bread.Cake,160));
            var run=new ShopRun(s);
            run.Automate(true);
            var parent=new GameObject("Menu help");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                PaperButton Find(string name) =>
                    Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==name);
                void Click(string name) => Find(name).onClick.Invoke();
                void Expect(string name,bool selected,params string[] values)
                {
                    Canvas.ForceUpdateCanvases();
                    var key=Find(name);
                    Assert.That(key && key.interactable && key.GetComponent<PaperSurface>().Chosen==selected,name);
                    var labels=key.GetComponentsInChildren<Text>();
                    Assert.That(labels.Length,Is.EqualTo(values.Length));
                    for (int i=0;i<labels.Length;i++)
                    {
                        var t=labels[i];
                        Assert.That(t.text,Is.EqualTo(values[i]));
                        using var letters=new TextGenerator();
                        letters.Populate(t.text,t.GetGenerationSettings(t.rectTransform.rect.size));
                        Assert.That(letters.lineCount,Is.EqualTo(1),t.text);
                        Assert.That(letters.characterCountVisible,Is.EqualTo(t.text.Length),t.text);
                    }
                }
                PaperContrast.Fit(hud,new Rect(sides,bottom,w-2*sides,h-bottom),w,h,density);
                hud.ConnectBakery(run,()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                Click("Calendar");
                Click("Edit menu");
                Click("Recipe Cake");
                Assert.That(!Find("Compare bread"));
                Click("Try menu price");
                CheckTrial(Find("Try menu price"),"192골드로","되돌리기","판매가 192골드로 돌아가요");
                CheckTrial(Find("Compare bread"),"무료 반죽","치즈빵","치즈빵 메뉴를 비교해요");
                Click("Compare bread");
                CheckTrial(Find("Compare bread"),"딸기 케이크","되돌리기","딸기 케이크 메뉴로 돌아가요");
                Expect("Post menu",false,"반죽 시작");
                Assert.That(!Find("Try menu price") && s.Price(Bread.Cake)==192 &&
                    s.MenuSelection==0 && s.Sample && run.Pending==0);
                Click("Compare bread");
                Expect("Recipe Cake",true,"딸기 케이크","144 · 목표 1개");
                CheckTrial(Find("Try menu price"),"192골드로","되돌리기","판매가 192골드로 돌아가요");
                Click("Compare bread");
                Click("Close page");
                Assert.That(s.MenuSelection==0 && s.Sample && run.Pending==0);
                Click("Edit menu");
                Assert.That(!Find("Try menu price") && !Find("Compare bread"));
                Click("Recipe Cake");
                Click("Try menu price");
                Click("Compare bread");
                Click("Post menu");
                Assert.That(!hud.Blocked && s.MenuSelection==2 && s.Price(Bread.Cake)==192 &&
                    s.Cash==0 && s.Materials==0 && run.Pending==3);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,1)]
        [TestCase(640,360,44,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(2436,1125,132,63,3)]
        [TestCase(2622,1206,186,60,3)]
        [TestCase(2360,1640,0,40,2)]
        public void AComparedPriceSurvivesReviewButClosingTheMenuCancelsEverything(
            int w,int h,int sides,int bottom,int density)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.day=12;
            book.floor=2;
            book.equipment=7;
            book.unlocked=120;
            book.opening=book.cash=23456;
            Assert.That(BakeryBusiness.TryRestore(book,out var store));
            Assert.That(store.SetGoal(Bread.Cake,0) && store.SetTag(Bread.Cake,160));
            var run=new ShopRun(store);
            run.Automate(true);
            var parent=new GameObject("Menu fit");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                PaperButton Key(string name) => Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==name);
                void Click(string name) => Key(name).onClick.Invoke();
                void Check(Bread id,string words,bool chosen)
                {
                    Canvas.ForceUpdateCanvases();
                    var key=Key("Recipe "+id);
                    Assert.That(key.GetComponent<PaperSurface>().Chosen,Is.EqualTo(chosen));
                    var labels=key.GetComponentsInChildren<Text>();
                    Assert.That(labels[1].text,Is.EqualTo(words));
                    foreach (var label in labels)
                    {
                        using var letters=new TextGenerator();
                        letters.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));
                        Assert.That(letters.lineCount,Is.EqualTo(1),label.text);
                        Assert.That(letters.characterCountVisible,Is.EqualTo(label.text.Length),label.text);
                    }
                }
                PaperContrast.Fit(hud,new Rect(sides,bottom,w-2*sides,h-bottom),w,h,density);
                hud.ConnectBakery(run,()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                Click("Ledger");
                Click("Growth");
                Click("Grow Floor");
                Click("Recipe Cake");
                Check(Bread.Cake,"192 · 목표 0개",true);
                CheckTrial(Key("Try menu price"),"수요 4명","144골드 보기","손님 예산에 맞춘 가격을 비교해요");
                Click("Try menu price");
                CheckTrial(Key("Try menu price"),"192골드로","되돌리기","판매가 192골드로 돌아가요");
                Check(Bread.Cake,"144 · 목표 0개",true);
                Click("Post menu");
                Check(Bread.Cake,"144 · 목표 0개",false);
                Click("Recipe Cake");
                Check(Bread.Cake,"144 · 목표 1개",true);
                Assert.That(store.Goal(Bread.Cake)==0 && store.MenuSelection==0 && store.Price(Bread.Cake)==192);
                Click("Close page");
                Check(Bread.Cake,"144 · 목표 0개",true);
                Click("Close page");
                Assert.That(store.Goal(Bread.Cake)==0 && store.MenuSelection==0 && store.Price(Bread.Cake)==192);
                Click("Grow Floor");
                Click("Recipe Cake");
                Check(Bread.Cake,"192 · 목표 0개",true);
                Click("Post menu");
                Click("Try menu price");
                Click("Recipe Cake");
                Check(Bread.Cake,"144 · 목표 1개",true);
                Click("Post goals");
                Assert.That(store.Goal(Bread.Cake)==1 && store.MenuSelection==(1<<(int)Bread.Cake) &&
                    store.Price(Bread.Cake)==144 && Key("Grow Floor"));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(640,360,44,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(2622,1206,186,60,3)]
        public void TheSecondBranchRetiresTomorrowsConstructionHint(
            int w,int h,int sides,int bottom,int density)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.floor=book.staff=2;
            book.branches=1;
            book.cash=book.opening=440;
            Assert.That(BakeryBusiness.TryRestore(book,out var store));
            var parent=new GameObject("Last outlet");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                void Fit() => PaperContrast.Fit(hud,new Rect(sides,bottom,w-2*sides,h-bottom),w,h,density);
                PaperButton Key(string name) => Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==name);
                void Click(string name) => Key(name).onClick.Invoke();
                bool Says(string words) => Array.Exists(hud.Safe.GetComponentsInChildren<Text>(),t=>t.text==words);
                Fit();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                Click("Ledger");
                Click("Growth");
                Assert.That(Says("공원점 · 치즈빵"));
                Click("Grow Branch");
                Click("Confirm growth");
                Fit();
                Assert.That(Says("보유 0골드") && Says("두 지점 모두 영업 중"));
                Assert.That(store.Cash==0 && store.Branches==2 && store.Expanded);
                foreach (string name in new[]{"Grow Floor","Grow Staff","Grow Branch"})
                    Assert.That(Key(name).IsInteractable() && Key(name).GetComponent<PaperSurface>().Chosen);
                Assert.That(Key("Dispatch").IsInteractable() && Key("Team").IsInteractable());
                Assert.That(Says("기본 메뉴 · 7칸") && Says("계산 · 진열") && Says("납품 0/8개"));
                Assert.That(Says("급여와 피로") && Says("빵 보내기") && Says("역 앞점 계약"));
                Click("Grow Floor");
                Click("Recipe Cheese");
                Fit();
                Click("Close page");
                Assert.That(Key("Grow Floor") && store.MenuSelection==0);
                Click("Grow Floor");
                Click("Recipe Cheese");
                Click("Post menu");
                Assert.That(Says("메뉴 1/7종") && store.MenuSelection==(1<<(int)Bread.Cheese));
                Click("Grow Staff");
                Click("Assign 1");
                Click("Slot Pantry");
                Fit();
                Click("Close page");
                Assert.That(Says("계산 · 재료") && store.Role(1)==Duty.Pantry);
                Click("Grow Branch");
                Click("Offer 2");
                Fit();
                Click("Back to outlets");
                Assert.That(Key("Grow Branch") && store.Orders(0).current==0);
                Click("Grow Branch");
                Click("Offer 2");
                Click("Sign order");
                Assert.That(Says("납품 0/7개") && store.Orders(0).current==2);
                Click("Dispatch");
                Click("Orders 1");
                Click("Back to outlets");
                Assert.That(Key("Orders 1"),Is.Not.Null);
                Click("Close page");
                Click("Close page");
                Click("Calendar");
                Click("Edit menu");
                Click("Close page");
                Assert.That(Key("Edit menu"),Is.Not.Null);
                Assert.That(store.Cash==0 && store.Purchases==440 && store.Branches==2 && store.Shipped==0);
                Assert.That(BakeryBusiness.TryRestore(store.Snapshot(),out var after));
                Assert.That(after.Role(1)==Duty.Pantry && after.Orders(0).current==2 && after.MenuSelection==store.MenuSelection);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void PurchaseNoticeKeepsItsInkThroughTheLastVisibleFrame()
        {
            var parent=new GameObject("Receipt time");
            try
            {
                double now=100;
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{},()=>now);
                var safe=new Rect(0,0,1024,768);
                PaperContrast.Fit(hud,safe,1024,768,1);
                hud.Notify("보조 화덕 완성 · 280골드 사용");
                var notice=hud.Safe.Find("Notice");
                var group=notice.GetComponent<CanvasGroup>();
                var label=notice.GetComponentInChildren<BakeryText>();
                var paper=notice.GetComponent<PaperSurface>().Ground;
                Assert.That(group.blocksRaycasts,Is.False);
                Assert.That((Color32)label.color,Is.EqualTo(art.theme[Pigment.Cream50]));
                Assert.That((Color32)paper.color,Is.EqualTo(art.theme.Tint(Pigment.Cocoa900,.9f)));
                double Light(Color32 c) => PictureTone.Luminance(c.r,c.g,c.b);
                float start=((RectTransform)notice).anchoredPosition.y;
                for (int i=0;i<160;i++)
                {
                    now=102+i*.001;
                    hud.Fit(safe,1024,768,1);
                    Assert.That(label.isActiveAndEnabled && paper.isActiveAndEnabled);
                    Assert.That(label.text,Is.EqualTo("보조 화덕 완성 · 280골드 사용"));
                    // Conservative linear-light blend over a white scene, rounding
                    // both alphas down to eight bits before applying the ink.
                    double bg=Math.Floor(255*paper.color.a*group.alpha)/255;
                    double fg=Math.Floor(255*label.color.a*group.alpha)/255;
                    double back=Light(paper.color)*bg+1-bg;
                    double front=Light(label.color)*fg+back*(1-fg);
                    Assert.That(PictureTone.Contrast(front,back),Is.GreaterThanOrEqualTo(art.theme.minContrast));
                    if (i==0) Assert.That(group.alpha,Is.EqualTo(1));
                }
                Assert.That(group.alpha,Is.LessThan(1));
                Assert.That(((RectTransform)notice).anchoredPosition.y,Is.GreaterThan(start));
                hud.Notify("쿠키 출근 · 계산");
                Assert.That(label.text,Is.EqualTo("쿠키 출근 · 계산"));
                Assert.That(group.alpha,Is.EqualTo(1));
                Assert.That(((RectTransform)notice).anchoredPosition.y,Is.EqualTo(start));
                now+=1.99;
                hud.Fit(safe,1024,768,1);
                Assert.That(label.isActiveAndEnabled && group.alpha==1);
                now+=.18;
                hud.Fit(safe,1024,768,1);
                Assert.That(!notice.gameObject.activeSelf && !label.isActiveAndEnabled && !paper.isActiveAndEnabled);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,1)]
        [TestCase(640,360,44,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(2622,1206,186,60,3)]
        [TestCase(2360,1640,0,40,2)]
        public void MenuReceiptKeepsTheHeadingAndTheReactionKey(
            int w,int h,int inset,int bottom,int density)
        {
            var parent=new GameObject("Menu receipt");
            try
            {
                double now=10;
                var safe=new Rect(inset,bottom,w-inset*2,h-bottom);
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{},()=>now);
                PaperContrast.Fit(hud,safe,w,h,density);
                var seed=new BakeryBusiness();
                seed.StartService();
                var b=seed.Snapshot();
                b.day=12;
                b.floor=2;
                b.unlocked=120;
                b.equipment=7;
                b.automatic=true;
                b.cash=b.opening=120;
                Assert.That(BakeryBusiness.TryRestore(b,out var s));
                Assert.That(s.SetGoal(Bread.Cake,1) && s.SetTag(Bread.Cake,160));
                s.Advance(BakeryBusiness.Arrival);
                var ticket=s.Wanted;
                hud.ConnectBakery(new ShopRun(s),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                PaperButton Button(string id) =>
                    Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),key=>key.name==id);
                foreach (string key in new[]{"Calendar","Edit menu","Recipe Cake","Try menu price","Post menu"})
                    Button(key).onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                var heading=Array.Find(hud.Safe.GetComponentsInChildren<Text>(),t=>t.text=="가게 한눈에");
                Assert.That(heading && heading.isActiveAndEnabled);
                var receipt=hud.Safe.Find("Notice");
                Assert.That(receipt.gameObject.activeSelf);
                Assert.That(receipt.GetComponentInChildren<Text>().text,Is.EqualTo("딸기 케이크 144골드 · 목표 1개"));
                var edit=Button("Edit menu");
                var reaction=Button("Read reaction");
                var close=Button("Close page");
                var corners=new Vector3[4];
                ((RectTransform)receipt).GetWorldCorners(corners);
                var link=new Vector3[4];
                edit.GetComponent<RectTransform>().GetWorldCorners(link);
                if (corners[0].y<link[2].y && corners[2].y>link[0].y)
                    Assert.That(corners[2].x,Is.LessThan(link[0].x));
                Assert.That(s.Wanted==ticket && s.RecentChange.skipTicket);
                now+=2.2;
                hud.Fit(safe,w,h,density);
                Canvas.ForceUpdateCanvases();
                Assert.That(heading.isActiveAndEnabled && !receipt.gameObject.activeSelf);
                Assert.That(edit==Button("Edit menu") && reaction==Button("Read reaction") && close==Button("Close page"));
                var after=new Vector3[4];
                edit.GetComponent<RectTransform>().GetWorldCorners(after);
                Assert.That(after,Is.EqualTo(link));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,1,true)]
        [TestCase(1136,640,0,0,2,true)]
        [TestCase(1920,1080,0,0,1,false)]
        [TestCase(2622,1206,186,60,3,true)]
        public void ShortNoticesKeepTheTitleAndNeverDisplaceCloseOrTheNextHint(
            int w,int h,int inset,int bottom,int density,bool usesHeader)
        {
            var parent=new GameObject("Notice layout");
            try
            {
                double now=10;
                var safe=new Rect(inset,bottom,w-inset*2,h-bottom);
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{},()=>now);
                PaperContrast.Fit(hud,safe,w,h,density);
                var store=new BakeryBusiness();
                store.StartService();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);

                PaperButton Button(string id) =>
                    Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==id);
                void CheckPage(string key,string words)
                {
                    Button(key).onClick.Invoke();
                    Canvas.ForceUpdateCanvases();
                    var line=Array.Find(hud.Safe.GetComponentsInChildren<Text>(),t=>t.text==words);
                    Assert.That(line,Is.Not.Null,key);
                    var position=line.rectTransform.anchoredPosition;
                    var measure=line.rectTransform.sizeDelta;
                    var close=Button("Close page");
                    var bounds=close.GetComponent<RectTransform>();
                    var original=new Vector3[4];
                    bounds.GetWorldCorners(original);

                    hud.Notify("가게 소식");
                    var notice=hud.Safe.Find("Notice");
                    // The large sheet has the end of its heading free. On
                    // the compact goal sheet let the reminder replace the
                    // help line. Keep its title and its close key in place.
                    bool borrowHint=usesHeader && key=="Mission";
                    Assert.That(line.isActiveAndEnabled,Is.EqualTo(!borrowHint),key+" during short sale");
                    if (usesHeader && !borrowHint)
                    {
                        var r=(RectTransform)notice;
                        Assert.That(r.anchoredPosition.x+r.sizeDelta.x/2,
                            Is.LessThan(bounds.localPosition.x-bounds.rect.width/2),key+" keeps the exit free");
                    }
                    now+=1.95;
                    hud.Notify("치즈빵 · 보충 목표 4개");
                    now+=.25; // Past the first notice's deadline only.
                    hud.Fit(safe,w,h,density);
                    Assert.That(notice.GetComponentInChildren<Text>().text,Is.EqualTo("치즈빵 · 보충 목표 4개"));
                    Assert.That(!notice.GetComponent<CanvasGroup>().blocksRaycasts);
                    Assert.That(line.isActiveAndEnabled,Is.EqualTo(!borrowHint),key+" during second sale");
                    if (borrowHint)
                        Assert.That(Array.Exists(hud.Safe.GetComponentsInChildren<Text>(),
                            t=>t.isActiveAndEnabled && t.text=="치즈의 작은 목표"));

                    now+=1.92;
                    hud.Fit(safe,w,h,density);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(!notice.gameObject.activeSelf && line.isActiveAndEnabled);
                    Assert.That(line.text,Is.EqualTo(words));
                    Assert.That(line.rectTransform.anchoredPosition,Is.EqualTo(position));
                    Assert.That(line.rectTransform.sizeDelta,Is.EqualTo(measure));
                    Assert.That(Button("Close page"),Is.SameAs(close));
                    var restored=new Vector3[4];
                    bounds.GetWorldCorners(restored);
                    Assert.That(restored,Is.EqualTo(original));
                    close.onClick.Invoke();
                    Assert.That(hud.Blocked,Is.False);
                }
                CheckPage("Calendar","가게 한눈에");
                CheckPage("Mission",$"다음 목표   빵 {store.NextMission.Target}개 진열하기");
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void ReleasingAnOldHintCannotDismissANewerSaleOrAnotherFinger()
        {
            var parent=new GameObject("Hint owner");
            try
            {
                double now=0;
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{},()=>now);
                PaperContrast.Fit(hud,new Rect(0,0,1920,1080),1920,1080,1);
                var first=hud.Open;
                var second=hud.Home;
                second.transform.parent.gameObject.SetActive(true);
                first.interactable=second.interactable=false;
                first.GetComponent<PaperSurface>().Hint="진열대가 가득 찼어요";
                second.GetComponent<PaperSurface>().Hint="치즈빵이 없어요";
                var a=new PointerEventData(EventSystem.current){pointerId=7};
                var b=new PointerEventData(EventSystem.current){pointerId=8};
                first.OnPointerDown(a);
                var label=hud.Safe.Find("Notice").GetComponentInChildren<BakeryText>();
                Assert.That(label.text,Is.EqualTo("진열대가 가득 찼어요"));
                second.OnPointerDown(b);
                first.OnPointerUp(a);
                now=4;
                hud.Fit(new Rect(0,0,1920,1080),1920,1080,1);
                Assert.That(label.isActiveAndEnabled && label.text=="치즈빵이 없어요");
                hud.Notify("목표 보상 +8골드");
                second.OnPointerUp(b);
                Assert.That(label.isActiveAndEnabled && label.text=="목표 보상 +8골드");
                var surface=first.GetComponent<PaperSurface>();
                var resting=surface.Ground.color;
                int calls=0;
                first.onClick.AddListener(()=>calls++);
                first.OnPointerDown(a);
                Assert.That(surface.Pressed && surface.Inactive && !surface.Shadow.enabled);
                Assert.That(surface.Face.localScale.x,Is.EqualTo(.96f));
                Assert.That(surface.Ground.color,Is.Not.EqualTo(resting));
                first.OnPointerUp(a);
                first.OnPointerClick(a);
                Assert.That(calls,Is.Zero);
                Assert.That(surface.Pressed,Is.False);
                Assert.That(surface.Ground.color,Is.EqualTo(resting));
                Assert.That(label.isActiveAndEnabled && label.text=="진열대가 가득 찼어요");
                now+=1.9;
                hud.Fit(new Rect(0,0,1920,1080),1920,1080,1);
                Assert.That(label.isActiveAndEnabled);
                now+=.3;
                hud.Fit(new Rect(0,0,1920,1080),1920,1080,1);
                Assert.That(label.isActiveAndEnabled,Is.False);
                first.OnPointerDown(a);
                first.OnPointerExit(a);
                first.OnPointerUp(a);
                Assert.That(!surface.Pressed && !label.isActiveAndEnabled);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void SlidingOffOrLiftingASecondFingerCannotCommitTheFirstTap()
        {
            var parent=new GameObject("Two fingers");
            try
            {
                int taps=0;
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>taps++,()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,1920,1080),1920,1080,1);
                var key=hud.Open;
                var face=key.GetComponent<PaperSurface>();
                var first=new PointerEventData(EventSystem.current) { pointerId=7, eligibleForClick=true };
                var other=new PointerEventData(EventSystem.current) { pointerId=8, eligibleForClick=true };
                key.OnPointerDown(first);
                key.OnPointerDown(other);
                key.OnPointerUp(other);
                key.OnPointerClick(other);
                Assert.That(face.Pressed && taps==0);
                key.OnPointerExit(first);
                Assert.That(!face.Pressed && !first.eligibleForClick);
                key.OnPointerEnter(first);
                key.OnPointerUp(first);
                key.OnPointerClick(first);
                Assert.That(taps,Is.Zero);
                first.eligibleForClick=true;
                key.OnPointerDown(first);
                key.OnPointerUp(first);
                key.OnPointerClick(first);
                key.OnPointerClick(first);
                Assert.That(taps,Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(0)]
        [TestCase(1)]
        public void QuickPricesUseAvailableLoavesWhenTheAutoGoalIsZero(int ready)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            seed.SetGoal(Bread.Cheese,0);
            var book=seed.Snapshot();
            book.stock[(int)Bread.Cheese]=book.made[(int)Bread.Cheese]=ready;
            book.materials=ready*5;
            book.cash-=book.materials;
            Assert.That(BakeryBusiness.TryRestore(book,out var store));
            var run=new ShopRun(store);
            run.Automate(true);
            var parent=new GameObject("Manual loaf");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(59,21,450,299),568,320,1);
                hud.ConnectBakery(run,()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                hud.Today();
                bool Says(string value) => Array.Exists(hud.Safe.GetComponentsInChildren<Text>(),t=>t.text==value);
                Assert.That(Says($"수요 3명 · 판매 최대 {ready}명 · {3-ready}개 부족"));
                Assert.That(Array.Exists(hud.Safe.GetComponentsInChildren<Text>(),
                    t=>t.text.StartsWith("추천 시 재고·보충 이익 ")));
                for (int tier=-1;tier<=1;tier++)
                {
                    var button=Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name=="Price "+tier);
                    var expected=ready==0 ? "재고 없음" : $"1명 · 이익 +{5+2*tier}";
                    Assert.That(Array.Exists(button.GetComponentsInChildren<Text>(),t=>t.text==expected));
                }
                Assert.That(!Says("3명 · 이익 +15"));
                void Click(string key) =>
                    Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==key).onClick.Invoke();
                Click("Fine price");
                Assert.That(Says("판매 최대"));
                Assert.That(Says($"{ready}/3명"));
                // The amount is in gold. Only the change in parentheses is signed.
                Assert.That(Says("원가 뺀 이익"));
                Assert.That(Says(ready==0 ? "0골드" : "5골드"));
                Assert.That(!Says("15골드"));
                Assert.That(Says($"수요 3명 · 목표 0개 · {3-ready}개 부족"));
                Click("Dearer");
                Assert.That(Says($"{ready}/3명"));
                Assert.That(Says(ready==0 ? "0골드" : "6골드  (+1)"));
                Assert.That(!Says("18골드  (+3)"));
                Assert.That(Says(ready==0 ? "수요 1명 · 목표 0개 · 1개 부족" :
                    "예상 매출 11골드 · 예산 초과 2명"));
                Assert.That(store.Price(Bread.Cheese),Is.EqualTo(10));
                Assert.That(store.Sales,Is.Zero);
                Click("Undo price");
                Assert.That(store.Price(Bread.Cheese),Is.EqualTo(10));
                Assert.That(store.Stock(Bread.Cheese),Is.EqualTo(ready));
                Assert.That(store.Cash,Is.EqualTo(40-5*ready));
                Assert.That(store.Completed,Is.Zero);
                Assert.That(store.Automatic);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,59,21,1)]
        [TestCase(1136,640,0,0,2)]
        [TestCase(1920,1080,0,0,1)]
        [TestCase(2360,1640,0,40,2)]
        [TestCase(2622,1206,186,60,3)]
        public void QuickPricesMatchTheLedgerWithoutChangingOrdersOrCoveringDemand(
            int w,int h,int inset,int bottom,int density)
        {
            var parent=new GameObject("Shop prices");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(inset,bottom,w-inset*2,h-bottom),w,h,density);
                var store=new BakeryBusiness();
                store.StartService();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);

                PaperButton Key(string name) => Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),
                    b=>b.name==name);
                PaperButton BuyAt(int tier) => Key("Price "+tier);
                bool Says(string value) => Array.Exists(hud.Safe.GetComponentsInChildren<Text>(),t=>t.text==value);
                int wallet=store.Cash;
                hud.Today();
                Canvas.ForceUpdateCanvases();
                for (int tier=-1;tier<=1;tier++)
                {
                    var key=BuyAt(tier);
                    var card=key.GetComponent<PaperSurface>();
                    Assert.That(card.role,Is.EqualTo(PaperRole.Card));
                    Assert.That(card.fill,Is.EqualTo(Pigment.Cream100));
                    Assert.That(card.Chosen,Is.EqualTo(tier==0));
                    var text=key.GetComponentsInChildren<Text>();
                    var estimate=store.Estimate(Bread.Cheese,100+20*tier);
                    var coin=Array.Find(key.GetComponentsInChildren<Image>(),i=>i.sprite==art.Tool("coin"));
                    var demand=Array.Find(text,t=>t.text==$"{estimate.Buyers}명 · 이익 +{estimate.Margin}");
                    Assert.That(Array.Exists(text,t=>t.text==BakeryBusiness.Quote(Bread.Cheese,tier)+"골드"));
                    Assert.That(coin!=null && demand!=null,"Both the price unit and its forecast must fit");
                    var icon=coin.rectTransform;
                    var line=demand.rectTransform;
                    Assert.That(icon.TransformPoint(new Vector3(0,icon.rect.yMin)).y,
                        Is.GreaterThan(line.TransformPoint(new Vector3(0,line.rect.yMax)).y));
                    Assert.That(Array.Exists(key.GetComponentsInChildren<Transform>(),t=>t.name=="Chosen"),
                        Is.EqualTo(tier==0));
                }
                Assert.That(store.Price(Bread.Cheese),Is.EqualTo(10));
                BuyAt(1).onClick.Invoke();
                Assert.That(store.Price(Bread.Cheese),Is.EqualTo(12));
                Assert.That(Says("10→12골드 · 수요 3→1명"));
                Assert.That(BuyAt(1).GetComponent<PaperSurface>().Chosen);
                Assert.That(!BuyAt(0).GetComponent<PaperSurface>().Chosen);
                var yellow=Array.FindAll(hud.Safe.GetComponentsInChildren<PaperButton>(),
                    b=>b.GetComponent<PaperSurface>().fill==Pigment.Cheese400);
                Assert.That(yellow.Length,Is.EqualTo(1));
                Assert.That(yellow[0].name,Is.EqualTo("Pin recipe"));
                BuyAt(1).onClick.Invoke();
                Assert.That(Says("지금 판매가 · 12골드"));
                Assert.That(Says("다 구우면 1/3명   ·   매출 12   ·   이익 +7"));
                Assert.That(Says("이 빵") && Says("가게"));
                var sample=store.RecentChange;
                Key("Fine price").onClick.Invoke();
                var prior=Key("Try prior");
                void Prior(bool restoring)
                {
                    if (restoring)
                        CheckTrial(prior,"12골드로","되돌리기","판매가 12골드로 돌아가요");
                    else
                        CheckTrial(prior,"직전 가격","10골드 보기","바꾸기 전 가격을 남은 주문과 재고로 다시 비교해요");
                    Assert.That(store.Price(Bread.Cheese),Is.EqualTo(12));
                }
                Prior(false);
                prior.onClick.Invoke();
                Prior(true);
                Assert.That(Says("10골드로 바꾸기"));
                Key("Dearer").onClick.Invoke();
                Prior(false);
                Key("Cheaper").onClick.Invoke();
                Prior(true);
                prior.onClick.Invoke();
                Prior(false);
                Assert.That(!Key("Apply price").interactable);
                prior.onClick.Invoke();
                Key("Undo price").onClick.Invoke();
                Assert.That(store.RecentChange,Is.EqualTo(sample));
                Assert.That(store.Price(Bread.Cheese),Is.EqualTo(12));
                Key("Fine price").onClick.Invoke();
                Key("Try prior").onClick.Invoke();
                Key("Apply price").onClick.Invoke();
                Assert.That(store.Price(Bread.Cheese),Is.EqualTo(10));
                Assert.That(BuyAt(0).GetComponent<PaperSurface>().Chosen);
                Assert.That(store.TryPreviousPrice(Bread.Cheese,out var tick) && tick==120);
                Assert.That(store.Cash,Is.EqualTo(wallet));
                Assert.That(store.Completed,Is.Zero);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(640,360,1f)]
        [TestCase(1136,640,2f)]
        [TestCase(1136,640,2.0375f)]
        [TestCase(1334,750,2.0375f)]
        [TestCase(1920,1080,1f)]
        [TestCase(2622,1206,3f)]
        public void TheLongestRecipeAndAllFiveQuantitiesFitAboveTheTouchFloor(int w,int h,float density)
        {
            var parent=new GameObject("Small shop");
            try
            {
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,w,h),w,h,density);
                var book=new ShopBook {equipment=1<<(int)FitOut.Mixer};
                Assert.That(BakeryBusiness.TryRestore(book,out var store));
                store.StartService();
                hud.ConnectBakery(new ShopRun(store),()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                PaperButton Button(string name) =>
                    Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==name);
                Canvas.ForceUpdateCanvases();
                void Fits(Text label,string words)
                {
                    using var letters=new TextGenerator();
                    letters.Populate(words,label.GetGenerationSettings(label.rectTransform.rect.size));
                    Assert.That(letters.lineCount,Is.EqualTo(1),words);
                    Assert.That(letters.characterCountVisible,Is.EqualTo(words.Length),words);
                    Assert.That(letters.fontSizeUsedForBestFit/label.pixelsPerUnit,
                        Is.GreaterThanOrEqualTo(art.theme.minimum-.01f),words);
                }

                Fits(Button("Shop door").GetComponentInChildren<Text>(),"자동 켜기");
                var recipe=Button("Recipes").transform.Find("Paper/Bread name").GetComponent<Text>();
                var oven=hud.Safe.Find("Storefront/Baking/Second oven").GetComponent<Text>();
                foreach (var bread in ShopMenu.All)
                {
                    Fits(recipe,bread.Name);
                    Fits(oven,(w<=1136 ? "" : "보조 ")+bread.Name+" 48초");
                }

                var tray=Button("Recipes");
                Assert.That(tray,Is.TypeOf<PantryButton>());
                Assert.That(Button("Batch"),Is.Null);
                tray.onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                Assert.That(Button("Recipe mode"),Is.Not.Null);
                var quantity=Button("Batch").GetComponentsInChildren<Text>();
                Assert.That(Array.ConvertAll(quantity,t=>t.text),Is.EqualTo(new[]{"치즈빵","수량"}));
                var cheese=Button("Recipe Cheese").GetComponentsInChildren<Text>();
                var croissant=Button("Recipe Croissant").GetComponentsInChildren<Text>();
                var lesson=Button("Recipe Cake").GetComponentsInChildren<Text>();
                Assert.That(cheese[1].text,Is.EqualTo("15골드  3개  6초"));
                Assert.That(croissant[1].text,Is.EqualTo("14골드  2개  9초"));
                Assert.That(lesson[1].text,Is.EqualTo("수업 12,000골드"));
                Assert.That(Array.Exists(Button("Recipe Cake").GetComponentsInChildren<Image>(),
                    i=>i.sprite==art.theme.padlock),Is.True);
                foreach (var line in new[]{cheese[1],croissant[1],lesson[1],quantity[0],quantity[1]})
                    Fits(line,line.text);
                Button("Batch").onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                RectTransform Row(string name) => (RectTransform)Button(name).transform;
                Assert.That(store.BatchLimit,Is.EqualTo(5));
                var previous=Row("Quantity 1");
                for (int n=2;n<=store.BatchLimit;n++)
                {
                    var current=Row("Quantity "+n);
                    float gap=current.anchoredPosition.x-previous.anchoredPosition.x-
                        (current.rect.width+previous.rect.width)*.5f;
                    Assert.That(gap,Is.GreaterThanOrEqualTo(art.theme.gap));
                    previous=current;
                }
                var cash=store.Cash;
                var amount=store.Portions;
                PaperContrast.Fit(hud,new Rect(1,0,w-2,h),w,h,density);
                Assert.That(Button("Quantity 1"),Is.Not.Null);
                hud.BackPage();
                Assert.That(Button("Recipe Cheese"),Is.Not.Null);
                Assert.That(Button("Recipe Cheese").GetComponentsInChildren<Text>()[1].text,
                    Is.EqualTo("15골드  3개  6초"));
                Button("Close page").onClick.Invoke();
                Assert.That(hud.Blocked,Is.False);
                ((PantryButton)tray).Measure.Invoke();
                Assert.That(Button("Quantity 1"),Is.Not.Null);
                Button("Close page").onClick.Invoke();
                Assert.That(hud.Blocked,Is.False);
                Assert.That(store.Cash,Is.EqualTo(cash));
                Assert.That(store.Portions,Is.EqualTo(amount));
                Assert.That(store.Materials,Is.Zero);

                store.Advance(store.Guests*(BakeryBusiness.Visit+BakeryBusiness.Patience+BakeryBusiness.Exit));
                Assert.That(store.HasSettlement);
                Button("Ledger").onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                var yesterday=Row("Last shift");
                var middle=Row("Automation");
                var bottom=Row("Ledger today");
                float Space(RectTransform above,RectTransform below) =>
                    above.anchoredPosition.y-below.anchoredPosition.y-(above.rect.height+below.rect.height)*.5f;
                Assert.That(Space(yesterday,middle),Is.GreaterThanOrEqualTo(art.theme.gap));
                Assert.That(Space(middle,bottom),Is.GreaterThanOrEqualTo(art.theme.gap));
                foreach (var row in new[]{yesterday,middle,bottom})
                    Assert.That(row.rect.height,Is.GreaterThanOrEqualTo(hud.Touch));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(568,320,1)]
        [TestCase(640,360,1)]
        [TestCase(852,393,1)]
        [TestCase(1920,1080,1)]
        [TestCase(2622,1206,3)]
        [TestCase(2360,1640,2)]
        [TestCase(1136,640,2)]
        public void SoundRowsOwnTheirWordsAndCancelAReleaseOnTheOtherRow(int w,int h,int density)
        {
            var parent=new GameObject("Sound controls");
            try
            {
                int saves=0,masterChanges=0;
                var art=WorkshopArt.Load();
                using var hud=new ShopHud(parent.transform,art,()=>{},()=>{});
                PaperContrast.Fit(hud,new Rect(0,0,w,h),w,h,density);
                var mix=new VillageMix();
                hud.ConnectBakery(new ShopRun(new BakeryBusiness()),()=>{},v=>{},v=>{},()=>{},()=>{},
                    ()=>masterChanges++,mix,()=>saves++);
                hud.MainStore(false);
                hud.BackPage();
                Canvas.ForceUpdateCanvases();
                var rows=hud.Safe.GetComponentsInChildren<PaperButton>();
                PaperButton Row(string id) => Array.Find(rows,b=>b.name==id);
                var mute=Row("Mute music");
                var master=Row("Switch sound");
                Text State(PaperButton row) => row.transform.Find("Paper/State").GetComponent<Text>();
                RectTransform Knob(PaperButton row) => (RectTransform)row.transform.Find("Paper/Toggle/Knob");
                foreach (var row in new[]{mute,master})
                {
                    Assert.That(row,Is.Not.Null);
                    var labels=row.GetComponentsInChildren<Text>();
                    Assert.That(labels.Length,Is.EqualTo(2));
                    var title=Array.Find(labels,t=>t!=State(row));
                    Assert.That(title.text,Is.EqualTo(row==mute ? "마을 음악" : "전체 소리"));
                    var face=row.GetComponent<PaperSurface>().Face;
                    var track=(RectTransform)Knob(row).parent;
                    var nameBox=title.rectTransform;
                    Assert.That(nameBox.localPosition.x+nameBox.rect.xMin-face.rect.xMin,
                        Is.GreaterThanOrEqualTo(art.theme.gap-.01f));
                    Assert.That(face.rect.xMax-track.localPosition.x-track.rect.xMax,
                        Is.GreaterThanOrEqualTo(art.theme.gap-.01f));
                    foreach (var label in labels)
                    {
                        Assert.That(label.raycastTarget,Is.False);
                        var rect=(RectTransform)row.transform;
                        Assert.That(rect.rect.Contains(rect.InverseTransformPoint(label.transform.position)),label.text);
                    }
                    Assert.That(row.GetComponentsInChildren<Selectable>().Length,Is.EqualTo(1));
                    Assert.That(State(row).text,Is.EqualTo(row==mute ? "켜짐" : "꺼짐"));
                    Assert.That(Knob(row).anchoredPosition.x*(row==mute ? 1 : -1),Is.Positive);
                }

                var tap=new PointerEventData(EventSystem.current){pointerId=5,eligibleForClick=true};
                var underlay=mute.GetComponent<PaperSurface>().Ground;
                Assert.That(underlay.enabled,Is.False);
                mute.OnPointerDown(tap);
                Assert.That(underlay.enabled,Is.True);
                Assert.That((Color32)underlay.color,Is.EqualTo(art.theme[Pigment.Cream200]));
                Assert.That(State(mute).text,Is.EqualTo("켜짐"));
                mute.OnPointerExit(tap);
                Assert.That(underlay.enabled,Is.False);
                master.OnPointerEnter(tap);
                mute.OnPointerUp(tap);
                master.OnPointerClick(tap);
                mute.OnPointerClick(tap);
                Assert.That(tap.eligibleForClick,Is.False);
                Assert.That(masterChanges+saves,Is.Zero);
                Assert.That(mix.Muted,Is.False);

                void Press(PaperButton row)
                {
                    tap.eligibleForClick=true;
                    row.OnPointerDown(tap);
                    row.OnPointerUp(tap);
                    row.OnPointerClick(tap);
                    row.OnPointerClick(tap);
                    Assert.That(State(row).text,Is.EqualTo(row==mute ? "꺼짐" : "켜짐"));
                    Assert.That(Knob(row).anchoredPosition.x*(row==mute ? -1 : 1),Is.Positive);
                }
                Press(mute);
                Assert.That(mix.Muted);
                Assert.That(masterChanges,Is.Zero);
                Press(master);
                Assert.That(saves,Is.EqualTo(1));
                Assert.That(masterChanges,Is.EqualTo(1));
                var preview=Row("Preview music");
                Assert.That(preview.interactable,Is.False);
                tap.eligibleForClick=true;
                preview.OnPointerDown(tap);
                preview.OnPointerUp(tap);
                var notice=hud.Safe.Find("Notice");
                Assert.That(notice.gameObject.activeSelf,Is.True);
                master.onClick.Invoke();
                Assert.That(notice.gameObject.activeSelf,Is.False,
                    "The prior blocked preview should not cover a new status");
                hud.Notify("목표 보상 +8골드");
                Row("Music up").onClick.Invoke();
                Assert.That(notice.gameObject.activeSelf,Is.True);
                Assert.That(notice.GetComponentInChildren<Text>().text,Is.EqualTo("목표 보상 +8골드"));
                Assert.That(mix.Muted && mix.Percent==40 && !preview.interactable);
                master.onClick.Invoke();
                Assert.That(State(mute).text,Is.EqualTo("꺼짐"));
                mute.onClick.Invoke();
                Assert.That(!mix.Muted && mix.Percent==40 && preview.interactable);
                var plus=Row("Music up");
                for (int i=0;i<6;i++) plus.onClick.Invoke();
                Assert.That(!plus.interactable && mix.Percent==100);
                var full=Array.Find(hud.Safe.GetComponentsInChildren<Text>(),t=>t.text=="100%");
                Assert.That(full,Is.Not.Null);
                var key=(RectTransform)plus.transform;
                var percent=full.rectTransform;
                Assert.That(percent.localPosition.x+percent.rect.xMin-key.localPosition.x-key.rect.xMax,
                    Is.GreaterThanOrEqualTo(art.theme.gap-.01f));

                // A pending preview may be cancelled while silent. Its button
                // must not continue to report that sound is playing.
                void ExpectPreview(string caption,Pigment fill,bool enabled)
                {
                    Assert.That(preview.interactable,Is.EqualTo(enabled));
                    Assert.That(preview.GetComponentInChildren<Text>().text,Is.EqualTo(caption));
                    Assert.That(preview.GetComponent<PaperSurface>().fill,Is.EqualTo(fill));
                    foreach (var row in new[]{mute,master})
                    {
                        var track=Knob(row).parent.GetComponent<PaperSurface>();
                        bool on=State(row).text=="켜짐";
                        Assert.That((Color32)track.Ground.color,Is.EqualTo(art.theme[on ? Pigment.Mint500 : Pigment.Cocoa300]));
                        Assert.That(Knob(row).anchoredPosition.x*(on ? 1 : -1),Is.Positive);
                    }
                }
                preview.onClick.Invoke();
                ExpectPreview("듣기 중지",Pigment.Mint500,true);
                mute.onClick.Invoke();
                ExpectPreview("듣기 취소",Pigment.Cream100,true);
                master.onClick.Invoke();
                Assert.That(Array.Exists(hud.Safe.GetComponentsInChildren<Text>(),
                    t=>t.text=="두 스위치를 켜면 이어 들어요."));
                mute.onClick.Invoke();
                ExpectPreview("듣기 취소",Pigment.Cream100,true);
                master.onClick.Invoke();
                ExpectPreview("듣기 중지",Pigment.Mint500,true);
                var volume=hud.Safe.GetComponentInChildren<Slider>();
                volume.value=0;
                ExpectPreview("듣기 취소",Pigment.Cream100,true);
                mute.onClick.Invoke();
                Assert.That(Array.Exists(hud.Safe.GetComponentsInChildren<Text>(),
                    t=>t.text=="소리를 켜고 음량을 올리면 이어 들어요."));
                preview.onClick.Invoke();
                ExpectPreview("미리 듣기",Pigment.Cheese400,false);
                mute.onClick.Invoke();
                ExpectPreview("미리 듣기",Pigment.Cheese400,false);
                volume.value=3;
                ExpectPreview("미리 듣기",Pigment.Cheese400,true);
                Assert.That(mix.Percent,Is.EqualTo(30));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void AnotherKeyCannotCommitDuringAPressAndDisablingReleasesOwnership()
        {
            var parent=new GameObject("Switch controls");
            try
            {
                int opened=0,home=0;
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>opened++,()=>home++);
                PaperContrast.Fit(hud,new Rect(0,0,1920,1080),1920,1080,1);
                // Exercise the common key factory without adding a test-only control.
                hud.Home.transform.parent.gameObject.SetActive(true);
                var first=new PointerEventData(EventSystem.current) { pointerId=11, eligibleForClick=true };
                var other=new PointerEventData(EventSystem.current) { pointerId=12, eligibleForClick=true };
                hud.Open.OnPointerDown(first);
                hud.Home.OnPointerDown(other);
                Assert.That(!other.eligibleForClick && hud.Open.GetComponent<PaperSurface>().Pressed &&
                    !hud.Home.GetComponent<PaperSurface>().Pressed);
                hud.Open.gameObject.SetActive(false);
                hud.Home.OnPointerUp(other);
                hud.Home.OnPointerClick(other);
                Assert.That(home==0 && opened==0);
                other.eligibleForClick=true;
                hud.Home.OnPointerDown(other);
                hud.Home.OnPointerUp(other);
                hud.Home.OnPointerClick(other);
                Assert.That(home==1 && opened==0);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void TheFirstTapRevealsTheRestAndOnlyTheSecondTapLeaves()
        {
            var label=new GameObject("Buyer",typeof(RectTransform),typeof(BakeryText),typeof(CounterDialogue));
            try
            {
                const string message="치즈빵 주세요.\n예산 10골드";
                var dialogue=label.GetComponent<CounterDialogue>();
                var caption=label.GetComponent<BakeryText>();
                var theme=WorkshopArt.Load().theme;
                int turns=0;
                Assert.That(theme.charactersPerSecond,Is.EqualTo(30));
                dialogue.Begin(caption,message,theme.charactersPerSecond,()=>turns++);
                Assert.That(caption.text,Is.EqualTo("치"));
                var tap=new PointerEventData(EventSystem.current) { pointerId=3, eligibleForClick=true };
                dialogue.OnPointerDown(tap);
                dialogue.OnPointerUp(tap);
                dialogue.OnPointerClick(tap);
                Assert.That(caption.text,Is.EqualTo(message));
                dialogue.OnPointerClick(tap);
                Assert.That(turns,Is.Zero);
                dialogue.OnPointerDown(tap);
                dialogue.OnPointerUp(tap);
                dialogue.OnPointerClick(tap);
                Assert.That(turns,Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(label); }
        }

        [TestCase(568,320,1)]
        [TestCase(1136,640,2)]
        [TestCase(852,393,1)]
        [TestCase(2622,1206,3)]
        [TestCase(1920,1080,1)]
        public void AFullTillKeepsBothBalancesOnThePurchaseSlip(int w,int h,int density)
        {
            var parent=new GameObject("Large purchase slip");
            try
            {
                using var hud=new ShopHud(parent.transform,WorkshopArt.Load(),()=>{},()=>{});
                int edge=w==1920 ? 0 : 59*density;
                int chin=w==1920 ? 0 : 21*density;
                PaperContrast.Fit(hud,new Rect(edge,chin,w-2*edge,h-chin),w,h,density);
                var book=new ShopBook { opening=999999999,cash=999999999 };
                Assert.That(BakeryBusiness.TryRestore(book,out var store));
                store.StartService();
                var run=new ShopRun(store);
                hud.ConnectBakery(run,()=>{},v=>{},v=>{},()=>{},()=>{},()=>{},new VillageMix(),()=>{});
                hud.MainStore(false);
                foreach (string id in new[] {"Ledger","Growth","Grow Floor"})
                {
                    var key=Array.Find(hud.Safe.GetComponentsInChildren<PaperButton>(),b=>b.name==id);
                    Assert.That(key,Is.Not.Null,id);
                    key.onClick.Invoke();
                }
                Canvas.ForceUpdateCanvases();
                foreach (string part in new[] {"보유 999,999,999골드","구매 후 999,999,"})
                {
                    var balance=Array.Find(hud.Safe.GetComponentsInChildren<Text>(),t=>t.text.StartsWith(part));
                    Assert.That(balance,Is.Not.Null,part);
                    Assert.That(balance.cachedTextGenerator.lineCount,Is.EqualTo(1),
                        $"{balance.text} {balance.rectTransform.rect.size} needs {balance.preferredWidth}x{balance.preferredHeight}");
                    Assert.That(balance.cachedTextGenerator.characterCountVisible,Is.GreaterThanOrEqualTo(balance.text.Length));
                }
                Assert.That(store.Cash,Is.EqualTo(999999999));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase(800,640,16)]
        [TestCase(800,792,4)]
        [TestCase(800,800,0)]
        [TestCase(800,848,0)]
        public void PageTravelNeverSpendsTheSafetyMargin(int frame,int sheet,int expected)
        {
            Assert.That(PaperTurn.Travel(frame,sheet,BakeryTheme.TurnDistance),Is.EqualTo(expected));
        }

        [Test]
        public void PaperMotionIsTimedRestartsAndNeverMovesUnderAPressedFinger()
        {
            var turn=new PaperTurn();
            Assert.That(turn.Moving,Is.False);
            Assert.That(turn.Offset,Is.Zero);
            turn.Begin();
            Assert.That(turn.Moving);
            Assert.That(turn.Offset,Is.EqualTo(1));
            turn.Advance(.05f,false);
            Assert.That(turn.Offset,Is.EqualTo(.84375f).Within(.0001f));
            turn.Advance(.5f,true);
            Assert.That(turn.Offset,Is.EqualTo(.84375f).Within(.0001f));
            turn.Advance(.05f,false);
            Assert.That(turn.Offset,Is.EqualTo(.5f).Within(.0001f));
            turn.Begin();
            turn.Advance(-1,false);
            turn.Advance(float.NaN,false);
            Assert.That(turn.Offset,Is.EqualTo(1));
            turn.Advance(.2f,false);
            Assert.That(turn.Offset,Is.Zero);
            Assert.That(turn.Moving,Is.False);
        }

        // Distances in screen points. No scene or screenshot fixture is needed
        // to check the actual world-to-screen projection used by the shop.
        [TestCase(568,320,59,21,16,61,true)]
        [TestCase(568,320,59,0,15,61,true)]
        [TestCase(640,360,44,21,17,62,false)]
        [TestCase(852,393,59,21,21,63,false)]
        [TestCase(874,402,62,20,21,63,false)]
        [TestCase(1180,820,0,10,60,68,false)]
        public void KitchenFittingReservesTheWholeTouchBetweenOrderAndTrays(int width,int height,
            int inset,int bottom,int margin,int lane,bool stacked)
        {
            var safe=Rect.MinMaxRect(inset,bottom,width-inset,height);
            const int tap=56;
            var work=Rect.MinMaxRect(safe.xMin+margin,safe.yMin+tap+margin,
                safe.xMax-margin,safe.yMax-tap-margin);
            var order=new Vector2(stacked ? 2*lane : lane,lane);
            for (int n=0;n<=2;n++)
            {
                var (home,pitch,field)=BakehouseView.FrameWorktop(safe,work,tap,order,n*ShopFloor.WingWidth);
                Assert.That(pitch,Is.InRange(36f,BakehouseView.Pitch));
                var view=Quaternion.Inverse(Quaternion.Euler(pitch,180,0));
                Vector2 Project(Vector3 point) => safe.center+(Vector2)(view*(point-home))*(safe.height/field);
                for (var place=WorkPlace.Flour;place<=WorkPlace.Display;place++)
                {
                    Vector2 point=Project(BakehouseView.Centre(place));
                    Assert.That(point.y,Is.InRange(work.yMin+tap/2,work.yMax-tap/2),place+" height after "+n);
                    if (place==WorkPlace.Oven)
                        Assert.That(point.x,Is.LessThanOrEqualTo(work.xMax-order.x-tap/2+.01f),"Oven behind order "+n);
                    if (place==WorkPlace.Display)
                        Assert.That(point.y,Is.LessThanOrEqualTo(work.yMax-order.y-tap/2),"Tray behind order "+n);
                }
            }
        }

        [Test]
        public void EveryPaperTemplateHasAnAuthoredSliceAndItsOwnRole()
        {
            var style=WorkshopArt.Load().theme;
            foreach (PaperRole role in Enum.GetValues(typeof(PaperRole)))
            {
                var paper=style.For(role);
                Assert.That(paper.GetComponent<PaperSurface>().role, Is.EqualTo(role));
                Assert.That(paper.GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced));
                Assert.That(paper.GetComponent<Image>().hasBorder, Is.True, role.ToString());
                var skin=paper.GetComponent<PaperSurface>();
                Assert.That((int)skin.fill,Is.InRange(0,style.Colours-1));
                Assert.That((int)skin.edge,Is.InRange(0,style.Colours-1));
            }
        }
    }
}
