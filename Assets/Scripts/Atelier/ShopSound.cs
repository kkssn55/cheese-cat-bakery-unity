using UnityEngine;

namespace CheeseCat.Atelier
{
    // Recorded cues in the order of WorkshopArt.sounds. Kenney CC0 through Upgrade,
    // original interaction sounds from Sound for Cheese. See docs/audio-sources.md.
    public enum Foley { Coins, Flour, Milk, Egg, Dough, Oven, Plate, Page, Goal, Reward, Upgrade, Meow, Purring }

    // Taps and the oven rush use a short, original bell tone, reused at different pitches: every
    // feedback cue is this bell at the cue's pitch and volume. Platform haptics wait for the native bridge (gap A), so a
    // pulse is accepted and dropped here; FeedbackRouter already honours the haptics setting.
    sealed class ShopSound : IFeedbackOutput
    {
        const int Rate = 24000;
        // Pitch belongs to the source, so cues raised in the same frame (a sale that ends the
        // round) each take their own voice instead of retuning the one still ringing.
        readonly AudioSource[] voices = new AudioSource[3];
        int next;
        readonly AudioClip[] foley;
        readonly AudioClip bell;

        public ShopSound(GameObject host, AudioClip[] foley)
        {
            // Synthesize once during setup so even the first press only schedules playback.
            var pcm = new float[Rate / 2];
            for (int i = 0; i < pcm.Length; i++)
            {
                float t = (float)i / Rate;
                float phase = t * Mathf.PI * 2 * 523.25f;
                pcm[i] = Mathf.Min(1,t*185) * Mathf.Exp(-12*t) * Mathf.Min(1,(.5f-t)*20)
                    * (.68f*Mathf.Sin(phase) + .22f*Mathf.Sin(2.01f*phase) + .1f*Mathf.Sin(3.85f*phase));
            }
            bell = AudioClip.Create("Porcelain",pcm.Length,1,Rate,false);
            bell.SetData(pcm,0);
            this.foley = foley;
            for (int i = 0; i < voices.Length; i++)
            {
                var source = host.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
                voices[i] = source;
            }
        }

        void IFeedbackOutput.Sound(CueStyle style) => Play(style.Pitch, style.Volume);
        void IFeedbackOutput.Haptic(Pulse pulse) { }

        // The same coin or plate a little higher or lower each time does not wear out.
        public void Play(Foley cue)
        {
            var source = voices[next];
            next = (next + 1) % voices.Length;
            source.pitch = cue >= Foley.Goal ? 1 : 1 + .035f * (++takes * 2 % 5 - 2);
            source.PlayOneShot(foley[(int)cue]);
        }
        int takes;

        public void Play(float pitch, float volume = .28f)
        {
            if (volume <= 0) return;
            var source = voices[next];
            next = (next + 1) % voices.Length;
            source.pitch = pitch;
            source.PlayOneShot(bell,volume);
        }

        public void Dispose()
        {
            if (bell) Object.Destroy(bell);
        }
    }
}
