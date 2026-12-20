using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // Design queue Q2 (docs/design-direction.md 2-1): the baker's little distractions during service.
    // Doze: dozes off while the shop stands empty. Flour: flour on the face after kneading. Panic: a
    // burnt tray. The player may tap to help (Stretch, FlourShake, Calm); nobody has to.
    //
    // The mood only watches the day. It keeps its own dice and never touches OvenDay, so orders,
    // grades, gold and the settlement are the same with or without it (2-1 check 1).
    // Values the design does not give are marked as assumptions; docs/baker-mood.md lists them.
    public enum Mood { None, Doze, Flour, Panic }

    public enum Reaction { None, Stretch, FlourShake, Calm }

    [Serializable]
    public sealed class MoodSave
    {
        public int version = BakerMood.SaveVersion;
        public int day = 1, round = 1;
        public Mood mood;
        public Service last = Service.Idle;
        public int dice = 1, dozes, idle;
        public bool rolled;
    }

    public sealed class BakerMood
    {
        public const int SaveVersion = 1;

        // Given by 2-1.
        public const int DozeFromDay = 2;
        public const int DozeIdleMs = 6000;
        public const int DozesPerRound = 1;
        public const int FlourPercent = 15;

        // Assumption: 2-1 says only "a low chance". One roll each time the shop has stood empty for
        // DozeIdleMs, until the round's doze is used.
        public const int DozePercent = 25;

        public int Day { get; private set; } = 1;
        public int Round { get; private set; } = 1;
        public Mood Current { get; private set; }
        public int Dozes => dozes;
        public int IdleMs => idle;

        uint dice;
        int dozes, idle;
        bool rolled;
        Service last = Service.Idle;

        public BakerMood() => Begin(1, 1);

        // Call once per screen tick, after the day has moved on and its cues were drained.
        // ms: time that passed in this tick. walking: the baker is walking on screen right now.
        // Returns the mood that started in this tick, or None.
        public Mood Observe(int day, int round, Service phase, int ms, bool walking, IReadOnlyList<Cue> cues)
        {
            if (day != Day || round != Round) Begin(day, round);
            bool burnt = false;
            if (cues != null)
                foreach (var cue in cues)
                    burnt |= cue == Cue.Burnt;
            if (phase == Service.Recess || phase == Service.Closed)
            {
                // Assumption: a mood ends with the round, helped or not. A tray that burnt as the round
                // closed still reports its Panic once (2-1: "always"), but nothing stays to help with.
                Current = Mood.None;
                idle = 0;
                rolled = false;
                last = phase;
                return burnt ? Mood.Panic : Mood.None;
            }

            var before = Current;
            // Kneading always ends in Dough, so a first Dough means a knead just finished, even when one
            // long tick covered the whole knead. (Baking straight after Kneading: the dough already went
            // in during the same tick.)
            bool kneaded = (phase == Service.Dough && last != Service.Dough) ||
                (phase == Service.Baking && last == Service.Kneading);
            // 2-1: flour on the face after kneading, 15%. The roll is made even while another mood is
            // showing, so the dice move the same way.
            bool flour = kneaded && Roll() % 100 < FlourPercent;
            if (burnt)
            {
                // 2-1: a burnt tray always sets off Panic. It takes over any other mood (assumption).
                Current = Mood.Panic;
            }
            else if (flour && Current == Mood.None) Current = Mood.Flour;

            // A doze ends by itself when work arrives, so it never holds up an order (2-1 check 1).
            if (Current == Mood.Doze && phase != Service.Idle) Current = Mood.None;

            if (phase == Service.Idle && !walking)
            {
                idle = (int)Math.Min(int.MaxValue / 2, (long)idle + Math.Max(0, ms));
            }
            else
            {
                idle = 0;
                rolled = false;
            }

            if (idle >= DozeIdleMs && !rolled && Current == Mood.None && Day >= DozeFromDay && dozes < DozesPerRound)
            {
                rolled = true;
                if (Roll() % 100 < DozePercent)
                {
                    Current = Mood.Doze;
                    dozes++;
                }
            }
            last = phase;
            return burnt || (Current != before && Current != Mood.None) ? Current : Mood.None;
        }

        // The player's tap on the baker. Returns the reaction to play, or None when there is nothing
        // to help with.
        public Reaction Help()
        {
            var reaction = Current == Mood.Doze ? Reaction.Stretch : Current == Mood.Flour ? Reaction.FlourShake :
                Current == Mood.Panic ? Reaction.Calm : Reaction.None;
            Current = Mood.None;
            return reaction;
        }

        void Begin(int day, int round)
        {
            Day = day;
            Round = round;
            Current = Mood.None;
            dozes = idle = 0;
            rolled = false;
            last = Service.Idle;
            // Its own dice, seeded like the day's (2-1 check 4) but with other primes, so the same
            // day and round always give the same distractions and the day's own dice are untouched.
            dice = unchecked((uint)(day * 15485863 + round * 32452843)) | 1u;
        }

        uint Roll()
        {
            dice ^= dice << 13;
            dice ^= dice >> 17;
            dice ^= dice << 5;
            return dice;
        }

        public MoodSave Snapshot() => new MoodSave
        {
            day = Day, round = Round, mood = Current, last = last, dice = unchecked((int)dice), dozes = dozes,
            idle = idle, rolled = rolled
        };

        // A save that cannot be read gives a calm baker: the mood changes nothing that matters.
        public static BakerMood Restore(MoodSave saved)
        {
            var m = new BakerMood();
            if (saved == null || saved.version != SaveVersion || !Valid(saved)) return m;
            m.Day = saved.day;
            m.Round = saved.round;
            m.Current = saved.mood;
            m.last = saved.last;
            m.dice = unchecked((uint)saved.dice);
            m.dozes = saved.dozes;
            m.idle = saved.idle;
            m.rolled = saved.rolled;
            return m;
        }

        static bool Valid(MoodSave s)
        {
            if (s.day < 1 || s.day > 9999 || s.round < 1 || s.round > OvenDay.Rounds ||
                !Enum.IsDefined(typeof(Mood), s.mood) || !Enum.IsDefined(typeof(Service), s.last) || s.dice == 0 ||
                s.dozes < 0 || s.dozes > DozesPerRound || s.idle < 0)
                return false;
            bool settling = s.last == Service.Recess || s.last == Service.Closed;
            // A mood ends with the round; idle time is only counted in an empty shop, and a roll only
            // happens after DozeIdleMs of it.
            if (settling && s.mood != Mood.None) return false;
            if (s.idle > 0 && s.last != Service.Idle) return false;
            if (s.rolled && s.idle < DozeIdleMs) return false;
            if (s.mood == Mood.Doze && (s.dozes < 1 || s.day < DozeFromDay || s.last != Service.Idle)) return false;
            return true;
        }
    }
}
