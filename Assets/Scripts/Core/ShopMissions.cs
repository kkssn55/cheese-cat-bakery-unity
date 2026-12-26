using System;

namespace CheeseCat
{
    public enum MissionKind { Sell, Display, Revenue }

    // The sequence number also identifies a particular claim. Reopening a completed
    // card or sending the previous card's click twice cannot collect the next prize.
    public readonly struct ShopMission
    {
        public readonly int Id, Progress;
        public MissionKind Kind => (MissionKind)(Id % 3);
        public int Target => Kind == MissionKind.Revenue ? 120 : 7;
        public int Reward => Kind == MissionKind.Sell ? 6 : Kind == MissionKind.Display ? 8 : 10;
        public bool Ready => Progress == Target;
        public ShopMission Next => new ShopMission(Id + 1, 0);

        internal ShopMission(int id, int progress)
        {
            Id = id;
            Progress = progress;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public ShopMission Mission => new ShopMission(book.missionId, book.missionProgress);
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
            return true;
        }

        bool ValidMission()
        {
            // A claim requires one sale or display event, except for at most one
            // completed goal brought from yesterday. A full shelf can carry over.
            int maxClaims = 1 + Guests * 2 + Capacity;
            if (book.missionId < 0 || book.missionId == int.MaxValue ||
                (uint)book.missionProgress > Mission.Target || MissionGold < 0 ||
                MissionGold > 10 * Math.Min(maxClaims, book.missionId)) return false;
            return Continuous || (book.missionId == 0 && book.missionProgress == 0 && MissionGold == 0);
        }
    }
}
