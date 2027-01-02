using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CheeseCat.Tests
{
    public sealed class VillageMusicTests
    {
        [Test]
        public void TheApprovedLoopIsAStereoMusicClipSeparateFromTheKitchenCues()
        {
            var art=WorkshopArt.Load();
            var song=art.villageMusic;
            Assert.That(song,Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(song),Is.EqualTo("Assets/Audio/Village/AcousticWalk.ogg"));
            Assert.That(song.channels,Is.EqualTo(2));
            Assert.That(song.frequency,Is.EqualTo(44100));
            Assert.That(song.length,Is.EqualTo(115.7647f).Within(.06f));
            Assert.That(song.loadType,Is.EqualTo(AudioClipLoadType.CompressedInMemory));
            Assert.That(art.sounds.Length,Is.EqualTo(System.Enum.GetValues(typeof(Foley)).Length));
            Assert.That(art.sounds.All(clip=>clip && clip!=song && clip.channels==1),Is.True);
        }
    }
}
