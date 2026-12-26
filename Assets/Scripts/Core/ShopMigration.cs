using System;

namespace CheeseCat
{
    // A receipt, not a second shop or a second clock. Only the uncollected part of
    // the v5 purse and unconsumed supplies can still be spent in the new shop.
    [Serializable]
    public struct TransferReport
    {
        public int day, sales, materials, purchases, awayIncome, wages, unpaid, adjustment;
        public int station, park, branchIncome, pending, supplies;
        public bool active, notice, usedSample;
    }

    // Read-only wire format of PR #31. Keep it separate from the v6 writer. The
    // original JSON (including the season, guests and decor) is archived verbatim.
    [Serializable]
    public sealed class V5Book
    {
        [Serializable]
        public struct Prizes
        {
            public int saleDays, trendDays, profitDays, volumeWeeks, trendWeeks;
            public int career, gifts, pending, collected, today;
            public long paidTotal;
        }

        [Serializable]
        public sealed class Owner
        {
            public int[] bins, discarded, away, awayMoney;
            public int localMilk, marketUnits, repair, rentPaid, wages;
            public long lastSeen;
            public Timecard[] team;
            public Prizes goals;
        }

        public int version, day, cash, opening, equipment, unlocked, known, regulars;
        public int sales, materials, purchases, ordered, openingPantry, elapsed;
        public int floor, staff, branches, station, park, stationSales, parkSales;
        public int portions, count, remaining, helperReturn, batchTime;
        public int[] stock, price, packs, made, sold, takings;
        public Bread featured, pinned, batch, hint;
        public Mix bowl;
        public ShopHours hours;
        public BakeStep step;
        public bool assisted;
        public Owner ledger;
        public OvenLoad[] ovens;
        public OvenLoad delivery;

        // Original cost of a scoop of flour, milk, egg and each bread-specific
        // ingredient. A kit and its individual bins are the same inventory.
        static readonly int[] Unit = { 8,9,10, 33,15,30,38,43,56,31,14,17 };
        static readonly int[] Limit = { 570,270,270, 30,30,30,30,30,30,30,30,30 };
        static readonly int[] Life = { 5,2,3, 2,3,3,5,5,2,2,5,5 };
        static readonly int[] Awards = { 50,75,100,150,20,120,60,200,150,100,150,100,120,70,200,150,300,300,200,300 };

        bool ValidPrizes()
        {
            var g = ledger.goals;
            int days = hours == ShopHours.Closed ? day : day - 1;
            int weeks = 1 + (day - 1) / 7;
            if ((uint)g.today > 7 || (uint)g.saleDays > days || (uint)g.trendDays > g.saleDays || (uint)g.profitDays > g.saleDays ||
                (uint)g.volumeWeeks > weeks || (uint)g.trendWeeks > weeks || (uint)g.career >= 1 << Awards.Length ||
                g.gifts < 0 || g.gifts % 20 != 0 || g.gifts > 300L * day ||
                g.pending < 0 || g.collected < 0 || g.paidTotal < g.collected) return false;
            long earned = 10L*g.saleDays + 15L*g.trendDays + 25L*g.profitDays +
                100L*g.volumeWeeks + 75L*g.trendWeeks + g.gifts;
            for (int i = 0; i < Awards.Length; i++)
                if ((g.career & (1 << i)) != 0) earned += Awards[i];
            return earned - g.pending == g.paidTotal;
        }

        internal bool ReadTotals(out int supplies, out int away, out int adjustment)
        {
            supplies = away = adjustment = 0;
            const int slots = ShopMenu.Slots;
            bool closed = hours == ShopHours.Closed;
            if (version != 5 || day < 1 || day > 10000000 || (uint)hours > (uint)ShopHours.Closed ||
                (uint)elapsed > 150000 || closed != (elapsed == 150000) ||
                hours == ShopHours.Preparing && elapsed != 0 || ledger?.team?.Length != 2 ||
                ledger.bins?.Length != 60 || ledger.discarded?.Length != 12 ||
                ledger.away?.Length != slots || ledger.awayMoney?.Length != slots || ovens?.Length != 2 ||
                stock?.Length != slots || price?.Length != slots || packs?.Length != slots ||
                made?.Length != slots || sold?.Length != slots || takings?.Length != slots ||
                packs[0] != 0 || stock[0] != 0 || made[0] != 0 || sold[0] != 0 ||
                ledger.away[0] != 0 || ledger.awayMoney[0] != 0 || !ValidPrizes() ||
                (uint)floor > 2 || (uint)staff > floor || (uint)branches > staff ||
                step == BakeStep.InOven || step == BakeStep.Ready || batchTime != 0 ||
                (uint)ledger.wages > 60 || !closed && ledger.wages != 0 ||
                sales < 0 || purchases < 0 || materials < 0 || ordered < 0 || openingPantry < 0 ||
                (uint)opening > 999999999 || (uint)ledger.localMilk > 10 || ledger.marketUnits < 0 ||
                ledger.repair < 0 || ledger.rentPaid < 0) return false;

            int waste = 0;
            for (int i = 0; i < Unit.Length; i++)
            {
                int n = 0;
                for (int age = 0; age < 5; age++)
                {
                    int amount = ledger.bins[5*i + age];
                    if ((uint)amount > Limit[i] || amount > 0 && age >= Life[i]) return false;
                    n += amount;
                }
                if (n > Limit[i] || (uint)ledger.discarded[i] > Limit[i] || i >= 3 && n != packs[i-2]) return false;
                supplies += n * Unit[i];
                waste += ledger.discarded[i] * Unit[i];
            }
            int consigned = 0;
            for (int i = 1; i < slots; i++)
            {
                if ((uint)stock[i] > 10 || (uint)sold[i] > 100 || (uint)made[i] > 110 ||
                    (closed ? stock[i] != 0 || made[i] < sold[i] : made[i] != stock[i] + sold[i]) ||
                    (uint)ledger.away[i] > sold[i] || (uint)ledger.awayMoney[i] > 50000 ||
                    ledger.awayMoney[i] > takings[i]) return false;
                consigned += ledger.away[i];
                away += ledger.awayMoney[i];
            }
            int market = (day-1) % 7 == 4 ? 2 : -2;
            // Retain the profit line, including waste and the actual supply prices.
            // These postings were already reflected in the imported cash balance.
            long extra = (closed ? 3*ledger.localMilk : 0) - market*(long)ledger.marketUnits - ledger.repair - waste;
            if (extra < -1000000 || extra > 1000000) return false;
            adjustment = (int)extra;
            long total = (long)opening + sales + (closed ? 3*ledger.localMilk : 0) + ledger.goals.collected -
                ordered - purchases - ledger.wages - market*(long)ledger.marketUnits - ledger.repair - ledger.rentPaid;
            return total == cash && consigned <= 8 && (long)openingPantry + ordered == (long)supplies + materials + waste &&
                (uint)station <= 3 && (uint)park <= 5 && station <= sold[(int)Bread.Loaf] && park <= sold[(int)Bread.Cheese] &&
                (branches > 0 || station == 0) && (branches > 1 || park == 0) &&
                stationSales >= 66 * station && stationSales <= 83 * station &&
                parkSales >= 144 * park && parkSales <= 180 * park &&
                (long)away + stationSales + parkSales <= sales;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public TransferReport Transfer => book.transfer;
        public void DismissTransfer() => book.transfer.notice = false;
        public bool CanClaimTransfer => Transfer.pending > 0 && Cash <= MaxCash - Transfer.pending;
        public bool ClaimTransfer()
        {
            if (!CanClaimTransfer) return false;
            book.cash += Transfer.pending;
            book.transferredGold = Transfer.pending;
            book.transfer.pending = 0;
            return true;
        }

        bool ValidTransfer()
        {
            var t = Transfer;
            if (t.day == 0) return t.Equals(default(TransferReport)) && book.transferredGold == 0;
            return Continuous && t.day > 0 && t.day <= Day && (!t.active || t.day == Day) &&
                (uint)t.sales <= MaxCash && (uint)t.purchases <= MaxCash && (uint)t.materials <= MaxCash &&
                t.adjustment >= -1000000 && t.adjustment <= 1000000 &&
                (uint)t.awayIncome <= t.sales && (uint)t.branchIncome <= t.sales - t.awayIncome &&
                (uint)t.station <= 3 && (uint)t.park <= 5 && (t.station == 0 || Branches > 0) &&
                (t.park == 0 || Branches > 1) && (uint)t.unpaid <= 60 && (uint)t.wages <= 60 &&
                (uint)t.supplies <= 30000 && t.pending >= 0 && book.transferredGold >= 0 &&
                (book.transferredGold == 0 || t.pending == 0);
        }

        static bool HasRows(ShopBook b, int n) => b.stock?.Length == n && b.price?.Length == n &&
            b.made?.Length == n && b.sold?.Length == n && b.takings?.Length == n;

        static ShopBook ImportV1(ShopBook old)
        {
            if (!HasRows(old, 9) || (old.known & ~510) != 0 ||
                old.continuous && (old.carried?.Length != 9 || old.targets?.Length != 9)) return null;
            var b = old.Copy();
            b.version = ShopBook.Version;
            Array.Resize(ref b.stock, ShopMenu.Slots);
            Array.Resize(ref b.price, ShopMenu.Slots);
            Array.Resize(ref b.made, ShopMenu.Slots);
            Array.Resize(ref b.sold, ShopMenu.Slots);
            Array.Resize(ref b.takings, ShopMenu.Slots);
            if (b.continuous)
            {
                Array.Resize(ref b.targets, ShopMenu.Slots);
                Array.Resize(ref b.carried, ShopMenu.Slots);
            }
            b.covered = ShopBook.Row();
            b.team = new Timecard[2];
            b.previousOvens = new OvenLoad[2];
            return b;
        }

        public static bool TryImportV5(V5Book old, out BakeryBusiness restored)
        {
            restored = null;
            if (old == null || !old.ReadTotals(out int supplies, out int away, out int adjustment)) return false;
            bool closed = old.hours == ShopHours.Closed;
            // v5 has no automatic-production flag. Never interpret mayTrade or a paid
            // consignment receipt as consent to run another offline kitchen.
            var b = new ShopBook
            {
                day = Math.Min(MaxDay, old.day + (closed ? 1 : 0)), regulars = old.regulars,
                opening = old.cash, cash = old.cash, equipment = old.equipment,
                unlocked = old.unlocked, known = old.known, price = (int[])old.price.Clone(),
                featured = old.featured, pinned = old.pinned, hint = old.hint, portions = old.portions,
                stock = (int[])old.stock.Clone(), made = (int[])old.stock.Clone(),
                step = old.step, bowl = old.bowl, batch = old.batch, count = old.count, remaining = old.remaining,
                floor = old.floor, staff = old.staff, branches = old.branches,
                delivery = old.delivery, helperReturn = old.helperReturn,
                savedUtc = old.ledger.lastSeen, savedMode = ShopAbsence.None,
                transfer = new TransferReport
                {
                    day = old.day, active = !closed, notice = true, sales = old.sales, materials = old.materials,
                    purchases = old.purchases, wages = old.ledger.wages, station = old.station, park = old.park,
                    branchIncome = old.stationSales + old.parkSales, awayIncome = away,
                    pending = old.ledger.goals.pending, supplies = supplies, adjustment = adjustment,
                    usedSample = old.assisted
                }
            };
            if (closed)
            {
                if (old.ledger.goals.today == 7 && b.regulars < 4) b.regulars++;
                b.hasSettlement = true;
                b.yesterdaySales = old.sales;
                b.yesterdayMaterials = old.materials;
                b.yesterdayPurchases = old.purchases;
                b.yesterdayWages = old.ledger.wages;
                b.yesterdayAdjustment = adjustment;
            }
            var s = new BakeryBusiness(b);
            // v5 left batchTime at zero in the baker's hands. A v6 tray carries
            // the finished oven duration for the display animation and validation.
            if (b.step == BakeStep.OnTray && s.Batch != null) b.batchTime = s.Seconds(s.Batch) * 1000;
            for (int i = 0; i < 2; i++)
            {
                var w = old.ledger.team[i];
                if (!ValidWorker(w, i < old.staff, old.elapsed)) return false;
                // Completed v5 pay periods are still due on an open shift, never a
                // second time on a closed one. Preserve the fractional period.
                if (!closed) b.transfer.unpaid += w.worked / 5000;
                b.team[i] = new Timecard { duty = w.duty, fatigue = closed ?
                    Math.Max(0, w.fatigue - OvernightRest * WorkPerPoint) : w.fatigue,
                    worked = closed ? 0 : w.worked % 5000 * (WageInterval / 5000), tasks = closed ? 0 : w.tasks };
                var load = old.ovens[i];
                if (load.Empty)
                {
                    if (!s.ValidLoad(load, false)) return false;
                    continue;
                }
                if (closed || i == 1 && !s.Owns(FitOut.Oven) || !s.Known(load.bread) ||
                    load.count < 1 || load.count > s.BatchLimit || load.duration < 1 || load.duration > 36400 ||
                    (uint)load.left > load.duration || (uint)load.age > old.elapsed || load.age > 0 && load.left != 0)
                    return false;
                if (load.left > 0) b.previousOvens[i] = load;
                else s.PutOnShelf(load.bread, load.count);
            }
            if (closed && (b.step != BakeStep.Empty || s.InBowl != 0 || !b.delivery.Empty || b.helperReturn != 0))
                return false;
            s.StartService();
            if (s.Featured?.Id == Bread.Loaf)
            {
                b.targets[(int)Bread.Loaf] = 2;
                b.targets[(int)Bread.Cheese] = 2;
            }
            for (int i = 1; i < ShopMenu.Slots; i++) b.carried[i] = s.Reserved((Bread)i);
            return TryRestore(b, out restored);
        }
    }
}
