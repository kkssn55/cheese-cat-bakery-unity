using System;

namespace CheeseCat
{
    public enum GuestMood { Gone, Plain, Pleased, Delighted }

    // How the shop floor shows what has already happened. Nothing here changes a sale, a price
    // or a clock, and nothing is saved.
    public static class ShopCheer
    {
        public const int Delight=90, Pleasure=75;
        public static GuestMood Mood(int score,bool sold) => !sold ? GuestMood.Gone :
            score>=Delight ? GuestMood.Delighted : score>=Pleasure ? GuestMood.Pleased : GuestMood.Plain;

        // The visitors already due behind the one at the counter, nearest first. The rules always
        // had them wait outside. A place stays empty while the same look is on the floor.
        public const int Places=2;
        // The first morning of a new shop: its first two guests are in line before the door opens,
        // so whoever starts the game meets them without a tap. They are the ones who are due at
        // once, and the clock still waits for the owner.
        public static bool Gathering(BakeryBusiness shop) => shop.Day==1 && shop.Hours==ShopHours.Preparing;
        public static int InLine(BakeryBusiness shop,int place)
        {
            if (shop.Hours!=ShopHours.Open && !Gathering(shop) || (uint)place>=Places) return -1;
            bool leaving=shop.Customer==BuyerStep.Leaving;
            int front=shop.Completed+(leaving || shop.Customer==BuyerStep.None ? 0 : 1);
            int visit=front+place;
            if (visit>=shop.Guests || BakeryBusiness.DoorTime(visit)>shop.Elapsed) return -1;
            for (int seen=Math.Max(0,leaving ? shop.Completed-1 : shop.Completed);seen<visit;seen++)
                if (BakeryBusiness.KindAt(seen)==BakeryBusiness.KindAt(visit)) return -1;
            return visit;
        }

        // One day of light: cream in the morning, plain at noon, amber before closing and a rose
        // dusk after it. The oven becomes the bright place in the evening.
        static readonly float[] Hours={ 0,.25f,.40f,.62f,.86f,1 };
        static readonly float[,] Tint={
            { 1.03f,1.00f,.945f,1 }, { 1.03f,1.00f,.945f,1 }, { 1,1,1,1 },
            { 1,1,1,1 }, { 1.05f,.965f,.87f,1.16f }, { .95f,.875f,.895f,1.32f } };
        public static float Daylight(float day,int channel)
        {
            day=Math.Min(1,Math.Max(0,day));
            int i=1;
            while (Hours[i]<day) i++;
            float t=(day-Hours[i-1])/(Hours[i]-Hours[i-1]);
            t=t*t*(3-2*t);
            return Tint[i-1,channel]+(Tint[i,channel]-Tint[i-1,channel])*t;
        }

        // Height of a loaf that has just landed, t from 0 to 1. Width and depth take the rest of
        // the volume.
        public static float Landing(float t)
        {
            if (t<=0) return .86f;
            if (t>=1) return 1;
            return t<.45f ? .86f+.21f*Smooth(t/.45f) : 1.07f-.07f*Smooth((t-.45f)/.55f);
        }
        public static float Spread(float height) => 1/(float)Math.Sqrt(height);
        static float Smooth(float t) => t*t*(3-2*t);
    }

    // Golden trays climb a five-note scale. An ordinary tray steps down one note and costs
    // nothing else. A new day starts at the first note.
    public sealed class GoldenStreak
    {
        static readonly float[] Notes={ 1,1.122f,1.26f,1.498f,1.682f,2 };
        int day,step;
        public int Row { get; private set; }
        public float Next(int today) => Notes[today==day ? step : 0];
        // A row belongs to one day of one shop. The count of yesterday, or of the shop that was
        // open before, is gone from the first moment and not only with the next tray.
        public void Begin(int today) { day=today; step=Row=0; }
        public void Follow(int today) { if (today!=day) Begin(today); }
        public void Take(bool golden,int today)
        {
            Follow(today);
            Row=golden ? Row+1 : 0;
            step=golden ? Math.Min(step+1,Notes.Length-1) : Math.Max(0,step-1);
        }
    }
}
