using UnityEngine;

namespace CheeseCat.Atelier
{
    // A short, original bell tone, reused at different pitches. No audio bundle at startup.
    // Until licensed clips arrive (docs/design-direction.md 8-1), every feedback cue is this bell
    // at the cue's pitch and volume. Platform haptics wait for the native bridge (gap A), so a
    // pulse is accepted and dropped here; FeedbackRouter already honours the haptics setting.
    sealed class ShopSound : IFeedbackOutput
    {
        const int Rate = 24000;
        // Pitch belongs to the source, so cues raised in the same frame (a sale that ends the
        // round) each take their own voice instead of retuning the one still ringing.
        readonly AudioSource[] voices = new AudioSource[6];
        int next;
        AudioClip bell;

        public ShopSound(GameObject host)
        {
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

        public void Play(float pitch, float volume = .28f)
        {
            if (volume <= 0) return;
            if (!bell)
            {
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
            }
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
