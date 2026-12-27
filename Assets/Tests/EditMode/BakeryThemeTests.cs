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
            Assert.That(style.fibre, Is.EqualTo(library.stationery));
            Assert.That(style.print && style.capsule && style.calendar && style.letter && style.padlock && style.gift, Is.True);
            Assert.That(ShaderUtil.ShaderHasError(style.print), Is.False);
            Assert.That(style.reference, Is.EqualTo(new Vector2(1920,1080)));
            Assert.That(style.match, Is.EqualTo(.5f));
            Assert.That(new[] { style.panelRadius,style.cardRadius,style.buttonRadius }, Is.EqualTo(new[] {24,20,16}));
            Assert.That(new[] { style.heading,style.title,style.body,style.button,style.caption,style.minimum },
                Is.EqualTo(new[] {40,32,24,26,20,18}));
            Assert.That(style.touch, Is.EqualTo(56));
            Assert.That(style.inset, Is.EqualTo(48));
            Assert.That(style.pressScale, Is.EqualTo(.96f));
            Assert.That(style.minContrast, Is.EqualTo(4.5f));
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
                var tap=new PointerEventData(EventSystem.current);
                dialogue.OnPointerClick(tap);
                Assert.That(caption.text,Is.EqualTo(message));
                Assert.That(turns,Is.Zero);
                dialogue.OnPointerClick(tap);
                Assert.That(turns,Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(label); }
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
