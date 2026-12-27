using System;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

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
        public void EveryPaperTemplateHasAnAuthoredSliceAndItsOwnRole()
        {
            var style=WorkshopArt.Load().theme;
            foreach (PaperRole role in Enum.GetValues(typeof(PaperRole)))
            {
                var paper=style.For(role);
                Assert.That(paper.GetComponent<PaperSurface>().role, Is.EqualTo(role));
                Assert.That(paper.GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced));
                Assert.That(paper.GetComponent<Image>().hasBorder, Is.True, role.ToString());
            }
        }
    }
}
