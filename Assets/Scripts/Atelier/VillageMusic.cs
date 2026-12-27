using UnityEngine;

namespace CheeseCat.Atelier
{
    // One voice for the lifetime of Main. A book, a camera change, or a
    // foreground return must never create a second copy or seek to the intro.
    sealed class VillageMusic
    {
        readonly AudioSource voice;
        readonly bool isolated;
        bool started, parked;
        public readonly VillageMix Mix;

        public VillageMusic(GameObject host, AudioClip loop, bool isolated)
        {
            this.isolated=isolated;
            Mix=isolated ? new VillageMix() :
                new VillageMix(PlayerPrefs.GetInt(VillageMix.VolumeKey,VillageMix.DefaultPercent),
                    PlayerPrefs.GetInt(VillageMix.MuteKey,0)!=0);
            voice=host.AddComponent<AudioSource>();
            voice.playOnAwake=false;
            voice.loop=true;
            voice.spatialBlend=0;
            voice.priority=160;
            voice.volume=0;
            voice.clip=loop;
        }

        public void SaveSettings()
        {
            if (isolated) return;
            PlayerPrefs.SetInt(VillageMix.VolumeKey,Mix.Percent);
            PlayerPrefs.SetInt(VillageMix.MuteKey,Mix.Muted ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void Tick(bool village,bool master,float seconds)
        {
            Mix.Advance(village,master,seconds);
            if (!Mix.NeedsVoice) { Park(); return; }
            if (!started)
            {
                voice.Play();
                started=true;
            }
            else if (parked)
            {
                voice.UnPause();
                parked=false;
            }
            voice.volume=Mix.Gain;
        }

        void Park()
        {
            if (!started || parked) return;
            voice.volume=0;
            voice.Pause();
            parked=true;
        }

        public void Suspend()
        {
            Mix.Suspend();
            Park();
        }

#if UNITY_EDITOR || UNITY_STANDALONE_LINUX || BAKERY_SIMULATOR_REVIEW
        internal AudioSource Voice => voice;
#endif
    }
}
