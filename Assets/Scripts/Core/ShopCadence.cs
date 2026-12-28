namespace CheeseCat
{
    // Give the HUD an extra input/render opportunity between expensive scene
    // renders. This never owns the simulation clock or changes the shop tick.
    public sealed class ShopCadence
    {
        int slowFrames, goodFrames, repeats;
        float sinceDraw;
        public bool Active { get; private set; }

        // ARGB32 + D24S8 per sample, plus colour resolve. An optional garden
        // needs another colour, and two standalone depth buffers for copying.
        public static bool Fits(int width,int height,int samples,bool garden)
        {
            if (width<1 || height<1 || samples<1 || samples>8) return false;
            long bytesPerPixel=samples*8+4+(garden ? samples*12+4 : 0);
            return (long)width*height<=80L*1024*1024/bytesPerPixel;
        }

        public void Reset()
        {
            Active=false;
            slowFrames=goodFrames=repeats=0;
            sinceDraw=0;
        }

        // true means the current, already rendered shop is still usable. A
        // changed ticket, sale, camera, frame size or layout always takes priority.
        public bool Present(float seconds,bool changed,bool pressed)
        {
            if (!(seconds>0) || seconds>.5f) { Reset();return false; }
            if (!Active)
            {
                // Don't allocate a screen texture on a smooth device or for
                // a one-off loading/GC stall.
                slowFrames=seconds>=.045f ? slowFrames+1 : 0;
                if (slowFrames>=4) Active=true;
                return false;
            }
            sinceDraw+=seconds;
            // Only one extra presentation, or two when a new contact lands
            // during the first one. Rapid input cannot starve locomotion.
            if (!changed && (repeats==0 || repeats==1 && pressed))
            {
                repeats++;
                return true;
            }
            // Compare a whole draw cycle, not just the fast UI presentation.
            goodFrames=sinceDraw<.038f ? goodFrames+1 : 0;
            sinceDraw=0;
            repeats=0;
            if (goodFrames>=12) Reset();
            return false;
        }
    }
}
