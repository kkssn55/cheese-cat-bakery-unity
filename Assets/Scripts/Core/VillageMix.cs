using System;

namespace CheeseCat
{
    // Device preferences. No gameplay or offline clock is involved in this envelope.
    public sealed class VillageMix
    {
        public const int DefaultPercent=30;
        public const string VolumeKey="cheesecat.village.music.percent";
        public const string MuteKey="cheesecat.village.music.mute";
        public int Percent { get; private set; }
        public bool Muted { get; private set; }
        public bool Audible => !Muted && Percent>0;
        public float Gain { get; private set; }
        public bool NeedsVoice => target>0 || Gain>0;

        bool listening;
        float from, target, elapsed, duration;

        public VillageMix(int percent=DefaultPercent,bool muted=false)
        {
            Percent=percent>=0 && percent<=100 && percent%10==0 ? percent : DefaultPercent;
            Muted=muted;
        }

        public void Quieter() => Percent=Math.Max(0,Percent-10);
        public void Louder() => Percent=Math.Min(100,Percent+10);
        public void ToggleMute() => Muted=!Muted;

        public void Advance(bool inVillage,bool master,float seconds)
        {
            float dial=Percent*.01f;
            float next=inVillage && master && Audible ? dial*dial : 0;
            if (next!=target)
            {
                // Reversing a transition starts at the actual level now. Changing
                // between the overview and the walk never restarts the envelope.
                from=Gain;
                target=next;
                elapsed=0;
                duration=listening==inVillage ? .14f : .65f;
            }
            listening=inVillage;
            if (Gain==target || !(seconds>0) || float.IsInfinity(seconds)) return;
            elapsed+=Math.Min(.1f,seconds);
            if (elapsed>=duration) { Gain=target; return; }
            float u=elapsed/duration;
            Gain=from+(target-from)*u*u*(3-2*u);
        }

        public void Suspend()
        {
            listening=false;
            Gain=target=from=elapsed=duration=0;
        }
    }
}
