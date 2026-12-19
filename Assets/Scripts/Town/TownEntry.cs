using UnityEngine;

namespace CheeseCat.Atelier
{
    // The town scene: a top view of the island, a camera that drags and pinches inside a boundary,
    // and fog beyond the island. Nothing is saved here and the shop's save is not touched.
    [DisallowMultipleComponent]
    public sealed partial class TownEntry : MonoBehaviour
    {
        public const string SceneName = "Town";
        // Until a native bridge reads the OS setting (the same gap as haptics), reduce motion is this key.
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
            view.Motion(!isolated && PlayerPrefs.GetInt(ReducedKey, 0) != 0);
            Fit();
            view.Home();
            Show();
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
