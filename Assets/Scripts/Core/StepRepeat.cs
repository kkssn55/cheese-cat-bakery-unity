using System;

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

    // Same place, different page. A quote and an irreversible purchase
    // can share screen space. Do not count the tail of a double tap twice.
    public readonly struct PurchaseTap
    {
        public const double Delay=.32;
        readonly double shown;
        readonly float x,y;
        readonly bool valid;

        public PurchaseTap(double shown,float x,float y)
        {
            this.shown=shown;
            this.x=x;
            this.y=y;
            valid=true;
        }

        // Drawing a new sheet can stall for a frame. The customer
        // hasn't had a chance to see the price during that interval.
        public PurchaseTap ShownAt(double time)
            => valid && time>shown ? new PurchaseTap(time,x,y) : this;

        // Unity polls presses at frame boundaries. A down event queued
        // during a long frame could have arrived after the previous poll.
        // Accept a purchase only after one unambiguous pause.
        public bool Repeats(double pressed,float x,float y,float radius,double frameSeconds=0)
        {
            if (!valid || !(pressed>=shown && pressed-Math.Max(0,frameSeconds)<shown+Delay) || !(radius>0))
                return false;
            float dx=x-this.x,dy=y-this.y;
            return dx*dx+dy*dy<=radius*radius;
        }
    }
}
