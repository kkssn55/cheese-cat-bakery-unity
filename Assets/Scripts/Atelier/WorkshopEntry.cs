using System;
using System.Collections;
using UnityEngine;

namespace CheeseCat.Atelier
{
    [DisallowMultipleComponent]
    public sealed partial class WorkshopEntry : MonoBehaviour
    {
        const string Key = "cheesecat.atelier.v1";
        [SerializeField] Camera lens;
        [SerializeField, HideInInspector] WorkshopArt art;
        readonly BakerPath path = new BakerPath();
        OvenDay day;
        BakehouseView view;
        CounterScene counter;
        ShopControls input;
        ShopHud hud;
        ShopSound sound;
        VillageMusic music;
        readonly FeedbackRouter feedback = new FeedbackRouter();
        float clock, opening, partialMs;
        bool inside, paused, audible, buzzing, preparing;
        bool isolated = false;
        Rect testSafe;

#if UNITY_EDITOR
        public void BindArt(bool forBuild = false) => art = WorkshopArt.Load(forBuild ? transform : null);
#endif
        public Rect Safe
        {
            get
            {
                if (isolated) return testSafe;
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
            sound = new ShopSound(gameObject,art.sounds);
            Func<double> noticeClock=null;
            ConfigureNoticeClock(ref noticeClock);
            hud = new ShopHud(transform,art,() => SetOpen(true),() => SetOpen(false),noticeClock);
            hud.TapSound=TouchFeedback;
            ConfigureCheck();
            music = new VillageMusic(gameObject,art.villageMusic,isolated);
            hud.Fit(Safe,Screen.width,Screen.height,Screen.dpi / 160);
            hud.Connect(Act,Tomorrow,ToggleSound,ToggleHaptics);
            day = LoadDay();
            PrepareLessons();
            PrepareInvest();
            audible = !isolated && FeedbackSettings.Read(PlayerPrefs.GetInt(FeedbackSettings.SoundKey,1));
            buzzing = !isolated && FeedbackSettings.Read(PlayerPrefs.GetInt(FeedbackSettings.HapticsKey,1));
            feedback.Sound = audible;
            feedback.Haptics = buzzing;
            hud.SoundLabel(audible);
            hud.HapticsLabel(buzzing);
            if (isolated) PrepareBakery();
            else StartCoroutine(OpenBakery());
        }

        // Let Unity present the illustrated cover before loading the shop
        // and building its scene. Never add a timed delay or advance a day
        // from a button event while its owner is still being restored.
        IEnumerator OpenBakery()
        {
            preparing=true;
            hud.PrepareCover();
            int frame=Time.frameCount;
            do { yield return null; } while (Time.frameCount==frame || paused);
            hud.Fit(Safe,Screen.width,Screen.height,Screen.dpi/160);
            PrepareBakery();
            preparing=false;
        }

        // Implemented only in the Linux verifier and the simulator review export.
        partial void ConfigureCheck();
        partial void ConfigureNoticeClock(ref Func<double> read);
        partial void AdvanceReviewTime(float dt);

        OvenDay LoadDay()
        {
            if (isolated || !PlayerPrefs.HasKey(Key)) return new OvenDay();
            try { return OvenDay.Restore(JsonUtility.FromJson<DaySave>(PlayerPrefs.GetString(Key)),path); }
            catch (ArgumentException) { return new OvenDay(); }
        }

        void Save()
        {
            if (!inside || isolated || day == null) return;
            PlayerPrefs.SetString(Key,JsonUtility.ToJson(day.Snapshot(path)));
            SaveLessons();
            PlayerPrefs.Save();
        }

        void Tone(float pitch)
        {
            if (audible) sound.Play(pitch);
        }
        void Tone(Foley cue)
        {
            if (audible) sound.Play(cue);
        }

        void ToggleSound()
        {
            audible = !audible;
            feedback.Sound = audible;
            if (!isolated)
            {
                PlayerPrefs.SetInt(FeedbackSettings.SoundKey,FeedbackSettings.Store(audible));
                PlayerPrefs.Save();
            }
            hud.SoundLabel(audible);
            Tone(1.26f);
        }

        // Mirrors the sound toggle. The tap answers with the same tone; device pulses stay
        // silent until the native bridge (gap A) exists, as ShopSound documents.
        void ToggleHaptics()
        {
            buzzing = !buzzing;
            feedback.Haptics = buzzing;
            if (!isolated)
            {
                PlayerPrefs.SetInt(FeedbackSettings.HapticsKey,FeedbackSettings.Store(buzzing));
                PlayerPrefs.Save();
            }
            hud.HapticsLabel(buzzing);
            Tone(1.26f);
        }

        void SetOpen(bool value)
        {
            if (inside == value) return;
            if (!value) Save();
            hud.CloseInvest();
            inside = value;
            path.Stop();
            input.Release();
            hud.Show(inside);
            if (inside)
            {
                Tone(1.5f);
                Draw(0);
            }
            else counter.Hide();
        }

        void Request(Station station)
        {
            if (inside && !paused && !day.Busy && !day.Settling && station != Station.None)
                path.Approach(station);
        }

        void Act()
        {
            if (day.Phase == Service.Baking && !day.CanFan && !day.CanTake) return;
            Request(day.Target);
        }

        // The receipt button starts the next 60-second round, or the next day after round three.
        // During the first settlement it opens the onboarding cards instead.
        void Tomorrow()
        {
            if (!inside || hud.Investing || HoldLessons() ||
                !(day.Phase == Service.Recess ? day.NextRound() : day.Tomorrow())) return;
            path.Restore(0,1.22f,0);
            partialMs = 0;
            Save();
            Tone(1.5f);
            Draw(0);
        }

        // The ledger pauses the business clock, including while walking in the
        // village. The music follows real foreground time and the final page.
        void LateUpdate()
        {
            if (preparing) return;
            DrawShift();
            DrawBehindPaper();
            // The deterministic still gallery measures the settled view, even
            // on a fast runner that advances several states in one frame.
            hud.TurnPage(Time.unscaledDeltaTime,isolated);
            if (backdrop) hud.CropBackdrop(backdrop);
            if (!paused) music?.Tick(managing && hud.MusicWanted,audible,Time.unscaledDeltaTime);
        }

        void Update()
        {
            if (paused || isolated || preparing) return;
            if (managing) { PlayBakery(Time.deltaTime); return; }
            if (Input.GetKeyDown(KeyCode.Escape) && inside)
            {
                // Esc leaves the investment card first, then the shop.
                if (hud.Investing) CloseInvest();
                else SetOpen(false);
            }
            else if (!hud.Typing && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
            {
                if (!inside) SetOpen(true);
                else if (day.Settling) Tomorrow();
                else Act();
            }
            var axes = Vector2.zero;
            if (inside && !day.Busy && !day.Settling) axes = input.Read(Safe,hud.Contains);
            else input.Release();
            Tick(Mathf.Min(.05f,Time.deltaTime),axes);
        }

        void Tick(float dt, Vector2 axes)
        {
            clock += dt;
            AdvanceReviewTime(dt);
            hud.Fit(Safe,Screen.width,Screen.height,Screen.dpi/160);
            opening = Mathf.MoveTowards(opening,inside ? 1 : 0,dt / .64f);
            view.Frame(opening,Safe,Screen.width,Screen.height,hud.PixelDensity);
            if (inside)
            {
                var before = day.Phase;
                partialMs += dt * 1000;
                int ms = (int)partialMs;
                partialMs -= ms;
                day.Advance(ms);
                bool used = false;
                if (!day.Busy && !day.Settling)
                {
                    var arrived = path.Advance(dt,axes.x,axes.y);
                    used = arrived != Station.None && day.Use(arrived);
                }
                // A round can end mid-walk. Stop there instead of freezing in a stride.
                else if (day.Settling && (path.Moving || path.Travelling)) path.Stop();
                // Grade, sale and round-end cues are raised by the same call that changed the day,
                // and played in this frame. They replace the generic step tone for that frame.
                bool cued = day.PendingCues.Count > 0;
                if (cued) feedback.Play(day.DrainCues(),sound);
                if (used || before != day.Phase)
                {
                    if (day.Busy) input.Release();
                    if (!cued)
                        Tone(day.Phase == Service.Thanks ? 2f : day.Phase == Service.Bread ? 1.68f :
                             day.Phase == Service.Baking ? .75f : used ? 1.12f : 1.33f);
                    Save();
                }
                Draw(dt);
            }
            else
            {
                float second = clock % 8;
                // Only the welcome pose moves. Keep the baker's face beside the name card and
                // stand in front of the counter, without changing the saved route in the shop.
                float x = 0;
                if (hud.ProfileRight > 0)
                {
                    float pixelsPerUnit = Screen.height / (2 * lens.orthographicSize);
                    x = Mathf.Max(0, (hud.ProfileRight - Safe.center.x) / pixelsPerUnit + 1.1f);
                }
                float z = 1.22f + .55f * Mathf.Clamp01(x);
                view.Baker.SetPositionAndRotation(BakehouseView.World(x,.006f,z),Quaternion.Euler(0,7,0));
                view.Pose.Play(second < 2 ? "Wave" : "Idle",second < 2 ? second : second-2,dt);
                view.Illuminate(clock,false);
                ShowLessons();
            }
        }

        void Draw(float dt)
        {
            float y = Mathf.Lerp(.006f,.021f,Mathf.InverseLerp(1.42f,1.64f,path.Z));
            view.Baker.SetPositionAndRotation(BakehouseView.World(path.X,y,path.Z),Quaternion.Euler(0,-path.Yaw,0));
            counter.Draw(day,path,clock,dt);
            hud.Display(day,view,clock);
            Lessons();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) InterruptInput();
        }

        void InterruptInput()
        {
            hud?.InterruptTouch();
            bakeryInput?.Release();
            bakery?.StopPanning();
            input?.Release();
            if (multi) ZoomRoom(0,default,default,true);
        }

        void OnApplicationPause(bool background)
        {
            if (paused == background) return;
            paused = background;
            if (background)
            {
                InterruptInput();
                ReleaseShift();
                ReleasePaper();
                music?.Suspend();
                StoreShop();
                if (!managing) Save();
            }
            else if (ResumeBakery(managing) && managing) hud.MainStore(readOnlyBook);
        }

        void OnApplicationQuit()
        {
            if (paused) return;
            StoreShop();
            if (!managing) Save();
        }

        void OnDestroy()
        {
            hud?.Dispose();
            sound?.Dispose();
            view?.Dispose();
            bakery?.Dispose();
        }
    }
}
