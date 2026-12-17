using UnityEngine;

namespace CheeseCat.Atelier
{
    // A short, original bell tone, reused at different pitches. No audio bundle at startup.
    sealed class ShopSound
    {
        const int Rate = 24000;
        readonly AudioSource source;
        AudioClip bell;

        public ShopSound(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
        }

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
            source.pitch = pitch;
            source.PlayOneShot(bell,volume);
        }

        public void Dispose()
        {
            if (bell) Object.Destroy(bell);
        }
    }
}
