using System;

namespace CheeseCat
{
    // Issue #4 (QA v2) §2. Grades depend only on the accumulated bake when the tray leaves the oven.
    public enum BakeGrade { Raw, Under, Perfect, Over, Burnt }

    public static class Grading
    {
        // Thousandths of the recipe's ideal time T. Perfect includes both ends, burnt starts at 1.15T.
        public const int UnderStart = 700, PerfectStart = 950, PerfectEnd = 1050, BurnStart = 1150;

        public static BakeGrade Of(int elapsedMs, int idealSeconds)
        {
            if (idealSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(idealSeconds));
            long ms = elapsedMs, t = idealSeconds;
            if (ms < UnderStart * t) return BakeGrade.Raw;
            if (ms < PerfectStart * t) return BakeGrade.Under;
            if (ms <= PerfectEnd * t) return BakeGrade.Perfect;
            if (ms < BurnStart * t) return BakeGrade.Over;
            return BakeGrade.Burnt;
        }

        // Price multiplier in percent: ×0.4, ×1.0, ×1.5, ×1.0 and 0 (discarded).
        public static int Percent(BakeGrade grade)
        {
            switch (grade)
            {
                case BakeGrade.Raw: return 40;
                case BakeGrade.Under:
                case BakeGrade.Over: return 100;
                case BakeGrade.Perfect: return 150;
                case BakeGrade.Burnt: return 0;
                default: throw new ArgumentOutOfRangeException(nameof(grade));
            }
        }

        public static bool Tipped(BakeGrade grade) => grade == BakeGrade.Perfect;

        // Words shown to the player. The rules and docs keep the short names 날빵 and 탐.
        public static string Label(BakeGrade grade)
        {
            switch (grade)
            {
                case BakeGrade.Raw: return "덜 익음";
                case BakeGrade.Under:
                case BakeGrade.Over: return "보통";
                case BakeGrade.Perfect: return "완벽";
                case BakeGrade.Burnt: return "타 버림";
                default: throw new ArgumentOutOfRangeException(nameof(grade));
            }
        }
    }

    // One settlement card. A round card and the day card use the same counters.
    [Serializable]
    public sealed class Tally
    {
        public int served, orders, perfect, normal, raw, burnt, bestCombo, tips, gold, score, reputation, left;

        public bool Valid => served >= 0 && orders >= 0 && perfect >= 0 && normal >= 0 && raw >= 0 && burnt >= 0 &&
            bestCombo >= 0 && tips >= 0 && gold >= tips && score >= 0 && reputation <= 0 && left >= 0 &&
            -reputation == left && perfect + normal + raw == orders && served >= orders && served <= 3 * orders;

        public bool Within(Tally day) => served <= day.served && orders <= day.orders && perfect <= day.perfect &&
            normal <= day.normal && raw <= day.raw && burnt <= day.burnt && bestCombo <= day.bestCombo &&
            tips <= day.tips && gold <= day.gold && score <= day.score && left <= day.left;

        public Tally Copy() => (Tally)MemberwiseClone();
    }

    [Serializable]
    public sealed class Guest
    {
        public int bread, count, patience, look;
        public bool taken;
    }
}
