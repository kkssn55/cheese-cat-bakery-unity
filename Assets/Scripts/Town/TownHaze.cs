using UnityEngine;

namespace CheeseCat.Atelier
{
    // Beyond the island the picture blurs and gives way to a wash of the approved town picture.
    // TownPaint writes into alpha where the picture stays sharp; this draws under every HUD and
    // takes no input.
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class TownHaze : MonoBehaviour
    {
        // How much of the fog colour tints the wash.
        public const float Tint = .4f;
        // The blur works on a half-size copy shrunk to a twelfth of the screen and grown back.
        static readonly int[] Shrink = { 2, 4, 8, 12 };
        static readonly int BlurId = Shader.PropertyToID("_TownBlur");
        static readonly int DayId = Shader.PropertyToID("_TownMistDay");
        static readonly int NightId = Shader.PropertyToID("_TownMistNight");
        static readonly int MistId = Shader.PropertyToID("_TownMist");
        static readonly int DuskId = Shader.PropertyToID("_TownDusk");
        Material material;
        RenderTexture day, night, blur;
        Camera lens;
        Vector3 seenAt;
        float seenSize, seenNight = -1;
        bool stale = true;

        public float Night { get; set; }
        // The player check reads the scene and its clear mask as they are before the fog.
        public bool Bypass { get; set; }
        // Times the blur was drawn again. A still camera reuses the last one.
        public int Blurs { get; private set; }

        public void Use(Shader shader, Texture2D dayPicture, Texture2D nightPicture)
        {
            lens = GetComponent<Camera>();
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            day = Wash(dayPicture);
            night = Wash(nightPicture);
        }

        // Anything that moves in the town calls this, so that the blur follows it.
        public void Touch() => stale = true;

        static RenderTexture Sheet(int width, int height)
        {
            var sheet = new RenderTexture(Mathf.Max(1, width), Mathf.Max(1, height), 0, RenderTextureFormat.ARGB32)
            {
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            sheet.Create();
            return sheet;
        }

        // The picture shrunk until only its colours are left, then grown back smoothly.
        RenderTexture Wash(Texture2D picture)
        {
            int[] widths = { 256, 64, 16, 32, 64, 128 };
            RenderTexture last = null;
            Texture from = picture;
            for (int i = 0; i < widths.Length; i++)
            {
                var next = i == widths.Length - 1 ? Sheet(widths[i], widths[i] * 9 / 16)
                    : RenderTexture.GetTemporary(widths[i], widths[i] * 9 / 16, 0, RenderTextureFormat.ARGB32);
                next.filterMode = FilterMode.Bilinear;
                next.wrapMode = TextureWrapMode.Clamp;
                Graphics.Blit(from, next, material, i < 3 ? 0 : 1);
                if (last) RenderTexture.ReleaseTemporary(last);
                last = next;
                from = next;
            }
            return last;
        }

        void Soften(RenderTexture source)
        {
            int width = source.width, height = source.height;
            if (!blur || blur.width != Mathf.Max(1, width / 2) || blur.height != Mathf.Max(1, height / 2))
            {
                if (blur) blur.Release();
                blur = Sheet(width / 2, height / 2);
            }
            var steps = new RenderTexture[Shrink.Length];
            Texture from = source;
            for (int i = 0; i < Shrink.Length; i++)
            {
                steps[i] = i == 0 ? blur : RenderTexture.GetTemporary(Mathf.Max(1, width / Shrink[i]), Mathf.Max(1, height / Shrink[i]), 0, RenderTextureFormat.ARGB32);
                steps[i].filterMode = FilterMode.Bilinear;
                steps[i].wrapMode = TextureWrapMode.Clamp;
                Graphics.Blit(from, steps[i], material, 0);
                from = steps[i];
            }
            // Grow back through the same sizes. The half-size sheet is read and written in turn.
            for (int i = Shrink.Length - 1; i > 1; i--) Graphics.Blit(steps[i], steps[i - 1], material, 1);
            var half = RenderTexture.GetTemporary(blur.width, blur.height, 0, RenderTextureFormat.ARGB32);
            half.filterMode = FilterMode.Bilinear;
            Graphics.Blit(steps[1], half, material, 1);
            Graphics.Blit(half, blur);
            RenderTexture.ReleaseTemporary(half);
            for (int i = 1; i < steps.Length; i++) RenderTexture.ReleaseTemporary(steps[i]);
            Blurs++;
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!material || Bypass)
            {
                Graphics.Blit(source, destination);
                return;
            }
            var at = lens.transform.position;
            if (stale || !blur || at != seenAt || lens.orthographicSize != seenSize || Night != seenNight
                || blur.width != Mathf.Max(1, source.width / 2) || blur.height != Mathf.Max(1, source.height / 2))
            {
                Soften(source);
                seenAt = at;
                seenSize = lens.orthographicSize;
                seenNight = Night;
                stale = false;
            }
            var mist = Color.Lerp(TownStage.FogDay, TownStage.FogNight, Night);
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) mist = mist.linear;
            material.SetTexture(BlurId, blur);
            material.SetTexture(DayId, day);
            material.SetTexture(NightId, night);
            material.SetVector(MistId, new Vector4(mist.r, mist.g, mist.b, Tint));
            material.SetFloat(DuskId, Night);
            Graphics.Blit(source, destination, material, 2);
        }

        void OnDestroy()
        {
            foreach (var sheet in new[] { day, night, blur })
                if (sheet)
                {
                    sheet.Release();
                    Destroy(sheet);
                }
            if (material) Destroy(material);
        }
    }
}
