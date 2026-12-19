using UnityEngine;

namespace CheeseCat.Atelier
{
    // The town scene: a top view of the island, a camera that drags and pinches inside a boundary,
    // and fog beyond the island. Nothing is saved here and the shop's save is not touched.
    [DisallowMultipleComponent]
    public sealed partial class TownEntry : MonoBehaviour
    {
        public const string SceneName = "Town";
        // Reduce motion follows the device's own setting (SystemMotion). This key is the player's own
        // switch on top of it, for when a settings screen exists.
        public const string ReducedKey = "cheesecat.motion.reduced";
        [SerializeField] Camera lens;
        [SerializeField, HideInInspector] TownArt art;
        readonly TownCamera view = new TownCamera();
        TownStage stage;
        TownControls input;
        TownHaze haze;
        bool isolated = false;
        Rect testSafe;

        public TownCamera View => view;
        public TownStage Stage => stage;
        public TownHaze Haze => haze;

#if UNITY_EDITOR
        public void BindArt() => art = TownArt.Load();
#endif
        public Rect Safe
        {
            get
            {
                if (isolated) return testSafe;
                var safe = Screen.safeArea;
                return safe.width > 0 && safe.height > 0 ? safe : new Rect(0, 0, Screen.width, Screen.height);
            }
        }

        void Awake()
        {
#if UNITY_EDITOR
            BindArt();
#endif
            Application.targetFrameRate = 60;
            QualitySettings.antiAliasing = 2;
            stage = new TownStage(art, transform, lens);
            haze = lens.gameObject.AddComponent<TownHaze>();
            haze.Use(art.haze, art.day, art.night);
            input = new TownControls(view);
            ConfigureCheck();
            Calm();
            Fit();
            view.Home();
            Show();
            if (paceAsked) BeginPace();
        }

        // The device's setting can change while the game is away, so it is asked again on every return.
        void Calm()
        {
            view.Motion(!isolated && SystemMotion.Wanted(SystemMotion.Reduced(), PlayerPrefs.GetInt(ReducedKey, 0) != 0));
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus && stage != null && !isolated) Calm();
        }

        // Compiled only into the standalone verification player.
        partial void ConfigureCheck();

        public void SetNight(bool on)
        {
            stage.SetNight(on ? 1 : 0);
            haze.Night = stage.Night;
        }

        void Fit()
        {
            var safe = Safe;
            view.Screen(Screen.width, Screen.height, safe.center.x, Screen.height - safe.center.y);
        }

        void Show() => stage.Frame(view, Screen.width, Screen.height, Safe);

        void Update()
        {
            if (isolated) return;
            Fit();
            float dt = Time.unscaledDeltaTime;
            input.Poll(dt);
            view.Advance(dt);
            Show();
        }

        void OnDestroy()
        {
            stage?.Dispose();
        }
    }
}
