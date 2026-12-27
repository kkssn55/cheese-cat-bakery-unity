namespace CheeseCat
{
    // No catch-up ticks. If rendering stalls for a second, move a single
    // notch, never the whole track. Only the preview responds to a hold.
    public struct StepRepeat
    {
        public const float Delay=.42f, Interval=.165f;
        float next;
        public bool Repeated => next>0;

        public bool Tick(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) ||
                seconds < (Repeated ? next : Delay)) return false;
            next=seconds+Interval;
            return true;
        }
    }
}
