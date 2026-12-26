using System;

namespace CheeseCat
{
    public enum MissionKind { Sell, Display, Revenue }
    public enum MissionLevel { Unset, Standard, Equipped, Staffed }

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
            bool staffed = level == MissionLevel.Staffed;
            bool equipped = level >= MissionLevel.Equipped;
            switch ((MissionKind)(id % 3))
            {
                case MissionKind.Sell: Target = staffed ? 14 : equipped ? 10 : 7; Reward = staffed ? 12 : equipped ? 9 : 6; break;
                case MissionKind.Display: Target = staffed ? 13 : equipped ? 8 : 7; Reward = staffed ? 12 : equipped ? 9 : 8; break;
                default: Target = staffed ? 200 : 120; Reward = staffed ? 15 : 10; break;
            }
        }
    }

    public sealed partial class BakeryBusiness
    {
        MissionLevel NextLevel => Staff > 0 ? MissionLevel.Staffed :
            Owns(FitOut.Showcase) && Owns(FitOut.Oven) && Owns(FitOut.Mixer)
            ? MissionLevel.Equipped : MissionLevel.Standard;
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
            if ((uint)book.missionLevel > (uint)NextLevel || book.missionId < 0 || book.missionId == int.MaxValue ||
                (uint)book.missionProgress > Mission.Target || MissionGold < 0 ||
                MissionGold > (Staff > 0 ? 15 : 10) * Math.Min(maxClaims, book.missionId)) return false;
            return Continuous || (book.missionLevel == MissionLevel.Unset &&
                book.missionId == 0 && book.missionProgress == 0 && MissionGold == 0);
        }
    }
}
