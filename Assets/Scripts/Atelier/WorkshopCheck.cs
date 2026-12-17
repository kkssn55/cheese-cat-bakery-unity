#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Opt-in player smoke. This is excluded from the mobile apps, never uses PlayerPrefs
    // and drives the same camera, pointer handler, UI events and simulation as the game.
    public sealed partial class WorkshopEntry
    {
        string captures;
        int shotCount, movieFrame;
        Texture2D frame;
        const float Step = 1f/30;

        partial void ConfigureCheck()
        {
            if (!Environment.GetCommandLineArgs().Contains("-bakery-check")) return;
            isolated = true;
            bool small = Screen.width == Acceptance.CompactWidth;
            float inset = small ? Acceptance.CompactCutout : Acceptance.WideCutout;
            testSafe = new Rect(inset,Acceptance.BottomInset, Screen.width-2*inset, Screen.height-Acceptance.BottomInset);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            captures = Environment.GetEnvironmentVariable("BAKERY_FRAMES");
            Directory.CreateDirectory(captures);
        }

        static void Need(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static Rect BoundsOf(Component c)
        {
            var v = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(v);
            return Rect.MinMaxRect(v[0].x,v[0].y,v[2].x,v[2].y);
        }

        void Click(Button button)
        {
            var point = BoundsOf(button).center;
            Need(button.isActiveAndEnabled && button.IsInteractable(), "Inactive control " + button.name);
            var click = new PointerEventData(EventSystem.current) { position = point };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(click,hits);
            Need(hits.Count > 0 && hits[0].gameObject == button.gameObject, "Covered control " + button.name);
            ExecuteEvents.Execute(button.gameObject, click, ExecuteEvents.pointerClickHandler);
        }

        void Tap(Station station, Vector3 pixel)
        {
            Need(input.Hit(pixel) == station, "3D hit failed " + station);
            input.Pointer(pixel,true,false,Safe,hud.Contains);
            input.Pointer(pixel,false,true,Safe,hud.Contains);
            Need(path.Destination == station, "Tap did not reach " + station);
        }

        void CheckLayout()
        {
            var rects = new List<Rect>();
            int overlaps = 0;
            foreach (var button in hud.Safe.GetComponentsInChildren<Button>())
            {
                var r = BoundsOf(button);
                Need(Acceptance.FitsTouch(Mathf.Min(r.width,r.height),1), "Small target " + button.name);
                Need(r.xMin >= Safe.xMin && r.xMax <= Safe.xMax && r.yMin >= Safe.yMin && r.yMax <= Safe.yMax,
                    "Unsafe target " + button.name);
                overlaps += rects.Count(other => other.Overlaps(r));
                rects.Add(r);
            }
            Need(rects.Count > 0 && overlaps <= Acceptance.MaxLayoutViolations,"Overlapping controls");
            foreach (var t in hud.Safe.GetComponentsInChildren<Text>())
            {
                var box = BoundsOf(t);
                var gen = t.cachedTextGenerator;
                Need(box.xMin >= Safe.xMin && box.xMax <= Safe.xMax && box.yMin >= Safe.yMin && box.yMax <= Safe.yMax,
                    "Text outside safe area " + t.transform.parent.name);
                Need(gen.characterCountVisible >= t.text.Count(x => x != '\n') &&
                    gen.lineCount <= t.text.Count(x => x == '\n')+1, "Text cut off or wrapped " + t.transform.parent.name);
                Need(Acceptance.FitsText(gen.fontSizeUsedForBestFit,Screen.height),
                    "Small text " + t.transform.parent.name);
            }
        }

        void Capture(string label, bool film)
        {
            if (label == null && !film) return;
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            if (film)
            {
                File.WriteAllBytes(Path.Combine(captures,"motion", $"f{movieFrame++:D4}.jpg"), frame.EncodeToJPG(93));
            }
            if (label == null) return;
            File.WriteAllBytes(Path.Combine(captures,label + ".png"),frame.EncodeToPNG());
            shotCount++;
            var pixels = frame.GetPixels32();
            Need(pixels.Count(c => c.r > 248 && c.b > 248 && c.g < 10) <= Acceptance.MaxMissingShaderPixels, "Missing shader " + label);
            Need(pixels.Where((c,i) => i%149==0).Select(c => c.r).Distinct().Count() >= Acceptance.MinRedLevels,"Empty frame " + label);
            CheckLayout();
            Debug.Log($"Bakery view {Screen.width} {label} {day.Phase} {day.Sales} {view.Pose.Action}");
        }

        void Simulate()
        {
            float x = path.X, z = path.Z;
            Tick(Step,Vector2.zero);
            if (!path.Moving) return;
            float delta = BakerPath.Delta(path.Yaw,BakerPath.Heading(path.X-x,path.Z-z));
            Need(Acceptance.HeadingMatches(delta) && BakerPath.Inside(path.X,path.Z),
                "Walking away from movement or inside furniture");
        }

        IEnumerable<string> Round()
        {
            for (int i = 0; i < 41; i++)
            {
                Simulate();
                yield return i == 26 ? "01-welcome" : null;
            }
            Click(hud.Open);
            for (int i = 0; i < 53; i++)
            {
                Simulate();
                yield return i == 50 ? "02-order" : null;
            }
            foreach (int index in new[] { 0, 1, 2 })
            {
                var start = day.Sales;
                var price = day.Ticket.Price;
                Need(day.Order == index && day.Phase == Service.Order, "No new guest");
                if (index == 0) Tap(Station.Board, view.WindowPoint(-2.74f,.57f,.87f));
                else Click(hud.Action);
                int n = 0;
                while (!day.Closed && day.Order == index)
                {
                    Need(++n <= 1800, "Stalled service " + day.Phase);
                    var before = day.Phase;
                    if (!path.Travelling && !day.Busy)
                    {
                        switch (day.Phase)
                        {
                            case Service.Dough:
                                if (index == 0) Tap(Station.Hearth,view.WindowPoint(BakerPath.HearthX,1.06f,-1.17f));
                                else Click(hud.Action);
                                break;
                            case Service.Baking: if (day.CanFan) Click(hud.Action); break;
                            case Service.Baked: if (day.Elapsed >= 500) Click(hud.Action); break;
                            case Service.Bread:
                                if (index == 0) Tap(Station.Counter,view.WindowPoint(2.03f,.6f,.82f));
                                else Click(hud.Action);
                                break;
                        }
                    }
                    Simulate();
                    string label = null;
                    if (index == 0)
                    {
                        if (n == 19) label = "03-walk";
                        if (day.Phase == Service.Kneading && day.Elapsed >= 250 && shotCount == 3) label = "04-knead";
                        if (before == Service.Kneading && day.Phase == Service.Dough) label = "05-dough";
                        if (day.Phase == Service.Baking && day.Elapsed >= 730 && shotCount == 5) label = "06-oven";
                        if (day.Phase == Service.Baked && day.Elapsed >= 266 && shotCount == 6) label = "07-golden";
                        if (day.Phase == Service.Bread && path.Moving && path.X > .42f && shotCount == 7) label = "08-carry";
                        if (day.Phase == Service.Serving && day.Elapsed >= 650 && shotCount == 8) label = "09-serve";
                        if (day.Phase == Service.Thanks && day.Elapsed >= 600 && shotCount == 9) label = "10-cheer";
                    }
                    if (index == 0 || before != day.Phase || n%5 == 0 || day.CanFan) yield return label;
                }
                Need(day.Sales == start+price, "Wrong total");
            }
            Need(day.Closed && day.Served == OvenDay.Orders && day.Hearts == OvenDay.Orders, "Wrong receipt");
            yield return "11-receipt";
            Click(hud.Tomorrow);
            for (int i = 0; i < 50; i++) Simulate();
            Need(day.Day == 2 && day.Sales == 0 && day.Order == 0, "Did not open tomorrow");
            yield return "12-tomorrow";
        }

        IEnumerator Start()
        {
            if (!isolated) yield break;
            yield return null;
            var frames = Round().GetEnumerator();
            var end = new WaitForEndOfFrame();
            frame = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var film = Screen.width == Acceptance.WideWidth;
            if (film) Directory.CreateDirectory(Path.Combine(captures,"motion"));
            for (;;)
            {
                bool more;
                try { more = frames.MoveNext(); }
                catch (Exception e)
                {
                    Debug.LogError("Bakery check failed " + e.Message);
                    Application.Quit(1);
                    break;
                }
                if (!more)
                {
                    Debug.Log($"Bakery complete {Screen.width} shots {shotCount} film {movieFrame}");
                    Application.Quit(shotCount == Acceptance.ViewsPerSize ? 0 : 1);
                    break;
                }
                yield return end;
                try { Capture(frames.Current,film && day.Order == 0 && day.Day == 1); }
                catch (Exception e)
                {
                    Debug.LogError("Bakery check failed " + e.Message);
                    Application.Quit(1);
                    break;
                }
                yield return null;
            }
        }
    }
}
#endif
