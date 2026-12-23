#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using UnityEngine;

namespace CheeseCat.Atelier
{
    // Keep the previous service fixtures running for save, motion and art regressions.
    // None of these controls or their old PlayerPrefs writes belong to a live session.
    public sealed partial class WorkshopEntry
    {
        const string Key = "cheesecat.atelier.v1";
        readonly BakerPath path = new BakerPath();
        OvenDay day;
        BakehouseView view;
        CounterScene counter;
        ShopControls input;
        readonly FeedbackRouter feedback = new FeedbackRouter();
        float clock, opening, partialMs;
        bool inside, buzzing;

        void PrepareHistoryProbe()
        {
            hud.Connect(Act,Tomorrow,ToggleSound,ToggleHaptics);
            day=new OvenDay();
            PrepareLessons();
            PrepareInvest();
            feedback.Sound=false;
            feedback.Haptics=false;
            hud.SoundLabel(false);
            hud.HapticsLabel(false);
        }

        void Save() { } // Never replace historical player progress with a fixture.
        // Offline regression fixture only. No button, save access or runtime transition.
        void StartHistoryProbe()
        {
            Need(isolated,"Only the verification player can inspect historical shifts");
            managing = false;
            bakeryInput.Release();
            bakery.Root.gameObject.SetActive(false);
            if (view == null)
            {
                view = new BakehouseView(art,transform,lens);
                counter = new CounterScene(view,art.loaves);
                input = new ShopControls(view,path,Request);
            }
            view.Root.gameObject.SetActive(true);
            PracticeMotion(LessMotion);
            view.Frame(0,Safe,Screen.width,Screen.height);
            view.Pose.Play("Wave",0,0);
            view.Illuminate(0,false);
            clock=opening=0;
            hud.Challenge();
            ShowLessons();
        }

        partial void PracticeMotion(bool calm)
        {
            if (counter != null) counter.Calm = calm;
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
        void Tick(float dt, Vector2 axes)
        {
            clock += dt;
            hud.Fit(Safe,Screen.width,Screen.height,Screen.dpi/160);
            opening = Mathf.MoveTowards(opening,inside ? 1 : 0,dt / .64f);
            view.Frame(opening,Safe,Screen.width,Screen.height);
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
    }
}
#endif
