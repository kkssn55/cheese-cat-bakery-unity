using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class VillageMusicCoreTests
    {
        static void Second(VillageMix mix,bool street=true,bool enabled=true)
        {
            for(int i=0;i<60;i++) mix.Advance(street,enabled,1f/60);
        }

        [Test]
        public void NewShopIsSilentAtHomeAndTheDefaultBackingIsBelowEffects()
        {
            var mix=new VillageMix();
            Second(mix,false);
            Assert.That(mix.NeedsVoice,Is.False);
            Assert.That(mix.Percent,Is.EqualTo(30));
            Second(mix);
            Assert.That(mix.Gain,Is.EqualTo(.09f).Within(.00001f));
            Assert.That(mix.Gain,Is.LessThan(Feedback.Of(Cue.Sale).Volume));
        }

        [Test]
        public void PanningAndMapChangesKeepTheSameEnvelope()
        {
            var mix=new VillageMix();
            Second(mix);
            float full=mix.Gain;
            for (int i=0;i<300;i++)
            {
                mix.Advance(true,true,i%3==0 ? 0 : 1f/24);
                Assert.That(mix.Gain,Is.EqualTo(full));
                Assert.That(mix.NeedsVoice,Is.True);
            }
        }

        [Test]
        public void ReversingTheExitKeepsTheCurrentLevelThenParksWhenGone()
        {
            var mix=new VillageMix(100);
            Second(mix);
            mix.Advance(false,true,.08f);
            float part=mix.Gain;
            Assert.That(part,Is.InRange(.01f,.999f));
            mix.Advance(true,true,0);
            Assert.That(mix.Gain,Is.EqualTo(part));
            Second(mix);
            Assert.That(mix.Gain,Is.EqualTo(1));
            Second(mix,false);
            Assert.That(mix.NeedsVoice,Is.False);
            Assert.That(mix.Gain,Is.Zero);
        }

        [Test]
        public void MuteAndMasterDoNotDiscardTheSelectedVolume()
        {
            var mix=new VillageMix();
            mix.Louder();
            Second(mix);
            mix.ToggleMute();
            mix.Advance(true,true,.035f);
            Assert.That(mix.Gain,Is.InRange(.001f,.159f));
            Second(mix);
            Assert.That(mix.NeedsVoice,Is.False);
            var restored=new VillageMix(mix.Percent,mix.Muted);
            Second(restored);
            Assert.That(restored.Percent,Is.EqualTo(40));
            Assert.That(restored.Gain,Is.Zero);
            restored.ToggleMute();
            Second(restored,true,false);
            Assert.That(restored.Gain,Is.Zero);
            Second(restored);
            Assert.That(restored.Gain,Is.EqualTo(.16f).Within(.00001f));
            Assert.That(VillageMix.VolumeKey,Is.Not.EqualTo(FeedbackSettings.SoundKey));
            Assert.That(VillageMix.MuteKey,Is.Not.EqualTo(FeedbackSettings.SoundKey));
        }

        [Test]
        public void ZeroIsSilentAndAdjustingTheDialCannotOverrideMute()
        {
            var mix=new VillageMix();
            for (int i=0;i<15;i++) mix.Quieter();
            Second(mix);
            Assert.That(mix.Percent,Is.Zero);
            Assert.That(mix.NeedsVoice,Is.False);
            mix.ToggleMute();
            for (int i=0;i<17;i++) mix.Louder();
            Second(mix);
            Assert.That(mix.Percent,Is.EqualTo(100));
            Assert.That(mix.Gain,Is.Zero);
            mix.ToggleMute();
            Second(mix);
            Assert.That(mix.Gain,Is.EqualTo(1));
        }

        [Test]
        public void BackgroundingAndLargeOrInvalidClockStepsCannotJumpToFullVolume()
        {
            var mix=new VillageMix(100);
            Second(mix);
            mix.Suspend();
            Assert.That(mix.NeedsVoice,Is.False);
            foreach (float dt in new[] { -2f,0,float.NaN,float.PositiveInfinity })
            {
                mix.Advance(true,true,dt);
                Assert.That(mix.Gain,Is.Zero);
            }
            mix.Advance(true,true,600);
            Assert.That(mix.Gain,Is.InRange(.001f,.1f));
            mix.Suspend();
            Second(mix,false);
            Assert.That(mix.NeedsVoice,Is.False);
        }

        [TestCase(-1)]
        [TestCase(91)]
        [TestCase(int.MaxValue)]
        public void InvalidPreferenceUsesTheQuietDefault(int saved)
        {
            var mix=new VillageMix(saved,true);
            Assert.That(mix.Percent,Is.EqualTo(VillageMix.DefaultPercent));
            Assert.That(mix.Muted,Is.True);
        }
    }
}
