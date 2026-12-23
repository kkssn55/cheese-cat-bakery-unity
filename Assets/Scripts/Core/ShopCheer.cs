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

        // Who is drawn in line: the visitors who stand there by the rules of the shop.
        public const int Places=BakeryBusiness.LinePlaces;
        // The first morning of a new shop: its first two guests are in line before the door opens,
        // so whoever starts the game meets them without a tap. They are the ones who are due at
        // once, and the clock still waits for the owner.
        public static bool Gathering(BakeryBusiness shop) => shop.Day==1 && shop.Hours==ShopHours.Preparing;
        public static int InLine(BakeryBusiness shop,int place)
        {
            if (!Gathering(shop)) return shop.InLine(place);
            return (uint)place<Places ? place : -1;
        }

        // What somebody in line does with a wait: the ears sink with every second, sighs come, from
        // the middle on they step from paw to paw in longer and longer bouts, and near the end they look at
        // the door. Bread they came for lifts the ears and turns the head to the shelf.
        public struct Fidget
        {
            // mood -1 to 1 and nod in degrees as the rig takes them, pace of the steps on the spot, and how
            // far the head turns: to the shelf above 0, to the door below.
            public float mood, nod, pace, look;
        }
        public const float Tired=.5f, NearlyGone=.75f;
        static float Rise(float t) => Smooth(Math.Min(1,Math.Max(0,t)));
        // time runs differently for every look, so a line never moves as one. still: a posture without
        // any repeated movement.
        public static Fidget Waiting(float weary,float hope,float time,bool still)
        {
            float worn=Rise((weary-.12f)/.8f), bout=(float)Math.Sin(time*1.35f), sigh=(float)Math.Max(0,Math.Sin(time*.9f+1));
            var f=new Fidget { mood=-.95f*worn+.55f*hope*(1-worn), nod=13*worn };
            if (still) return f;
            f.nod+=8*worn*sigh*sigh*sigh;
            f.pace=weary<Tired ? 0 : .22f*Rise((bout-1+3.2f*(weary-Tired))/.5f);
            float glance=(float)Math.Sin(time*.8f+2);
            // One gives way to the other, so the head never jumps.
            float leaving=Rise((weary-NearlyGone)/.1f);
            f.look=hope*(1-leaving)*Rise((glance+.2f)/.4f)-leaving*Rise((glance-.1f)/.3f);
            return f;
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
