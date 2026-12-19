using System;

namespace CheeseCat
{
    // Frame times of one stretch of play. Checklist 4-8: in the 30 fps mode, 95 of 100 frames of a
    // low-end device must take no longer than 33.3 ms. This keeps and ranks the times; where they
    // were taken decides what they mean.
    public sealed class TownPace
    {
        public const float LimitMilliseconds = 1000f / 30;
        readonly float[] times;
        readonly float[] ranked;
        double sum;

        public int Count { get; private set; }
        public float Worst { get; private set; }
        public float Mean => Count == 0 ? 0 : (float)(sum / Count);

        public TownPace(int capacity = 4096)
        {
            times = new float[Math.Max(1, capacity)];
            ranked = new float[times.Length];
        }

        public void Clear()
        {
            Count = 0;
            Worst = 0;
            sum = 0;
        }

        // Seconds that one frame took. Frames past the capacity are not kept.
        public void Add(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0 || Count == times.Length) return;
            times[Count++] = seconds;
            sum += seconds;
            if (seconds > Worst) Worst = seconds;
        }

        // Nearest rank: the shortest kept time that this share of the frames did not exceed.
        public float Percentile(float share)
        {
            if (Count == 0) return 0;
            Array.Copy(times, ranked, Count);
            Array.Sort(ranked, 0, Count);
            if (float.IsNaN(share)) share = 1;
            int rank = (int)Math.Ceiling(Math.Min(1f, Math.Max(0f, share)) * Count);
            return ranked[Math.Min(Count, Math.Max(1, rank)) - 1];
        }

        // True when the 95th percentile keeps the 30 fps frame.
        public bool Within => Count > 0 && Percentile(.95f) * 1000 <= LimitMilliseconds;
    }
}
