using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // Design queue Q1 (docs/design-direction.md 1-1): one cue per game event, raised in the
    // same call that changes the state, so the screen can answer within the same frame.
    public enum Cue { TakePerfect, TakeGood, TakeRaw, Burnt, Sale, RoundEnd, DayEnd }

    public enum Pulse { None, Light, Double }

    public readonly struct CueStyle
    {
        // Placeholder pitch for the synthesised bell until the recorded SFX in 8-1 exist.
        public readonly string Sound;
        public readonly float Pitch, Volume;
        public readonly Pulse Haptic;

        public CueStyle(string sound, float pitch, float volume, Pulse haptic)
        {
            Sound = sound;
            Pitch = pitch;
            Volume = volume;
            Haptic = haptic;
        }
    }

    public interface IFeedbackOutput
    {
        void Sound(CueStyle style);
        void Haptic(Pulse pulse);
    }

    public static class Feedback
    {
        // Sound IDs follow the list in docs/design-direction.md 8-1.
        public static CueStyle Of(Cue cue)
        {
            switch (cue)
            {
                case Cue.TakePerfect: return new CueStyle("sfx_bread_crisp_perfect", 1.9f, .34f, Pulse.Double);
                case Cue.TakeGood: return new CueStyle("sfx_bread_crisp", 1.6f, .3f, Pulse.Light);
                case Cue.TakeRaw: return new CueStyle("sfx_bread_crisp", 1.3f, .26f, Pulse.Light);
                case Cue.Burnt: return new CueStyle("sfx_bread_burnt_thud", .62f, .3f, Pulse.None);
                case Cue.Sale: return new CueStyle("sfx_coin", 2f, .28f, Pulse.None);
                case Cue.RoundEnd: return new CueStyle("sfx_round_end", 1.26f, .3f, Pulse.Light);
                case Cue.DayEnd: return new CueStyle("sfx_round_end", 1.12f, .32f, Pulse.Double);
                default: throw new ArgumentOutOfRangeException(nameof(cue));
            }
        }

        public static Cue Take(BakeGrade grade) =>
            grade == BakeGrade.Perfect ? Cue.TakePerfect : grade == BakeGrade.Raw ? Cue.TakeRaw :
            grade == BakeGrade.Burnt ? Cue.Burnt : Cue.TakeGood;
    }

    // Player settings for the two feedback channels. Both default to on and are kept beside the
    // shop save (PlayerPrefs ints, 1 = on), so clearing the day does not reset them.
    public static class FeedbackSettings
    {
        public const string SoundKey = "cheesecat.atelier.v1.audio";
        public const string HapticsKey = "cheesecat.atelier.v1.haptics";

        public static bool Read(int stored) => stored == 1;
        public static int Store(bool on) => on ? 1 : 0;

        // Each toggle names its current state, like the sound button (docs/bakery-loop.md).
        public static string SoundLabel(bool on) => on ? "소리 켜짐" : "소리 꺼짐";
        public static string HapticsLabel(bool on) => on ? "진동 켜짐" : "진동 꺼짐";
    }

    // Plays queued cues through the player's sound and haptic settings.
    public sealed class FeedbackRouter
    {
        public bool Sound { get; set; } = true;
        public bool Haptics { get; set; } = true;

        public int Play(IReadOnlyList<Cue> cues, IFeedbackOutput output)
        {
            int played = 0;
            foreach (var cue in cues)
            {
                var style = Feedback.Of(cue);
                if (Sound)
                {
                    output.Sound(style);
                    played++;
                }
                if (Haptics && style.Haptic != Pulse.None) output.Haptic(style.Haptic);
            }
            return played;
        }
    }
}
