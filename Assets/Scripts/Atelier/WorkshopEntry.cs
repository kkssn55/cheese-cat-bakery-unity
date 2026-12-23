using System;
using UnityEngine;

namespace CheeseCat.Atelier
{
    [DisallowMultipleComponent]
    public sealed partial class WorkshopEntry : MonoBehaviour
    {
        [SerializeField] Camera lens;
        [SerializeField, HideInInspector] WorkshopArt art;
        ShopHud hud;
        ShopSound sound;
        bool paused, audible;
        bool isolated = false;
        Rect testSafe;

        float ShopDensity
        {
            get
            {
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
                if (profileDpi>0) return profileDpi/160f;
#endif
                return Screen.dpi/160f;
            }
        }

#if UNITY_EDITOR
        public void BindArt(bool forBuild = false) => art = WorkshopArt.Load(forBuild ? transform : null);
#endif
        public Rect Safe
        {
            get
            {
                // Only the verification player sets this: its window has no cutouts of its own.
                if (testSafe.width > 0) return testSafe;
                var safe = Screen.safeArea;
                return safe.width > 0 && safe.height > 0 ? safe : new Rect(0,0,Screen.width,Screen.height);
            }
        }

        void Awake()
        {
#if UNITY_EDITOR
            BindArt();
#endif
            Application.targetFrameRate = 60;
            QualitySettings.antiAliasing = 2;
            sound = new ShopSound(gameObject);
            ConfigureCheck();
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
            if (isolated)
            {
                hud = new ShopHud(transform,art,() => SetOpen(true),() => SetOpen(false));
                PrepareHistoryProbe();
            }
            else
#endif
                hud = new ShopHud(transform,art);
            hud.Fit(Safe,Screen.width,Screen.height,ShopDensity);
            audible = !isolated && FeedbackSettings.Read(PlayerPrefs.GetInt(FeedbackSettings.SoundKey,1));
            PrepareBakery();
        }

        // Compiled only into the standalone verification player.
        partial void ConfigureCheck();

        void Tone(float pitch)
        {
            if (audible) sound.Play(pitch);
        }

        void Ring(float pitch,float volume)
        {
            if (audible) sound.Play(pitch,volume);
        }

        void ToggleSound()
        {
            audible = !audible;
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
            if (isolated) feedback.Sound = audible;
#endif
            if (!isolated)
            {
                PlayerPrefs.SetInt(FeedbackSettings.SoundKey,FeedbackSettings.Store(audible));
                PlayerPrefs.Save();
            }
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
            if (isolated) hud.SoundLabel(audible);
#endif
            Tone(1.26f);
        }

        void Update()
        {
            if (!paused && !isolated) PlayBakery(Time.deltaTime);
        }

        void OnApplicationPause(bool background)
        {
            if (paused==background) return;
            if (background)
            {
                bakeryInput?.Release();
                if (managing) StoreShop();
            }
            paused=background;
            if (!paused && managing) ResumeShop();
        }

        void OnApplicationQuit()
        {
            if (managing && !paused) StoreShop();
        }

        void OnDestroy()
        {
            hud?.Dispose();
            sound?.Dispose();
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
            view?.Dispose();
#endif
            bakery?.Dispose();
        }
    }
}
