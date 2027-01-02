using System;

namespace CheeseCat
{
    public enum MissionKind { Sell, Display, Revenue }
    // Saved by number, and an issued card keeps its goal: add new levels at the end. Every level
    // before Brisk but Staffed is from when a guest over budget held the till for 30 seconds, not 14.
    public enum MissionLevel
    {
        Unset, Standard, Equipped, Staffed, Expanded, OneOutlet, TwoOutlets,
        Brisk, BriskEquipped, BriskExpanded, BriskOneOutlet, BriskTwoOutlets,
        Window, Market, Pastry, Delivery, Network
    }

    // The sequence number also identifies a particular claim. Reopening a completed
    // card or sending the previous card's click twice cannot collect the next prize.
    public readonly struct ShopMission
    {
        public readonly int Id, Progress, Target, Reward;
        public MissionKind Kind => (MissionKind)(Id % 3);
        public bool Ready => Progress == Target;

        internal ShopMission(int id, int progress, MissionLevel level)
        {
            Id = id;
            Progress = progress;
            // Each pair is the required quantity (or gold) and its one-time payout.
            ((int,int) sell, (int,int) display, (int,int) revenue) plan = level switch
            {
                MissionLevel.Equipped   => ((10,9),  (8,9),   (120,10)),
                MissionLevel.Staffed    => ((14,12), (13,12), (200,15)),
                MissionLevel.Expanded   => ((8,7),   (9,9),   (110,10)),
                MissionLevel.OneOutlet  => ((9,8),   (11,10), (125,11)),
                MissionLevel.TwoOutlets => ((12,10), (12,11), (155,13)),
                MissionLevel.Window        => ((9,8),   (10,8),  (130,10)),
                MissionLevel.Pastry        => ((10,9),  (11,9),  (185,10)),
                MissionLevel.Delivery      => ((14,11), (13,12), (215,14)),
                MissionLevel.Network       => ((15,12), (13,12), (185,14)),
                MissionLevel.Market        => ((16,12), (15,12), (235,15)),
                MissionLevel.Brisk         => ((9,8),   (9,8),   (130,10)),
                MissionLevel.BriskEquipped => ((10,9),  (10,9),  (160,10)),
                MissionLevel.BriskExpanded   => ((10,9),  (10,9),  (145,10)),
                MissionLevel.BriskOneOutlet  => ((12,10), (12,11), (165,13)),
                MissionLevel.BriskTwoOutlets => ((14,12), (13,12), (185,14)),
                _                       => ((7,6),   (7,8),   (120,10))
            };
            (Target, Reward) = (MissionKind)(id % 3) switch
            {
                MissionKind.Sell => plan.sell,
                MissionKind.Display => plan.display,
                _ => plan.revenue
            };
        }
    }

    public sealed partial class BakeryBusiness
    {
        bool Equipped => Owns(FitOut.Showcase) && Owns(FitOut.Oven) && Owns(FitOut.Mixer);

        MissionLevel NextLevel
        {
            get
            {
                int routes = 0;
                if (Automatic)
                    for (int i = 0; i < Branches; i++)
                        if (AutoShip(i) && Goal(Contract(i).Bread) > 0) routes++;
                // A premium menu with active outlets has both more deliveries
                // and larger receipts. Scale only newly issued cards. Never put
                // an artificial minimum duration on a goal the player has met.
                if (Automatic && Equipped && FloorLevel > 0 && Goal(Bread.Melon) > 0 && Listed(Bread.Melon))
                {
                    if (routes == 2) return MissionLevel.Market;
                    if (routes == 1) return MissionLevel.Delivery;
                    if (Cashier < 0) return MissionLevel.Pastry;
                }
                if (Cashier >= 0) return MissionLevel.Staffed;
                if (FloorLevel == 0) return Equipped ? MissionLevel.BriskEquipped : MissionLevel.Window;
                if (routes == 2 && Equipped) return MissionLevel.Network;
                return routes == 2 ? MissionLevel.BriskTwoOutlets : routes == 1 ?
                    MissionLevel.BriskOneOutlet : MissionLevel.BriskExpanded;
            }
        }

        // Only permanent purchases constrain the issued card. Today's assignment
        // and automatic delivery settings may have changed since it was issued.
        bool CanHold(MissionLevel level) => level switch
        {
            MissionLevel.Unset => true,
            MissionLevel.Standard => true,
            MissionLevel.Brisk => true,
            MissionLevel.Window => true,
            MissionLevel.Pastry => Equipped && Known(Bread.Melon) && FloorLevel > 0,
            MissionLevel.Delivery => Equipped && Known(Bread.Melon) && Branches > 0,
            MissionLevel.Network => Equipped && Branches == 2,
            MissionLevel.Market => Equipped && Known(Bread.Melon) && Branches == 2,
            MissionLevel.Equipped => Equipped,
            MissionLevel.BriskEquipped => Equipped,
            MissionLevel.Staffed => Staff > 0,
            MissionLevel.Expanded => FloorLevel > 0,
            MissionLevel.BriskExpanded => FloorLevel > 0,
            MissionLevel.OneOutlet => Branches > 0,
            MissionLevel.BriskOneOutlet => Branches > 0,
            MissionLevel.TwoOutlets => Branches == 2,
            MissionLevel.BriskTwoOutlets => Branches == 2,
            _ => false
        };

        public ShopMission Mission => new ShopMission(book.missionId, book.missionProgress, book.missionLevel);
        public ShopMission NextMission => new ShopMission(book.missionId + 1, 0, NextLevel);
        public int MissionGold => book.missionGold;
        public bool CanClaimMission => Continuous && Mission.Ready && Cash <= MaxCash - Mission.Reward &&
            Mission.Id < int.MaxValue - 1;

        void Track(MissionKind kind, int amount)
        {
            var task = Mission;
            if (Continuous && !settlingOffline && task.Kind == kind && !task.Ready)
                book.missionProgress = Math.Min(task.Target, task.Progress + amount);
        }

        public bool ClaimMission(int expectedId)
        {
            var task = Mission;
            if (!CanClaimMission || task.Id != expectedId) return false;
            book.cash += task.Reward;
            book.missionGold += task.Reward;
            book.missionProgress = 0;
            book.missionId++;
            book.missionLevel = NextLevel;
            return true;
        }

        bool ValidMission()
        {
            // A claim requires one sale or display event, except for at most one
            // completed goal brought from yesterday. A full shelf can carry over.
            int maxClaims = 1 + Guests * 2 + Capacity;
            if (!CanHold(book.missionLevel) || book.missionId < 0 || book.missionId == int.MaxValue ||
                (uint)book.missionProgress > Mission.Target || MissionGold < 0 ||
                MissionGold > (Staff > 0 ? 15 : 10) * Math.Min(maxClaims, book.missionId)) return false;
            return Continuous || (book.missionLevel == MissionLevel.Unset &&
                book.missionId == 0 && book.missionProgress == 0 && MissionGold == 0);
        }
    }
}
