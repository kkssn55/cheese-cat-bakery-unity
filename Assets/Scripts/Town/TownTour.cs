using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CheeseCat.Atelier
{
    // Checklist 4-8 asks for the frame time on a low-end device, and the cost of the fog on its own.
    // Until the shop has a door to the town, this is the way to take that measure:
    //   desktop, iOS (Xcode scheme argument)   -town-pace
    //   Android   adb shell am start -n <application id>/com.unity3d.player.UnityPlayerActivity --es town pace
    // The game then opens the town and sweeps the camera across the island at three zooms. Each zoom
    // is played three times: as the game plays it, with the full meshes, and without the fog pass.
    // The frame times of every stretch go to the log and to town-pace.txt in the game's data folder.
    // The tour measures; it passes nothing.
    public sealed partial class TownEntry
    {
        public const string PaceFlag = "-town-pace", PaceOnceFlag = "-town-pace-once";
        public const string PaceFile = "town-pace.txt";
        // Each stretch: a moment to settle, then at least this long and this many frames.
        public const float PaceSettle = .5f, PaceSeconds = 3;
        public const int PaceFrames = 45, PaceStretches = 9;
        static bool paceAsked, paceOnce;
        bool pacing;

        static bool PaceWanted()
        {
            try
            {
                var asked = Environment.GetCommandLineArgs();
                paceOnce = asked.Contains(PaceOnceFlag);
                if (paceOnce || asked.Contains(PaceFlag)) return true;
#if UNITY_ANDROID && !UNITY_EDITOR
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                    return intent != null && intent.Call<string>("getStringExtra", "town") == "pace";
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("Town pace request could not be read: " + e.Message);
            }
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void RoutePace()
        {
            paceAsked = PaceWanted();
            if (!paceAsked) return;
            if (SceneManager.GetActiveScene().name != SceneName)
            {
                SceneManager.LoadScene(SceneName);
                return;
            }
            var entry = FindObjectOfType<TownEntry>();
            if (entry) entry.BeginPace();
        }

        void BeginPace()
        {
            if (pacing || isolated) return;
            pacing = true;
            Application.runInBackground = true;
            StartCoroutine(Pace());
        }

        IEnumerator Pace()
        {
            var pace = new TownPace();
            var report = new StringBuilder();
            string screen = Screen.width + "x" + Screen.height;
            string head = $"Town pace {screen} device={SystemInfo.deviceModel} graphics={SystemInfo.graphicsDeviceName} " +
                $"api={SystemInfo.graphicsDeviceType} rate={Application.targetFrameRate} budget={TownDetail.Budget:F1}px " +
                $"limit={TownPace.LimitMilliseconds:F1}ms";
            Debug.Log(head);
            report.AppendLine(head);
            float[] zooms = { TownPlan.ZoomMin, TownCamera.HomeZoom, TownPlan.ZoomMax };
            int stretches = 0;
            foreach (float zoom in zooms)
                for (int pass = 0; pass < 3; pass++)
                {
                    // 0 as the game plays it, 1 with the full meshes, 2 without the fog pass.
                    stage.Full = pass == 1;
                    haze.enabled = pass != 2;
                    haze.Touch();
                    pace.Clear();
                    float started = Time.realtimeSinceStartup;
                    for (;;)
                    {
                        // Across the middle of the town and out to both sides, once per stretch.
                        float now = Time.realtimeSinceStartup - started;
                        float turn = now / (PaceSettle + PaceSeconds) * 2 * Mathf.PI;
                        TownMap.FromView(TownCamera.RadiusA * .7f * Mathf.Sin(turn), TownCamera.RadiusB * .5f * Mathf.Sin(2 * turn),
                            out float dx, out float dz);
                        view.Place(TownPlan.IsleX + dx, TownPlan.IsleZ + dz, zoom);
                        yield return null;
                        if (now < PaceSettle) continue;
                        pace.Add(Time.unscaledDeltaTime);
                        if (now >= PaceSettle + PaceSeconds && pace.Count >= PaceFrames) break;
                    }
                    string line = $"Town pace {screen} zoom={zoom:F2} meshes={(pass == 1 ? "full" : "lighter")} " +
                        $"fog={(pass == 2 ? "off" : "on")} town-triangles={stage.Shown} lighter-pieces={stage.Lightened} " +
                        $"frames={pace.Count} mean={pace.Mean * 1000:F1}ms p95={pace.Percentile(.95f) * 1000:F1}ms " +
                        $"worst={pace.Worst * 1000:F1}ms within={(pace.Within ? "yes" : "no")}";
                    Debug.Log(line);
                    report.AppendLine(line);
                    stretches++;
                }
            stage.Full = false;
            haze.enabled = true;
            haze.Touch();
            view.Home();
            pacing = false;

            string file = Path.Combine(Application.persistentDataPath, PaceFile);
            try
            {
                File.WriteAllText(file, report.ToString());
            }
            catch (Exception e)
            {
                file = "not written: " + e.Message;
            }
            Debug.Log($"Town pace complete {screen} stretches {stretches} file {file}");
            if (paceOnce) Application.Quit(stretches == PaceStretches ? 0 : 1);
        }
    }
}
