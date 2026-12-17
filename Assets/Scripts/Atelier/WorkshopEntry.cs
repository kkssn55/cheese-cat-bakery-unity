using UnityEngine;

namespace CheeseCat.Atelier
{
    [DisallowMultipleComponent]
    public sealed partial class WorkshopEntry : MonoBehaviour
    {
        [SerializeField] Camera lens;
        [SerializeField, HideInInspector] WorkshopArt art;
        BakehouseView view;
        float clock, opening;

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
        }

        void Update()
        {
            clock += Time.deltaTime;
            float second = clock % 8;
            view.Pose.Play(second < 2 ? "Wave" : "Idle", second < 2 ? second : second-2, Time.deltaTime);
            view.Frame(opening, Safe, Screen.width, Screen.height);
            view.Illuminate(clock, false);
        }

        void OnDestroy() => view?.Dispose();
    }
}
