#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CheeseCat.Atelier
{
    // Opt-in player smoke for the town, beside the shop's. It is excluded from the mobile apps, never
    // uses PlayerPrefs, and steers the camera through the same pointer handler as the game.
    public sealed partial class TownEntry
    {
        const string Flag = "-town-check";
        public const int Shots = 8;
        const float Step = 1f / 30;
        // Checklist 4-8: against the full meshes, the lighter ones may move a colour by more than
        // DetailStep of 255 on no more than DetailShare of the screen. The first run measured at most
        // 1.6 % at 640x360, where the pieces are smallest.
        const int DetailStep = 32;
        const float DetailShare = .05f;
        string captures;
        int shotCount;
        Texture2D frame, bare;
        RenderTexture sheet;
        float worstLens;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Route()
        {
            // The shop is the first scene of every build. The check asks for the town by name.
            if (Environment.GetCommandLineArgs().Contains(Flag) && SceneManager.GetActiveScene().name != SceneName)
                SceneManager.LoadScene(SceneName);
        }

        partial void ConfigureCheck()
        {
            if (!Environment.GetCommandLineArgs().Contains(Flag)) return;
            isolated = true;
            bool small = Screen.width == Acceptance.CompactWidth;
            float inset = small ? Acceptance.CompactCutout : Acceptance.WideCutout;
            testSafe = new Rect(inset, Acceptance.BottomInset, Screen.width - 2 * inset, Screen.height - Acceptance.BottomInset);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            captures = Environment.GetEnvironmentVariable("TOWN_FRAMES");
            Directory.CreateDirectory(captures);
        }

        static void Need(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        Vector2 Middle => new Vector2(testSafe.center.x, Screen.height - testSafe.center.y);

        Vector2 finger;

        // One finger lands, travels this far over this long, and stays down.
        void Pull(Vector2 from, Vector2 travel, float seconds)
        {
            int frames = Mathf.RoundToInt(seconds / Step);
            input.Feed(1, from, from, Step);
            for (int i = 1; i <= frames; i++)
            {
                finger = from + travel * i / frames;
                input.Feed(1, finger, finger, Step);
            }
        }

        // The finger rests where it is, still down.
        void Stay(float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / Step); i++) input.Feed(1, finger, finger, Step);
        }

        void Lift() => input.Feed(0, Vector2.zero, Vector2.zero, Step);

        float Rest(float seconds)
        {
            float peak = view.Over;
            for (int i = 0; i < Mathf.RoundToInt(seconds / Step); i++)
            {
                float before = view.Over;
                view.Advance(Step);
                Need(view.Over <= before + 1e-4f, "Camera swung back out");
                peak = Mathf.Max(peak, view.Over);
            }
            return peak;
        }

        void Reset(bool night)
        {
            Lift();
            SetNight(night);
            Fit();
            view.Home();
        }

        // The lens must show every ground point where the Core camera says it is.
        void CheckLens()
        {
            Show();
            for (int i = 0; i < TownPlan.PieceCount; i += 7)
            {
                var piece = TownPlan.Piece(i);
                var seen = lens.WorldToScreenPoint(TownStage.Scene(piece.X, piece.Y, piece.Z));
                view.Project(piece.X, piece.Y, piece.Z, out float px, out float py);
                float miss = Vector2.Distance(new Vector2(seen.x, Screen.height - seen.y), new Vector2(px, py));
                worstLens = Mathf.Max(worstLens, miss);
                Need(miss < .5f, $"Lens and camera disagree by {miss:F2} px at piece {i}");
            }
            var focus = lens.WorldToScreenPoint(TownStage.Scene(view.FocusX, 0, view.FocusZ));
            Need(Vector2.Distance(focus, testSafe.center) < .5f, "Focus is not at the middle of the safe area " + focus);
        }

        IEnumerable<string> Round()
        {
            Need(stage.Pieces == TownPlan.PieceCount, "Missing pieces");
            Need(SceneManager.GetActiveScene().name == SceneName && SceneManager.sceneCount == 1, "Not in the town alone");
            Need(FindObjectsOfType<WorkshopEntry>().Length == 0, "The shop is still loaded");
            Need(FindObjectsOfType<Camera>().Length == 1, "More than one camera");

            Reset(false);
            Need(view.Settled && view.Over == 0 && view.Zoom == TownCamera.HomeZoom, "Home is not at rest");
            yield return "01-home";

            // Wheel out about the middle: the widest view.
            for (int i = 0; i < 6; i++) input.Wheel(Middle, -1);
            Need(view.Zoom == TownPlan.ZoomMin, "Zoom out stopped at " + view.Zoom);
            yield return "02-zoom-out";

            // Two fingers spread over the bakery: the closest view, the bakery still under the fingers.
            Reset(false);
            var bakery = Enumerable.Range(0, TownPlan.PieceCount).Select(TownPlan.Piece)
                .First(p => TownPlan.Model(p.Model).Name == "town_bakery_building");
            view.Place(bakery.X, bakery.Z, 1);
            var spread = new Vector2(Screen.height * .12f, 0);
            for (int i = 0; i <= 20; i++)
            {
                var half = spread * (1 + i * .12f);
                input.Feed(2, Middle - half, Middle + half, Step);
            }
            Lift();
            Rest(1);
            Need(view.Zoom == TownPlan.ZoomMax, "Zoom in stopped at " + view.Zoom);
            Need(Mathf.Abs(view.FocusX - bakery.X) < .05f && Mathf.Abs(view.FocusZ - bakery.Z) < .05f, "Pinch let the bakery slip");
            yield return "03-zoom-in";

            // A finger drags far to the left and stays down: the camera leans past the boundary on the
            // right by no more than the soft limit.
            Reset(false);
            Pull(Middle, new Vector2(-40000, 0), 1);
            Need(view.Held && view.Over > TownCamera.Soft * .98f && view.Over <= TownCamera.Soft, "Rubber band shows " + view.Over);
            float held = view.Over;
            yield return "04-edge-pull";

            Stay(.5f);
            Lift();
            float peak = Rest(1.5f);
            Need(peak <= held + 1e-4f, "Overshoot grew after release");
            Need(view.Settled && view.Over == 0, "Camera did not return to the boundary");
            Need(Mathf.Abs(TownMap.Reach(view.A, view.B, TownCamera.RadiusA, TownCamera.RadiusB) - 1) < 1e-3f, "Not on the boundary");
            Need(TownMap.Depth(view.FocusX, view.FocusZ) >= TownPlan.PanPad - .02f, "Screen centre is too near the island's edge");
            float restA = view.A, restB = view.B;
            Rest(.5f);
            Need(view.A == restA && view.B == restB, "Camera trembles at rest");
            yield return "05-edge-rest";

            // The same towards the top of the screen: the boundary reaches further that way.
            Reset(false);
            Pull(Middle, new Vector2(0, 60000), .4f);
            Lift();
            Rest(2);
            Need(view.Settled && view.Over == 0, "Fling did not settle");
            Need(Mathf.Abs(view.B + TownCamera.RadiusB) < .5f, "Top of the boundary is at " + view.B);
            Need(TownCamera.RadiusB > TownCamera.RadiusA * 1.29f, "Vertical range is not wider");
            yield return "06-top-rest";

            // Reduce motion: straight to the boundary, nothing to wait for.
            Reset(false);
            view.Motion(true);
            Pull(Middle, new Vector2(30000, -9000), .3f);
            Need(view.Over == 0, "Reduced motion stretched the band");
            Lift();
            Need(view.Settled, "Reduced motion left a glide");
            view.Motion(false);

            Reset(true);
            yield return "07-night-home";

            Pull(Middle, new Vector2(30000, -14000), .6f);
            Stay(.3f);
            Lift();
            Rest(1.5f);
            Need(view.Settled && view.Over == 0, "Night edge did not settle");
            yield return "08-night-edge";
        }

        Color32[] Draw(bool fogged)
        {
            haze.Bypass = !fogged;
            lens.targetTexture = sheet;
            lens.Render();
            lens.targetTexture = null;
            haze.Bypass = false;
            var active = RenderTexture.active;
            RenderTexture.active = sheet;
            bare.ReadPixels(new Rect(0, 0, sheet.width, sheet.height), 0, 0, false);
            RenderTexture.active = active;
            return bare.GetPixels32();
        }

        // The shot as the screen shows it. Then the same view twice more into one sheet, with the fog
        // and without it: the second carries the clear mask in alpha, and the two are compared.
        void Capture(string label)
        {
            frame.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
            frame.Apply(false);
            var shown = frame.GetPixels32();
            var misty = Draw(true);
            var plain = Draw(false);
            Need(plain.Length == misty.Length && plain.Length == shown.Length, "Capture sizes differ");
            int apart = 0;
            for (int i = 0; i < shown.Length; i++)
            {
                Color32 a = shown[i], b = misty[i];
                if (Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b))) > 2) apart++;
            }
            Need(apart <= shown.Length / 50, $"{label}: the screen differs from the checked picture on {apart} pixels");

            int width = Screen.width, clear = 0, thick = 0, band = 0, changed = 0, rough = 0, missing = 0;
            int roughest = 0, sampled = 0, agreed = 0;
            for (int i = 0; i < plain.Length; i++)
            {
                Color32 p = plain[i], m = misty[i];
                if (i % 5 == 0)
                {
                    // The shader's clear mask against the Core outline, at the ground under this pixel.
                    // Models carry the mask of where they stand, so a part of the pixels differs.
                    view.Unproject(i % width + .5f, Screen.height - (i / width + .5f), out float gx, out float gz);
                    sampled++;
                    if (Mathf.Abs(TownMap.Clear(TownMap.Depth(gx, gz)) * 255 - p.a) <= 4) agreed++;
                }
                if (m.r > 250 && m.b > 250 && m.g < 5) missing++;
                int differ = Mathf.Max(Mathf.Abs(p.r - m.r), Mathf.Max(Mathf.Abs(p.g - m.g), Mathf.Abs(p.b - m.b)));
                if (p.a == 255)
                {
                    clear++;
                    if (differ > 1) changed++;
                }
                else if (p.a == 0)
                {
                    thick++;
                    // Deep in the fog only the wash is left: neighbours differ by its slope and the noise.
                    if (i % width == 0 || plain[i - 1].a != 0) continue;
                    Color32 n = misty[i - 1];
                    int step = Mathf.Max(Mathf.Abs(n.r - m.r), Mathf.Max(Mathf.Abs(n.g - m.g), Mathf.Abs(n.b - m.b)));
                    roughest = Mathf.Max(roughest, step);
                    if (step > 3) rough++;
                }
                else band++;
            }
            Need(missing <= Acceptance.MaxMissingShaderPixels, $"{label}: missing shader on {missing} pixels");
            Need(changed == 0, $"{label}: fog on {changed} clear pixels");
            Need(rough == 0, $"{label}: {rough} hard steps in the fog, worst {roughest}");
            bool edge = label.Contains("edge") || label.Contains("top");
            if (edge) Need(thick > plain.Length / 50 && band > plain.Length / 50, $"{label}: no fog in view ({thick} thick, {band} band)");
            if (label.EndsWith("home") || label.EndsWith("zoom-in")) Need(clear == plain.Length, $"{label}: fog over the middle of the town");
            Need(agreed >= sampled * .8f, $"{label}: clear mask follows the outline on only {agreed} of {sampled} samples");

            // Checklist 4-8: the same view once more with the full meshes, without the fog. The lighter
            // meshes of the shot must be the ones the Core rule picks, and must not show as a change.
            int light = stage.Lightened, drawn = stage.Shown;
            Need(drawn == TownDetail.Shown(view.PixelsPerUnit), $"{label}: {drawn} triangles drawn, the rule says {TownDetail.Shown(view.PixelsPerUnit)}");
            if (label.EndsWith("zoom-out")) Need(light > TownPlan.PieceCount / 2, $"{label}: only {light} pieces are lighter in the widest view");
            stage.Full = true;
            Show();
            Need(stage.Lightened == 0 && stage.Shown == stage.Triangles, $"{label}: full meshes were not restored");
            var whole = Draw(false);
            // The same meshes are back at the same camera, so the kept blur still holds.
            stage.Full = false;
            Show();
            Need(stage.Lightened == light && stage.Shown == drawn, $"{label}: lighter meshes did not return");
            Need(whole.Length == plain.Length, "Capture sizes differ");
            int strayed = 0;
            long drift = 0;
            for (int i = 0; i < plain.Length; i++)
            {
                Color32 p = plain[i], w = whole[i];
                int differ = Mathf.Max(Mathf.Abs(p.r - w.r), Mathf.Max(Mathf.Abs(p.g - w.g), Mathf.Abs(p.b - w.b)));
                drift += differ;
                if (differ > DetailStep) strayed++;
            }
            Need(strayed <= plain.Length * DetailShare, $"{label}: lighter meshes change {strayed} pixels");

            var folder = Directory.CreateDirectory(Path.Combine(captures, "town"));
            var review = Directory.CreateDirectory(Path.Combine(captures, "docs", "renders", "town"));
            File.WriteAllBytes(Path.Combine(folder.FullName, label + ".png"), frame.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(review.FullName, "town-" + label + ".jpg"), frame.EncodeToJPG(86));
            shotCount++;
            float all = plain.Length * .01f;
            Debug.Log($"Town view {width} {label} focus=({view.FocusX:F2},{view.FocusZ:F2}) zoom={view.Zoom:F2} over={view.Over:F3} " +
                $"clear={clear / all:F1}% band={band / all:F1}% thick={thick / all:F1}% changed={changed} steps={rough} worst={roughest} " +
                $"outline={agreed * 100f / sampled:F1}% lighter={light}/{stage.Pieces} drawn={drawn} strayed={strayed / all:F2}% " +
                $"drift={drift / (float)plain.Length:F2}");
        }

        IEnumerator Start()
        {
            if (!isolated) yield break;
            yield return null;
            var end = new WaitForEndOfFrame();
            frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            bare = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);
            sheet = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = Mathf.Max(1, QualitySettings.antiAliasing)
            };
            var views = Round().GetEnumerator();
            for (;;)
            {
                bool more;
                try
                {
                    more = views.MoveNext();
                    if (more) CheckLens();
                }
                catch (Exception e)
                {
                    Debug.LogError("Town check failed " + e.Message);
                    Application.Quit(1);
                    yield break;
                }
                if (!more) break;
                yield return end;
                try { Capture(views.Current); }
                catch (Exception e)
                {
                    Debug.LogError("Town check failed " + e.Message);
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
            }

            // A still camera reuses its blur; a moving one draws it again. Then a rough frame time:
            // software rendering on the CI machine, not a device measurement.
            int before = haze.Blurs;
            for (int i = 0; i < 4; i++) yield return end;
            int still = haze.Blurs - before;
            Reset(false);
            before = haze.Blurs;
            float started = Time.realtimeSinceStartup;
            const int moving = 12;
            input.Feed(1, Middle, Middle, Step);
            for (int i = 1; i <= moving; i++)
            {
                var at = Middle + new Vector2(-9 * i, 4 * i);
                input.Feed(1, at, at, Step);
                Show();
                yield return end;
            }
            Lift();
            float ms = (Time.realtimeSinceStartup - started) * 1000 / moving;
            int drawn = haze.Blurs - before;
            if (still != 0 || drawn < moving - 1)
            {
                Debug.LogError($"Town check failed blur drawn {still} times at rest, {drawn} in {moving} moving frames");
                Application.Quit(1);
                yield break;
            }
            Debug.Log($"Town measurements {Screen.width} pieces={stage.Pieces} triangles={stage.Triangles} lens={worstLens:F3}px " +
                $"blur-at-rest={still} blur-moving={drawn}/{moving} software-frame-ms={ms:F0} drawn-at-home={stage.Shown} " +
                $"casters={stage.ShadowCasters}");
            Debug.Log($"Town complete {Screen.width} shots {shotCount}");
            Application.Quit(shotCount == Shots ? 0 : 1);
        }
    }
}
#endif
