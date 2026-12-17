using UnityEngine;

namespace CheeseCat.Atelier
{
    [DisallowMultipleComponent]
    public sealed partial class WorkshopEntry : MonoBehaviour
    {
        [SerializeField] Camera lens;
        [SerializeField, HideInInspector] WorkshopArt art;
        BakehouseView view;
        readonly BakerPath path = new BakerPath();
        ShopControls input;
        ShopHud hud;
        float clock, opening;
        bool inside;

        void SetOpen(bool value)
        {
            inside = value;
            path.Stop();
            input.Release();
            view.Guest(value ? 0 : -1);
            hud.Show(value);
        }

#if UNITY_EDITOR
        public void BindArt() => art = WorkshopArt.Load();
#endif
        public Rect Safe
        {
            get
            {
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
            view = new BakehouseView(art, transform, lens);
            view.Frame(0, Safe, Screen.width, Screen.height);
            view.Pose.Play("Wave", 0, 0);
            view.Illuminate(0, false);
            input = new ShopControls(view,path,path.Approach);
            hud = new ShopHud(transform,art,() => SetOpen(true),() => SetOpen(false));
            hud.Fit(Safe,Screen.width,Screen.height,Screen.dpi/160);
        }

        void Update()
        {
            float dt = Mathf.Min(.05f,Time.deltaTime);
            clock += dt;
            hud.Fit(Safe,Screen.width,Screen.height,Screen.dpi/160);
            opening = Mathf.MoveTowards(opening,inside ? 1 : 0,dt / .64f);
            view.Frame(opening,Safe,Screen.width,Screen.height);
            if (Input.GetKeyDown(KeyCode.Escape) && inside) SetOpen(false);
            if (inside)
            {
                var axes = input.Read(Safe,hud.Contains);
                path.Advance(dt,axes.x,axes.y);
                PositionBaker();
                view.Pose.Play(path.Moving ? "Walk" : "Idle", path.Moving ? path.StepTime : clock, dt);
            }
            else
            {
                float second = clock % 8;
                view.Baker.SetPositionAndRotation(BakehouseView.World(0,.006f,1.22f),Quaternion.Euler(0,7,0));
                view.Pose.Play(second < 2 ? "Wave" : "Idle",second < 2 ? second : second-2,dt);
            }
            view.Illuminate(clock,false);
        }

        void PositionBaker()
        {
            float y = Mathf.Lerp(.006f,.021f,Mathf.InverseLerp(1.42f,1.64f,path.Z));
            view.Baker.SetPositionAndRotation(BakehouseView.World(path.X,y,path.Z),Quaternion.Euler(0,-path.Yaw,0));
        }

        void OnDestroy() => view?.Dispose();
    }
}
