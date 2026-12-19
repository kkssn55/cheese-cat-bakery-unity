using System;
using System.Text;

namespace CheeseCat
{
    // Issue #4 §5 / issue #14: the first three minutes. Persisted as integers; append, never renumber.
    public enum Lesson { Profile, Order, Oven, Take, Serve, Payday, Pot, Decor, Share, Done }

    // Order matches the coat portraits in Assets/Art/Interface/coats.
    public enum Coat { Cheese, Calico, Choco, Grey, Milk }

    [Serializable]
    public sealed class LessonSave
    {
        public int version = Onboarding.SaveVersion;
        public Lesson step;
        public string name = Onboarding.DefaultName;
        public Coat coat;
        public bool gift, pot, decor, shared, skipped;
    }

    // Guides a new guest through one order, the first settlement, a flower pot, the decoration reward and
    // an optional card. It never changes the day's rules: the first round still has exactly one guest and
    // starts only when the player opens the shop. The one exception is the first take, whose perfect
    // window is widened by AssistMs on both sides. Every step can be skipped.
    public sealed class Onboarding
    {
        public const int SaveVersion = 1;
        public const int AssistMs = 800;
        // Not in the issue: a 40-gold opening gift makes the 40-gold pot affordable after a 17-gold first
        // round. Same value as the paper study's first goal reward (BakeryLoop.IncomeReward).
        public const int OpeningGift = 40, PotCost = 40, DecorReward = 30;
        public const int MaxName = 8;
        public const string DefaultName = "치즈";

        public Lesson Step { get; private set; }
        public string Name { get; private set; } = DefaultName;
        public Coat Coat { get; private set; }
        public bool Gift { get; private set; }
        public bool Pot { get; private set; }
        public bool Decor { get; private set; }
        public bool Shared { get; private set; }
        public bool Skipped { get; private set; }
        public bool Active => Step != Lesson.Done;

        // Returning players and unreadable lesson saves never replay lessons or rewards.
        public static Onboarding Finished() => new Onboarding { Step = Lesson.Done };

        // Letters, digits, spaces and a few marks. Control characters, symbols and surrogate pairs
        // (emoji) are dropped, so a name can only use glyphs the shop font draws.
        public static string Clean(string raw)
        {
            if (raw == null) return DefaultName;
            var b = new StringBuilder();
            foreach (char c in raw)
            {
                if (b.Length >= MaxName) break;
                if (char.IsWhiteSpace(c))
                {
                    if (b.Length > 0 && b[b.Length - 1] != ' ') b.Append(' ');
                }
                else if (!char.IsSurrogate(c) && (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.'))
                    b.Append(c);
            }
            var name = b.ToString().Trim();
            return name.Length == 0 ? DefaultName : name;
        }

        public bool Begin(string name, Coat coat)
        {
            if (Step != Lesson.Profile) return false;
            Name = Clean(name);
            Coat = Enum.IsDefined(typeof(Coat), coat) ? coat : Coat.Cheese;
            Step = Lesson.Order;
            return true;
        }

        public void Skip()
        {
            if (Step == Lesson.Done) return;
            Skipped = true;
            Step = Lesson.Done;
        }

        static bool Opening(OvenDay day) => day.Day == 1 && day.Round == 1;

        // Only the first tray of the first round, until it leaves the oven (taken or burnt).
        public int Assist(OvenDay day) =>
            Step >= Lesson.Order && Step <= Lesson.Take && Opening(day) &&
            day.DayTally.orders == 0 && day.DayTally.burnt == 0 ? AssistMs : 0;

        static Lesson For(Service phase)
        {
            switch (phase)
            {
                case Service.Kneading:
                case Service.Dough: return Lesson.Oven;
                case Service.Baking: return Lesson.Take;
                case Service.Bread:
                case Service.Serving:
                case Service.Thanks: return Lesson.Serve;
                default: return Lesson.Order;
            }
        }

        // Follows the day after every frame. Returns true when the lesson changed.
        public bool Follow(OvenDay day)
        {
            var before = Step;
            // The first order is over once it was served, or when the first round ended without it.
            if (Step >= Lesson.Order && Step <= Lesson.Serve)
                Step = !Opening(day) || day.Settling || day.DayTally.orders > 0 ? Lesson.Payday : For(day.Phase);
            return Step != before;
        }

        // The settlement card's button. During the first settlement it opens the lesson cards (opening
        // gift, pot, decoration, card) instead of the next round. Returns true when it did.
        public bool Collect(OvenDay day)
        {
            if (Step != Lesson.Payday || !day.Settling) return false;
            // The settlement has already paid the round's gold. The opening gift is paid once.
            if (!Gift) Gift = day.Earn(OpeningGift);
            Step = Lesson.Pot;
            return true;
        }

        // While true the next round waits: the first settlement card, then the lesson cards (or Skip).
        public bool Holding(OvenDay day) => day.Settling && Step >= Lesson.Payday && Step <= Lesson.Share;

        // A lesson card is shown in place of the settlement card.
        public bool Carding(OvenDay day) => day.Settling && Step >= Lesson.Pot && Step <= Lesson.Share;

        public bool CanPlacePot(OvenDay day) => Step == Lesson.Pot && day.Settling && day.Gold >= PotCost;

        public bool PlacePot(OvenDay day)
        {
            if (!CanPlacePot(day) || !day.Spend(PotCost)) return false;
            Pot = true;
            Step = Lesson.Decor;
            return true;
        }

        public bool ClaimDecor(OvenDay day)
        {
            if (Step != Lesson.Decor || !Pot || !day.Settling || !day.Earn(DecorReward)) return false;
            Decor = true;
            Step = Lesson.Share;
            return true;
        }

        public bool Share(bool accepted)
        {
            if (Step != Lesson.Share) return false;
            Shared = accepted;
            Step = Lesson.Done;
            return true;
        }

        public LessonSave Snapshot() => new LessonSave
        {
            step = Step, name = Name, coat = Coat, gift = Gift, pot = Pot, decor = Decor, shared = Shared, skipped = Skipped
        };

        // Null when the save is not a coherent lesson state.
        public static Onboarding Restore(LessonSave s)
        {
            if (s == null || s.version != SaveVersion || !Enum.IsDefined(typeof(Lesson), s.step) ||
                !Enum.IsDefined(typeof(Coat), s.coat) || s.name == null || Clean(s.name) != s.name)
                return null;
            // Rewards come in order, and only from the steps that grant them.
            if (s.decor && !s.pot || s.shared && !s.decor || s.skipped && s.step != Lesson.Done) return null;
            if (s.gift && s.step < Lesson.Pot || s.pot && s.step <= Lesson.Pot || s.decor && s.step <= Lesson.Decor ||
                s.shared && s.step != Lesson.Done) return null;
            if (!s.skipped && (!s.pot && s.step > Lesson.Pot || !s.decor && s.step > Lesson.Decor)) return null;
            return new Onboarding
            {
                Step = s.step, Name = s.name, Coat = s.coat, Gift = s.gift, Pot = s.pot, Decor = s.decor,
                Shared = s.shared, Skipped = s.skipped
            };
        }
    }
}
