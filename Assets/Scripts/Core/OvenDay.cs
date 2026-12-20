using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // Persisted as integers. Append new states without renumbering. Baked is no longer entered:
    // the tray now stays in the oven until the baker takes it out (issue #4 §2).
    public enum Service { Order, Kneading, Dough, Baking, Baked, Bread, Serving, Thanks, Closed, Idle, Recess }

    [Serializable]
    public sealed class DaySave
    {
        public int version = OvenDay.SaveVersion;
        public int day = 1, round = 1;
        public int order = 1, hearts, best;
        public Service phase = Service.Idle;
        public int elapsed, nextFan, grade;
        public int clock, nextGuest = -1, dice = 1, arrivals, combo, gold;
        public Guest[] queue = new Guest[0];
        public Tally roundTally = new Tally(), dayTally = new Tally();
        public float x, z = 1.22f, yaw;
        // Appended for the shop investments (issue #14). A save written before them reads as 0:
        // nothing bought. Both have one bit per bread id: `learned` is everything bought, `fresh`
        // what was bought on the settlement card that is still open.
        public int learned, fresh;
    }

    // One business day: three 60-second rounds at a single oven (issue #4 §1–§4). Guests queue at
    // the counter, the baker takes one order at a time, and each round ends with a settlement card.
    // Gold reaches the wallet once, when a round is settled. Nothing here touches the paper study's save.
    public sealed class OvenDay
    {
        public const int SaveVersion = 2;
        public const int KneadMs = 2400, ServeMs = 1300, CheerMs = 1650, FanGapMs = 1100;
        // A burnt tray keeps showing red for this long before it is thrown away automatically.
        public const int DiscardMs = 3000;
        public const int RoundMs = 60000, Rounds = 3, MaxQueue = 3;
        public const int ArriveMinMs = 8000, ArriveMaxMs = 14000, PatienceMinMs = 30000, PatienceMaxMs = 40000;
        public const int MaxCount = 3, WalkMarginMs = 4000;
        // Tips are not quantified in the issue. Proposed: 20% of the order's base price, raised by
        // 10% for every 5 combo, up to +50%.
        public const int TipPercent = 20, ComboStep = 5, ComboTipPercent = 10, MaxComboTipPercent = 50;
        public const int ServePoints = 10, OrderPoints = 5;
        // Every bread bought raises what all breads sell for, tips included. The original web game and
        // the 2D study pay +15% income for each recipe learned (core/idle.js levelMult,
        // docs/counter-study.md); here the income is the round's sales. Without it the first purchase
        // loses money: the 30-gold melon bread takes orders away from the 120-gold cake.
        public const int MenuBonusPercent = 15;
        public const int MaxGold = 999999999;
        public const int MaxAssistMs = 1000;
        // The opening menu. Every shop sells these from the first day.
        static readonly Bread[] Menu = { Bread.Cheese, Bread.Croissant, Bread.Cake };
        // Visitor models. Independent of how many breads are sold.
        public const int Looks = 3;

        public static bool OnMenu(Bread bread) => Array.IndexOf(Menu, bread) >= 0;

        // Shop investments (issue #14): the recipes that are not on the opening menu, cheapest first.
        // Buying one on a settlement card puts it on the menu from the next round.
        public static readonly System.Collections.ObjectModel.ReadOnlyCollection<Recipe> Investments = Shelf();

        static System.Collections.ObjectModel.ReadOnlyCollection<Recipe> Shelf()
        {
            var shelf = new List<Recipe>();
            foreach (var r in Recipe.All)
                if (!r.Hidden && !OnMenu(r.Id) && r.UnlockCost > 0) shelf.Add(r);
            shelf.Sort((a, b) => a.UnlockCost.CompareTo(b.UnlockCost));
            return shelf.AsReadOnly();
        }

        // Every bread a guest can order: the opening menu, then the investments. The order bubble
        // shows the picture of each of them.
        public static readonly System.Collections.ObjectModel.ReadOnlyCollection<Recipe> Orderable = Counter();

        static System.Collections.ObjectModel.ReadOnlyCollection<Recipe> Counter()
        {
            var all = new List<Recipe>();
            foreach (var bread in Menu) all.Add(Recipe.Get(bread));
            all.AddRange(Investments);
            return all.AsReadOnly();
        }

        static int Bit(Bread bread) => 1 << (int)bread;

        static int Learnable
        {
            get
            {
                int mask = 0;
                foreach (var r in Investments) mask |= Bit(r.Id);
                return mask;
            }
        }

        static bool Sold(int learned, Bread bread) =>
            OnMenu(bread) || ((int)bread > 0 && (int)bread < 31 && (learned & Learnable & Bit(bread)) != 0);

        readonly List<Guest> queue = new List<Guest>();
        // Cues raised since the last drain. Not saved: a reload never replays feedback.
        readonly List<Cue> cues = new List<Cue>();
        public IReadOnlyList<Cue> PendingCues => cues;

        // Hands over the cues raised so far, in order, and clears them.
        public List<Cue> DrainCues()
        {
            var taken = new List<Cue>(cues);
            cues.Clear();
            return taken;
        }

        int nextFan, nextGuest, arrivals;
        // Bought breads, one bit per id, and those bought on the settlement card still open.
        int learned, fresh;
        uint dice;
        Bread last = Bread.Cheese;

        public int Day { get; private set; } = 1;
        public int Round { get; private set; } = 1;
        public Service Phase { get; private set; }
        public int Elapsed { get; private set; }
        public int Clock { get; private set; }
        public int Combo { get; private set; }
        public int Gold { get; private set; }
        public int Best { get; private set; }
        public BakeGrade Grade { get; private set; }
        // Extra perfect window for the current tray (issue #4 §5). The onboarding sets it for the
        // first take of the game only; it is not saved.
        public int AssistMs { get => assist; set => assist = Math.Max(0, Math.Min(MaxAssistMs, value)); }
        int assist;
        public Tally RoundTally { get; private set; } = new Tally();
        public Tally DayTally { get; private set; } = new Tally();

        public bool Busy => Phase == Service.Kneading || Phase == Service.Serving || Phase == Service.Thanks;
        public bool Closed => Phase == Service.Closed;
        public bool Settling => Phase == Service.Recess || Phase == Service.Closed;
        public bool Carrying => Phase == Service.Dough || Phase == Service.Bread;
        public bool Closing => Clock >= RoundMs;
        public int RoundLeftMs => Math.Max(0, RoundMs - Clock);
        public int Waiting => queue.Count;
        public int Arrivals => arrivals;
        // Round time of the next arrival attempt, or negative when no more guests come this round.
        public int NextArrival => nextGuest;
        Guest Head => queue.Count > 0 ? queue[0] : null;
        public bool Present => Head != null && !Settling && Phase != Service.Idle;
        // Visitor model 0-2, or -1 when nobody is at the counter.
        public int Guest => Present ? Head.look : -1;
        public int Count => Head != null ? Head.count : 1;
        public int Patience => Head != null && !Head.taken ? Head.patience : 0;
        public Recipe Ticket => Recipe.Get(Head != null ? (Bread)Head.bread : last);
        public int BakeMs => Ticket.Seconds * 1000;
        public int UnderMs => Ticket.Seconds * Grading.UnderStart;
        public int BurnMs => Grading.BurnAt(Ticket.Seconds, AssistMs);
        public BakeGrade Heat => Grading.Of(Elapsed, Ticket.Seconds, AssistMs);
        public int RemainingMs => Phase != Service.Baking ? 0 : Elapsed < BakeMs ? BakeMs - Elapsed :
            Math.Max(0, BurnMs - Elapsed);
        public bool CanFan => Phase == Service.Baking && Elapsed >= nextFan && Elapsed < UnderMs;
        public bool CanTake => Phase == Service.Baking && Elapsed >= UnderMs;
        public int Sales => DayTally.gold;
        public int Hearts => DayTally.perfect;
        public int Served => DayTally.orders;

        public Station Target
        {
            get
            {
                switch (Phase)
                {
                    case Service.Order: return Station.Board;
                    case Service.Dough:
                    case Service.Baking: return Station.Hearth;
                    case Service.Bread: return Station.Counter;
                    default: return Station.None;
                }
            }
        }

        public OvenDay() => StartRound();

        // Cheapest menu expansion the wallet can pay for now, or null.
        public Recipe Candidate => Next(true);
        // Cheapest expansion still out of reach, for the settlement card when nothing is affordable.
        public Recipe Goal => Next(false);

        Recipe Next(bool affordable)
        {
            Recipe pick = null;
            foreach (var r in Investments)
            {
                if (Owns(r.Id) || (r.UnlockCost <= Gold) != affordable) continue;
                if (pick == null || r.UnlockCost < pick.UnlockCost) pick = r;
            }
            return pick;
        }

        // Bought with gold on a settlement card.
        public bool Owns(Bread bread) => !OnMenu(bread) && Sold(learned, bread);
        // Guests may order it: the opening menu and everything bought.
        public bool Sells(Bread bread) => Sold(learned, bread);
        // Anything left to buy, affordable or not.
        public bool HasOffers => Candidate != null || Goal != null;
        // Bought on the settlement card that is open now. Guests order it from the next round.
        public bool Fresh(Bread bread) => Sold(fresh, bread) && !OnMenu(bread);

        // Everything bought on the open settlement card, cheapest first.
        public List<Recipe> FreshMenu
        {
            get
            {
                var menu = new List<Recipe>();
                foreach (var r in Investments)
                    if (Fresh(r.Id)) menu.Add(r);
                return menu;
            }
        }

        // Added to every sale and tip, in percent: MenuBonusPercent for each bread bought.
        public int BonusPercent => MenuBonusPercent * (MenuSize - Menu.Length);

        public int MenuSize
        {
            get
            {
                int size = Menu.Length;
                foreach (var r in Investments)
                    if (Owns(r.Id)) size++;
                return size;
            }
        }

        // Only between rounds, only once, and only what the wallet holds.
        public bool CanInvest(Bread bread)
        {
            var r = Recipe.Get(bread);
            return Settling && r != null && Investments.Contains(r) && !Owns(bread) && r.UnlockCost <= Gold;
        }

        // Pays the whole price and puts the bread on the menu. The round on the card is over, so the
        // first guest who can order it comes in the next round.
        public bool Invest(Bread bread)
        {
            if (!CanInvest(bread) || !Spend(Recipe.Get(bread).UnlockCost)) return false;
            learned |= Bit(bread);
            fresh |= Bit(bread);
            return true;
        }

        public bool Use(Station station)
        {
            if (station == Station.None || station != Target) return false;
            switch (Phase)
            {
                case Service.Order:
                    Head.taken = true;
                    Start(Service.Kneading);
                    break;
                case Service.Dough:
                    Start(Service.Baking);
                    nextFan = FanGapMs;
                    break;
                case Service.Baking:
                    if (CanFan)
                    {
                        // A fan stroke advances heat by a quarter of T. Fanning stops at 0.7T,
                        // so a stroke can never push the tray past 0.95T.
                        Elapsed += BakeMs / 4;
                        nextFan = Elapsed + FanGapMs;
                        break;
                    }
                    if (!CanTake) return false;
                    var grade = Heat;
                    if (grade == BakeGrade.Burnt) Burn();
                    else
                    {
                        Grade = grade;
                        cues.Add(Feedback.Take(grade));
                        Start(Service.Bread);
                    }
                    break;
                case Service.Bread:
                    Start(Service.Serving);
                    break;
                default: return false;
            }
            Advance(0);
            return true;
        }

        void Start(Service state)
        {
            Phase = state;
            Elapsed = nextFan = 0;
        }

        int Limit(Service phase)
        {
            switch (phase)
            {
                case Service.Kneading: return KneadMs;
                case Service.Baking: return BurnMs + DiscardMs;
                case Service.Serving: return ServeMs;
                case Service.Thanks: return CheerMs;
                default: return 0;
            }
        }

        public void Advance(int ms)
        {
            for (int guard = 0; ms >= 0 && !Settling && guard < 100000; guard++)
            {
                int dt = ms, limit = Limit(Phase);
                if (limit > 0) dt = Math.Min(dt, limit - Elapsed);
                if (!Closing)
                {
                    dt = Math.Min(dt, RoundMs - Clock);
                    if (nextGuest >= 0) dt = Math.Min(dt, Math.Max(0, nextGuest - Clock));
                }
                foreach (var g in queue)
                    if (!g.taken) dt = Math.Min(dt, g.patience);
                dt = Math.Max(0, dt);
                if (limit > 0) Elapsed += dt;
                // Closing stops the round clock, not the oven or an accepted order. Waiting to
                // put down a tray must never make this round too old to reload.
                Clock = (int)Math.Min(RoundMs, (long)Clock + dt);
                foreach (var g in queue)
                    if (!g.taken) g.patience -= dt;
                ms -= dt;

                bool changed = false;
                if (limit > 0 && Elapsed >= limit)
                {
                    Complete();
                    changed = true;
                }
                for (int i = queue.Count - 1; i >= 0; i--)
                {
                    if (queue[i].taken || queue[i].patience > 0) continue;
                    // Departure: reputation -1 and the combo resets (§3).
                    queue.RemoveAt(i);
                    Leave();
                    changed = true;
                }
                if (!Closing && nextGuest >= 0 && Clock >= nextGuest)
                {
                    Arrive();
                    changed = true;
                }
                if (Closing && nextGuest != -2)
                {
                    // The shop closes. Waiting guests go home without a penalty. An order already
                    // taken may still be finished.
                    nextGuest = -2;
                    queue.RemoveAll(g => !g.taken);
                    changed = true;
                }
                changed |= Refresh();
                if (ms == 0 && !changed) return;
            }
        }

        void Leave()
        {
            Combo = 0;
            RoundTally.left++;
            RoundTally.reputation--;
            DayTally.left++;
            DayTally.reputation--;
        }

        bool Refresh()
        {
            if (Phase == Service.Order && Head == null) Start(Service.Idle);
            else if (Phase == Service.Idle && Head != null) Start(Service.Order);
            else if (Closing && Phase == Service.Idle) Settle();
            else return false;
            return true;
        }

        void Complete()
        {
            switch (Phase)
            {
                case Service.Kneading: Start(Service.Dough); break;
                case Service.Baking: Burn(); break;
                case Service.Serving:
                    Serve();
                    Start(Service.Thanks);
                    break;
                case Service.Thanks:
                    last = (Bread)Head.bread;
                    queue.RemoveAt(0);
                    Start(Head != null ? Service.Order : Service.Idle);
                    break;
            }
        }

        void Burn()
        {
            // A burnt tray is thrown away with its ingredients, and the combo resets.
            Combo = 0;
            cues.Add(Cue.Burnt);
            RoundTally.burnt++;
            DayTally.burnt++;
            if (Closing)
            {
                // No time to remake it after closing: the guest leaves.
                last = (Bread)Head.bread;
                queue.RemoveAt(0);
                Leave();
                Start(Service.Idle);
            }
            else Start(Service.Order);
        }

        void Serve()
        {
            var recipe = Ticket;
            int count = Head.count, percent = Grading.Percent(Grade);
            if (Grade == BakeGrade.Perfect) Combo++;
            else if (Grade == BakeGrade.Raw) Combo = 0;
            int tip = 0;
            // With nothing bought the factor is 100 and both amounts are what they were before.
            long menu = 100 + BonusPercent;
            if (Grading.Tipped(Grade))
            {
                int bonus = Math.Min(MaxComboTipPercent, ComboTipPercent * (Combo / ComboStep));
                tip = (int)(recipe.Price * count * TipPercent * (100 + bonus) * menu / 1000000);
            }
            int sale = (int)(recipe.Price * count * percent * menu / 10000);
            cues.Add(Cue.Sale);
            int score = ServePoints * count * percent / 100 + OrderPoints;
            foreach (var t in new[] { RoundTally, DayTally })
            {
                t.served += count;
                t.orders++;
                if (Grade == BakeGrade.Perfect) t.perfect++;
                else if (Grade == BakeGrade.Raw) t.raw++;
                else t.normal++;
                t.tips += tip;
                t.gold += sale + tip;
                t.score += score;
                t.bestCombo = Math.Max(t.bestCombo, Combo);
            }
        }

        void Settle()
        {
            // The only place gold reaches the wallet. Reloading a settled card adds nothing.
            Gold = (int)Math.Min(MaxGold, (long)Gold + RoundTally.gold);
            queue.Clear();
            nextGuest = -2;
            cues.Add(Round < Rounds ? Cue.RoundEnd : Cue.DayEnd);
            if (Round < Rounds) Start(Service.Recess);
            else
            {
                Best = Math.Max(Best, DayTally.gold);
                Start(Service.Closed);
            }
        }

        uint Roll()
        {
            dice ^= dice << 13;
            dice ^= dice >> 17;
            dice ^= dice << 5;
            return dice;
        }

        int Range(int min, int max) => min + (int)(Roll() % (uint)(max - min + 1));

        void Arrive()
        {
            bool opening = Day == 1 && Round == 1;
            // The very first round has exactly one guest (§3).
            nextGuest = opening ? -1 : Clock + Range(ArriveMinMs, ArriveMaxMs);
            if (queue.Count >= MaxQueue) return;
            // Never invite an order that cannot be finished before closing (§1).
            var options = new List<Bread>();
            foreach (var bread in Menu)
                if (Fits(bread)) options.Add(bread);
            // Bought breads follow the opening menu, so a shop that has bought nothing draws the
            // same orders from the same dice as before.
            foreach (var r in Investments)
                if (Owns(r.Id) && Fits(r.Id)) options.Add(r.Id);
            if (options.Count == 0) return;
            var guest = new Guest { look = (arrivals + Day - 1) % Looks };
            if (opening)
            {
                // The first guest of the game orders one cheese bread (§5).
                guest.bread = (int)Bread.Cheese;
                guest.count = 1;
                guest.patience = PatienceMaxMs;
            }
            else
            {
                guest.bread = (int)options[Range(0, options.Count - 1)];
                guest.count = Range(1, MaxCount);
                guest.patience = Range(PatienceMinMs, PatienceMaxMs);
            }
            arrivals++;
            queue.Add(guest);
        }

        bool Fits(Bread bread) =>
            KneadMs + Recipe.Get(bread).Seconds * 1000 + ServeMs + WalkMarginMs <= RoundLeftMs;

        void StartRound()
        {
            RoundTally = new Tally();
            fresh = 0;
            queue.Clear();
            // Defensive: the screen drains cues every frame, so none should be left here. If a
            // caller skipped a drain, the previous round's cues must not play in the new one.
            cues.Clear();
            Clock = 0;
            dice = (uint)(Day * 7919 + Round * 104729) | 1u;
            nextGuest = 0;
            Start(Service.Idle);
            Advance(0);
        }

        public bool NextRound()
        {
            if (Phase != Service.Recess) return false;
            Round++;
            StartRound();
            return true;
        }

        public bool Tomorrow()
        {
            if (!Closed) return false;
            Day = Math.Min(Day + 1, 9999);
            Round = 1;
            Combo = 0;
            DayTally = new Tally();
            StartRound();
            return true;
        }

        // Wallet changes outside a settlement: onboarding gifts and purchases. Never below 0 or above
        // MaxGold; a payment that does not fit is refused whole.
        public bool Spend(int gold)
        {
            if (gold <= 0 || gold > Gold) return false;
            Gold -= gold;
            return true;
        }

        public bool Earn(int gold)
        {
            if (gold <= 0 || (long)Gold + gold > MaxGold) return false;
            Gold += gold;
            return true;
        }

        public DaySave Snapshot(BakerPath path)
        {
            var copy = new Guest[queue.Count];
            for (int i = 0; i < copy.Length; i++)
                copy[i] = new Guest { bread = queue[i].bread, count = queue[i].count, patience = queue[i].patience,
                    look = queue[i].look, taken = queue[i].taken };
            return new DaySave
            {
                day = Day, round = Round, phase = Phase, order = (int)last, hearts = Hearts, best = Best,
                elapsed = Elapsed, nextFan = nextFan, grade = (int)Grade, clock = Clock, nextGuest = nextGuest,
                dice = unchecked((int)dice), arrivals = arrivals, combo = Combo, gold = Gold, queue = copy,
                roundTally = RoundTally.Copy(), dayTally = DayTally.Copy(),
                x = path.X, z = path.Z, yaw = path.Yaw, learned = learned, fresh = fresh
            };
        }

        public static OvenDay Restore(DaySave saved, BakerPath path)
        {
            var d = new OvenDay();
            if (saved == null || saved.version != SaveVersion) return d;
            if (!Valid(saved))
            {
                // Keep the wallet of an otherwise unreadable save. Gold that was paid is never taken back.
                if (saved.gold > 0 && saved.gold <= MaxGold) d.Gold = saved.gold;
                // Nor is a bread that was paid for.
                if ((saved.learned & ~Learnable) == 0) d.learned = saved.learned;
                return d;
            }
            d.Day = saved.day;
            d.Round = saved.round;
            d.Phase = saved.phase;
            d.Elapsed = saved.elapsed;
            d.nextFan = saved.nextFan;
            d.Grade = (BakeGrade)saved.grade;
            d.Clock = Math.Min(RoundMs, saved.clock);
            d.nextGuest = saved.nextGuest;
            d.dice = unchecked((uint)saved.dice);
            d.arrivals = saved.arrivals;
            d.Combo = saved.combo;
            d.Gold = saved.gold;
            d.Best = saved.best;
            d.last = (Bread)saved.order;
            d.learned = saved.learned;
            d.fresh = saved.fresh;
            d.RoundTally = saved.roundTally.Copy();
            d.DayTally = saved.dayTally.Copy();
            d.queue.Clear();
            foreach (var g in saved.queue)
                d.queue.Add(new Guest { bread = g.bread, count = g.count, patience = g.patience, look = g.look, taken = g.taken });
            path.Restore(saved.x, saved.z, saved.yaw);
            return d;
        }

        static bool Valid(DaySave s)
        {
            if (s.day < 1 || s.day > 9999 || s.round < 1 || s.round > Rounds || !Enum.IsDefined(typeof(Service), s.phase) ||
                s.phase == Service.Baked || s.grade < 0 || s.grade > (int)BakeGrade.Burnt || s.queue == null ||
                s.queue.Length > MaxQueue || s.roundTally == null || s.dayTally == null || !s.roundTally.Valid ||
                !s.dayTally.Valid || !s.roundTally.Within(s.dayTally) || s.gold < 0 || s.gold > MaxGold ||
                s.best < 0 || s.combo < 0 || s.combo > s.dayTally.perfect || s.arrivals < 0 || s.dice == 0 ||
                s.clock < 0 || s.clock > int.MaxValue / 2 || !Sold(s.learned, (Bread)s.order) || s.elapsed < 0)
                return false;
            // Only breads that can be bought, and a fresh purchase only on the card it was made on.
            if ((s.learned & ~Learnable) != 0) return false;
            if (s.fresh != 0 && ((s.fresh & ~s.learned) != 0 ||
                (s.phase != Service.Recess && s.phase != Service.Closed))) return false;
            if (s.nextGuest != -1 && s.nextGuest != -2 && (s.nextGuest < s.clock || s.nextGuest > s.clock + ArriveMaxMs)) return false;
            if (s.nextGuest == -2 && s.clock < RoundMs && s.phase != Service.Recess && s.phase != Service.Closed) return false;
            for (int i = 0; i < s.queue.Length; i++)
            {
                var g = s.queue[i];
                if (g == null || !Sold(s.learned, (Bread)g.bread) || g.count < 1 || g.count > MaxCount || g.look < 0 ||
                    g.look >= Looks || g.patience < 0 || g.patience > PatienceMaxMs || (g.taken && i != 0))
                    return false;
            }
            bool taken = s.queue.Length > 0 && s.queue[0].taken;
            // Older v2 players kept advancing the clock after closing (up to Int32.MaxValue / 2).
            // Only one taken ticket, or its settled receipt, can survive beyond the closing bell.
            if (s.clock > RoundMs && (s.nextGuest != -2 ||
                (s.phase != Service.Recess && s.phase != Service.Closed && (s.queue.Length != 1 || !taken))))
                return false;
            int ideal = s.queue.Length > 0 ? Recipe.Get((Bread)s.queue[0].bread).Seconds : 0;
            switch (s.phase)
            {
                case Service.Idle:
                    return s.queue.Length == 0 && s.elapsed == 0 && s.nextFan == 0 && s.clock < RoundMs;
                case Service.Recess:
                case Service.Closed:
                    return s.queue.Length == 0 && s.elapsed == 0 && s.nextFan == 0 &&
                        (s.phase == Service.Closed) == (s.round == Rounds);
                case Service.Order:
                    return s.queue.Length > 0 && s.elapsed == 0 && s.nextFan == 0;
                case Service.Kneading:
                    return taken && s.elapsed < KneadMs && s.nextFan == 0;
                case Service.Dough:
                case Service.Bread:
                    return taken && s.elapsed == 0 && s.nextFan == 0;
                case Service.Baking:
                    return taken && s.elapsed < Grading.BurnAt(ideal, MaxAssistMs) + DiscardMs &&
                        s.nextFan >= FanGapMs && s.nextFan <= s.elapsed + FanGapMs;
                case Service.Serving:
                    return taken && s.elapsed < ServeMs && s.nextFan == 0 && s.grade != (int)BakeGrade.Burnt;
                case Service.Thanks:
                    return taken && s.elapsed < CheerMs && s.nextFan == 0;
                default:
                    return false;
            }
        }
    }
}
