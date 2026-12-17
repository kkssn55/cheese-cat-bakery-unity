using System;

namespace CheeseCat
{
    // Only primitive values and value types. JsonUtility stores this snapshot as one record.
    [Serializable]
    public sealed class BakerySave
    {
        public int version = 1;
        public long lastMs, gold, ticks;
        public int tickMs, unlocked = 1, found;
        public double fraction, clean = 100;
        public bool incomeClaimed, plant, plantClaimed, counterUp;
        public Mix mix;
        public Bread batch;
        public long readyMs;
        public bool first;
        public int bestScore;
        public BakerySave Copy() => (BakerySave)MemberwiseClone();
    }

    public readonly struct AwayReceipt
    {
        public readonly int Seconds, Coins;
        public readonly double AverageClean;
        public bool Visible => Seconds >= 1800 && Coins > 0;

        public AwayReceipt(int seconds, int coins, double averageClean)
        {
            Seconds = seconds;
            Coins = coins;
            AverageClean = averageClean;
        }
    }

    public enum VisitStep { Ingredients, Bake, Baking, Serve, Till, Income, PlacePlant, PlantReward, Invest, FreePlay }

    public sealed class BakeryLoop
    {
        public const int TickMs = 8000, AwayLimitSeconds = 8 * 3600;
        public const int FirstGoal = 3, IncomeReward = 40, PlantCost = 40, PlantReward = 30, CounterCost = 30;
        const double DecayPerSecond = 100.0 / (3 * 3600);
        readonly BakerySave state;
        public BakerySave Snapshot() => state.Copy();
        public long Gold => state.gold;
        public long Ticks => state.ticks;
        public int NextTickSeconds => (TickMs - state.tickMs + 999) / 1000;
        public bool IncomeClaimed => state.incomeClaimed;
        public bool Plant => state.plant;
        public bool PlantClaimed => state.plantClaimed;
        public bool CounterUp => state.counterUp;
        public int BestScore => state.bestScore;
        public Mix Ingredients => state.mix;
        public Recipe Batch => Recipe.Get(state.batch);
        public Recipe Candidate => Recipe.Match(state.mix);
        public bool Ready => Batch != null && state.readyMs <= state.lastMs;
        public bool First => Ready && state.first;
        public int BakeSeconds => Batch == null || Ready ? 0 : (int)((state.readyMs - state.lastMs + 999) / 1000);
        public AwayReceipt Away { get; private set; }

        // A first discovery is recorded when the oven finishes, before the player hands it over.
        // The only way out of that ready batch is Serve(). This also works for existing v1 saves.
        public bool ServedCheese => Discovered(Bread.Cheese) && !(state.batch == Bread.Cheese && First);
        public float BakeProgress => Batch == null ? 0f : Ready ? 1f :
            1f - (state.readyMs - state.lastMs) / (Batch.Seconds * 1000f);

        // Guidance never blocks free mixing, claims, or an investment made in another order.
        public VisitStep NextStep
        {
            get
            {
                if (!ServedCheese)
                {
                    if (Batch != null) return Ready ? VisitStep.Serve : VisitStep.Baking;
                    return Candidate != null && Available(Candidate.Id) ? VisitStep.Bake : VisitStep.Ingredients;
                }
                if (!IncomeClaimed) return Ticks < FirstGoal ? VisitStep.Till : VisitStep.Income;
                if (!Plant) return VisitStep.PlacePlant;
                if (!PlantClaimed) return VisitStep.PlantReward;
                return CounterUp || state.unlocked != Bit(Bread.Cheese) ? VisitStep.FreePlay : VisitStep.Invest;
            }
        }

        public BakeryLoop(long nowMs, BakerySave save = null)
        {
            if (nowMs < 0) throw new ArgumentOutOfRangeException(nameof(nowMs));
            if (save != null && save.version != 1) throw new NotSupportedException("Bakery save version");
            state = save?.Copy() ?? new BakerySave { lastMs = nowMs };
            Normalize();
            Resume(nowMs);
        }

        static int Bit(Bread id) => 1 << ((int)id - 1);
        public bool Available(Bread id)
        {
            Recipe r = Recipe.Get(id);
            return r != null && (state.unlocked & Bit(r.Menu)) != 0;
        }

        public bool Discovered(Bread id) => Available(id) && (state.found & Bit(id)) != 0;

        void Normalize()
        {
            state.gold = Math.Max(0, state.gold);
            state.ticks = Math.Max(0, state.ticks);
            state.bestScore = Math.Max(0, state.bestScore);
            state.tickMs = state.tickMs >= 0 && state.tickMs < TickMs ? state.tickMs : 0;
            if (!(state.clean >= 0 && state.clean <= 100)) state.clean = 100;
            if (!(state.fraction >= 0 && state.fraction < 1)) state.fraction = 0;
            state.unlocked = (state.unlocked & 63) | Bit(Bread.Cheese);
            state.found &= (1 << Recipe.All.Count) - 1;
            foreach (var r in Recipe.All)
                if (!Available(r.Id)) state.found &= ~Bit(r.Id);
            if (!state.mix.Valid) state.mix = default;
            if (state.plantClaimed) state.plant = true;
            if (state.plant) state.incomeClaimed = true;
            if (Available(state.batch) && state.readyMs > 0)
            {
                state.mix = Batch.Ingredients;
                state.readyMs = Math.Min(state.readyMs, state.lastMs + Batch.Seconds * 1000L);
                if (state.readyMs > state.lastMs) state.first = false;
            }
            else
            {
                state.batch = Bread.None;
                state.readyMs = 0;
                state.first = false;
            }
        }

        // Clock regressions never open a second settlement interval.
        public void Resume(long nowMs)
        {
            Away = default;
            if (state.lastMs < 0) state.lastMs = nowMs;
            if (nowMs > state.lastMs)
            {
                int sec = (int)Math.Min(AwayLimitSeconds, (nowMs - state.lastMs) / 1000L);
                if (sec >= TickMs / 1000)
                {
                    double t = Math.Min(sec, state.clean / DecayPerSecond);
                    double average = (state.clean * t - DecayPerSecond * t * t / 2) / sec;
                    int coins = (int)Math.Floor((sec * 1000 / TickMs) * Rate(average));
                    state.clean = Math.Max(0, state.clean - DecayPerSecond * sec);
                    state.gold = Add(state.gold, coins);
                    Away = new AwayReceipt(sec, coins, average);
                }
                // Away income has its own accounting and never advances the live three-tick goal.
                state.lastMs = nowMs;
            }
            FinishBake();
        }

        static long Add(long total, int value) => total > long.MaxValue - value ? long.MaxValue : total + value;

        double Rate(double cleanliness)
        {
            int extraMenus = 0;
            foreach (var r in Recipe.All)
                if (r.Id != Bread.Cheese && !r.Hidden && Available(r.Id)) extraMenus++;
            return (state.counterUp ? 1.12 : 1) * (1 + .15 * extraMenus) * (state.plant ? 1.05 : 1)
                   * (.75 + .25 * Math.Min(90, cleanliness) / 90);
        }

        // Returns true at a checkpoint, so the view need not write PlayerPrefs every frame.
        public bool Advance(long nowMs)
        {
            if (nowMs <= state.lastMs) return false;
            long elapsed = nowMs - state.lastMs;
            if (elapsed > AwayLimitSeconds * 1000L)
            {
                Resume(nowMs);
                return true;
            }
            bool changed = false;
            while (elapsed > 0)
            {
                int step = (int)Math.Min(elapsed, TickMs - state.tickMs);
                state.clean = Math.Max(0, state.clean - DecayPerSecond * step / 1000);
                elapsed -= step;
                state.tickMs += step;
                if (state.tickMs != TickMs) continue;
                state.tickMs = 0;
                state.ticks = Add(state.ticks, 1);
                state.fraction += Rate(state.clean);
                int pay = (int)Math.Floor(state.fraction);
                state.fraction -= pay;
                state.gold = Add(state.gold, pay);
                changed = true;
            }
            state.lastMs = nowMs;
            return FinishBake() || changed;
        }

        public bool Change(Ingredient ingredient, int amount) =>
            Batch == null && state.mix.Change(ingredient, amount);

        public bool Fill(Bread id)
        {
            if (Batch != null || !Available(id)) return false;
            Recipe r = Recipe.Get(id);
            if (r.Hidden && !Discovered(id)) return false;
            state.mix = r.Ingredients;
            return true;
        }

        public bool Clear()
        {
            if (Batch != null) return false;
            state.mix = default;
            return true;
        }

        public bool Bake()
        {
            Recipe r = Candidate;
            if (Batch != null || r == null || !Available(r.Id)) return false;
            state.batch = r.Id;
            state.readyMs = state.lastMs + r.Seconds * 1000L;
            state.first = false;
            return true;
        }

        bool FinishBake()
        {
            if (!Ready || Discovered(state.batch)) return false;
            state.found |= Bit(state.batch);
            state.first = true;
            return true;
        }

        public bool Serve()
        {
            if (!Ready) return false;
            state.batch = Bread.None;
            state.readyMs = 0;
            state.first = false;
            state.mix = default;
            // The tasting price is informational. The live till is the only recurring income.
            return true;
        }

        public bool ClaimIncome()
        {
            if (IncomeClaimed || Ticks < FirstGoal) return false;
            state.incomeClaimed = true;
            state.gold = Add(Gold, IncomeReward);
            return true;
        }

        public bool BuyPlant()
        {
            if (!IncomeClaimed || Plant || Gold < PlantCost) return false;
            state.gold -= PlantCost;
            state.plant = true;
            return true;
        }

        public bool ClaimPlant()
        {
            if (!Plant || PlantClaimed) return false;
            state.plantClaimed = true;
            state.gold = Add(Gold, PlantReward);
            return true;
        }

        public bool UpgradeCounter()
        {
            if (!PlantClaimed || CounterUp || Gold < CounterCost) return false;
            state.gold -= CounterCost;
            state.counterUp = true;
            return true;
        }

        public bool Unlock(Bread id)
        {
            Recipe r = Recipe.Get(id);
            if (!PlantClaimed || r == null || r.Hidden || Available(id) || Gold < r.UnlockCost) return false;
            state.gold -= r.UnlockCost;
            state.unlocked |= Bit(id);
            return true;
        }

        public void Record(OrderShift shift)
        {
            if (shift != null && shift.Ended) state.bestScore = Math.Max(state.bestScore, shift.Score);
        }
    }
}
