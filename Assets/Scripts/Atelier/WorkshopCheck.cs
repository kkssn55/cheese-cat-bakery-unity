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
        int shotCount, movieFrame, movingFrames;
        int lastHandoff = -1;
        bool fanCaptured, warningChecked;
        float maxHeading, maxVisualHeading;
        float minTouch = float.PositiveInfinity, minText1080 = float.PositiveInfinity;
        Texture2D frame, ovenFrame;
        int ovenFrames;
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
                float target = Mathf.Min(r.width,r.height);
                minTouch = Mathf.Min(minTouch,target);
                Need(Acceptance.FitsTouch(target,1), $"Small target {button.name} {target:F2}");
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
                int size = gen.fontSizeUsedForBestFit;
                float reference = (float)size * Acceptance.ReferenceHeight / Screen.height;
                minText1080 = Mathf.Min(minText1080,reference);
                Need(Acceptance.FitsText(size,Screen.height),
                    $"Small text {t.transform.parent.name} {size}px ({reference:F2}px at 1080p)");
            }
        }

        void CheckFraming()
        {
            // Project all eight bounds corners, not just each prop's pivot.
            var scene = view.Root.GetComponentsInChildren<MeshFilter>();
            foreach (var prop in art.furniture)
            {
                var mesh = prop.GetComponentInChildren<MeshFilter>().sharedMesh;
                var instance = scene.Single(part => part.sharedMesh == mesh);
                var box = instance.GetComponent<Renderer>().bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i&1) == 0 ? box.min.x : box.max.x,
                        (i&2) == 0 ? box.min.y : box.max.y, (i&4) == 0 ? box.min.z : box.max.z);
                    var pixel = lens.WorldToScreenPoint(corner);
                    Need(pixel.z > 0 && Safe.Contains(pixel), "Clipped furniture " + prop.name);
                }
            }
        }

        void CheckFirstOrder()
        {
            Need(inside && day.Order == 0 && day.Phase == Service.Order, "Expected the first order after opening");
            Need(view.Visitor != null && view.Visitor.gameObject.activeInHierarchy, "Missing first guest");
            var guest = view.Visitor.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.isVisible);
            Need(guest != null, "First guest is not rendered");
            var centre = lens.WorldToScreenPoint(guest.bounds.center);
            Need(centre.z > 0 && Safe.Contains(centre), "First guest outside safe area");
            var ticket = hud.Safe.Find("Shift/Ticket").GetComponentInChildren<Text>();
            Need(ticket != null && ticket.gameObject.activeInHierarchy && ticket.text.Contains(day.Ticket.Name),
                "Missing first order bubble");
            Debug.Log($"Bakery opening {Screen.width} guest={day.Guest} x={centre.x:F1} y={centre.y:F1}");
        }

        // Keep the original CheckOven area test. This additional pass counts all
        // pixel centres in each visible cell, even the last three grey columns.
        static void CheckGaugeCells(string label, Color32[] pixels, Rect rail, Rect band, float fill, int elapsed)
        {
            bool small = Screen.width == Acceptance.CompactWidth;
            bool early = label == "06-oven", fan = label == "fan-ready";
            Need(early || fan || label == "heat-warning", "Unexpected oven shot " + label);
            Need(elapsed == (early ? 733 : fan ? 3733 : 5500), "Oven sample time changed " + label);

            // Match the registered, top-left PNG regions. Never search nearby for
            // a higher contrast row or infer the split from the resulting colours.
            int Edge(float boundary) => Mathf.CeilToInt(boundary - .5f);
            int x0 = Edge(rail.xMin), split = Edge(rail.xMin + rail.width*fill);
            int start = Edge(band.xMin), end = Edge(band.xMax);
            int top = Screen.height - Edge(rail.yMax), bottom = Screen.height - Edge(rail.yMin);
            int expected = small ? (early ? 294 : fan ? 314 : 326) : (early ? 396 : fan ? 417 : 430);
            Need(split == expected && (small
                ? x0 == 289 && start == 329 && end == 338 && top == 47 && bottom == 62
                : x0 == 390 && start == 434 && end == 444 && top == 36 && bottom == 52),
                "Oven region moved " + label);

            void Cell(int left, int right, string colour, Func<Color32,bool> matches, bool paper)
            {
                int hit = 0, wrong = 0, unknown = 0;
                var rows = new double[bottom-top][];
                for (int y = top; y < bottom; y++)
                {
                    var row = rows[y-top] = new double[right-left];
                    for (int x = left; x < right; x++)
                    {
                        var p = pixels[(Screen.height-1-y)*Screen.width+x];
                        if (matches(p)) hit++;
                        else if (Green(p) || Yellow(p) || Red(p) || Grey(p)) wrong++;
                        else unknown++;
                        row[x-left] = .2126*p.r + .7152*p.g + .0722*p.b;
                    }
                }
                int total = (right-left)*(bottom-top);
                Debug.Log($"Bakery cell {Screen.width} {label} {colour} x={left}..{right-1} y={top}..{bottom-1} " +
                          $"hit={hit}/{total} wrong={wrong} unknown={unknown}");
                Need(total > 0 && hit+wrong+unknown == total && 5*hit >= 4*total, "Oven coverage <80% " + colour);
                if (!paper) return;

                double Sigma(double[] data)
                {
                    double mean = data.Average();
                    return Math.Sqrt(data.Average(v => (v-mean)*(v-mean)));
                }
                double full = Sigma(rows.SelectMany(r => r).ToArray());
                var spread = rows.Select(Sigma).ToArray();
                var peaks = Enumerable.Range(0,rows.Length).OrderByDescending(i => spread[i])
                    .Take(2).OrderBy(i => i).ToArray();
                int first = small ? 1 : 0, last = rows.Length-1;
                var inside = rows.Skip(2).Take(rows.Length-4).ToArray();
                double texture = Sigma(inside.SelectMany(r => r).ToArray());
                var horizontal = inside.Select(Sigma).OrderBy(v => v).ToArray();
                double median = (horizontal[(horizontal.Length-1)/2] + horizontal[horizontal.Length/2]) / 2;
                Debug.Log($"Bakery texture {Screen.width} {label} {colour} full={full:F3} " +
                          $"peaks={top+peaks[0]},{top+peaks[1]} stitches={spread[first]:F3},{spread[last]:F3} " +
                          $"inside={texture:F3} median={median:F3}");
                Need(full >= 6, "G1 flat rail " + colour);
                Need(peaks[0] == first && peaks[1] == last, "G2 stitches moved " + colour);
                Need(spread[first] >= 6 && spread[last] >= 6, "G6 faint stitches " + colour);
                Need(texture >= 3 && median >= 2.5, "G7 flat weave " + colour);
            }

            if (early || fan) Cell(x0,split,"yellow",Yellow,false);
            else Cell(x0,split,"red",Red,false);
            Cell(split,start,"grey",Grey,true);
            Cell(start,end,"green",Green,true);
        }

        static bool Green(Color32 p) => p.g > p.r+30 && p.g > p.b+20;
        static bool Yellow(Color32 p) => p.r > 170 && p.g > 125 && p.g > p.b+60;
        static bool Red(Color32 p) => p.r > 170 && p.g < 110 && p.b < 100;
        static bool Grey(Color32 p) => Mathf.Abs(p.r-p.g) < 24 && Mathf.Abs(p.g-p.b) < 24 && p.r < 160;

        void CheckOven(string label, Color32[] pixels)
        {
            var meter = hud.Safe.Find("Shift/Oven timer");
            bool baking = day.Phase == Service.Baking;
            Need(meter.gameObject.activeInHierarchy == baking, "Wrong gauge visibility " + label);
            if (day.Phase == Service.Baked || day.CanFan)
            {
                string verb = day.CanFan ? "부채질" : "빵 꺼내기";
                Need(hud.Action.gameObject.activeInHierarchy && hud.Action.IsInteractable() &&
                    hud.Action.GetComponentInChildren<Text>().text == verb, "Missing oven action " + verb);
                Need(Mathf.Abs(BoundsOf(hud.Action).center.x-Safe.center.x) < 1, "Off-centre oven action");
            }
            if (!baking) return;
            var box = BoundsOf(meter);
            var arch = view.WindowPoint(BakerPath.HearthX,1.52f,-1.02f);
            Need(box.xMin >= Safe.xMin && box.xMax <= Safe.xMax && box.yMax <= Safe.yMax &&
                box.yMin > arch.y && Mathf.Abs(box.center.x-arch.x) <= 3, "Gauge off the oven");
            foreach (string name in new[] { "Sales","Today","Ticket" })
                Need(!box.Overlaps(BoundsOf(hud.Safe.Find("Shift/"+name))),"Gauge covers " + name);
            int seconds = Mathf.CeilToInt(day.RemainingMs/1000f);
            Need(meter.GetComponentInChildren<Text>().text == seconds+"초","Wrong time left");
            var heat = meter.Find("Heat").GetComponent<Image>();
            Need(Mathf.Approximately(heat.fillAmount,(float)day.Elapsed/day.BakeMs),"Wrong oven fraction");

            // Require actual rendered colours inside the rail. A non-empty sprite
            // or positive fillAmount alone did not catch the hat obscuring the fill.
            if (label == "06-oven")
                Need(day.Elapsed >= 730 && day.Elapsed < 765 && !day.CanFan,"Missing early oven sample");
            var rail = BoundsOf(heat);
            var band = BoundsOf(meter.Find("Perfect interval"));
            int grey = 0, yellow = 0, green = 0, red = 0;
            for (int y = Mathf.CeilToInt(rail.yMin); y < rail.yMax; y++)
            for (int x = Mathf.CeilToInt(rail.xMin); x < band.xMax; x++)
            {
                var p = pixels[y*Screen.width+x];
                if (x >= band.xMin)
                {
                    if (Green(p)) green++;
                }
                else if (x < rail.xMin+rail.width*heat.fillAmount)
                {
                    if (Yellow(p)) yellow++;
                    if (Red(p)) red++;
                }
                else if (Grey(p)) grey++;
            }
            float minArea = band.width * band.height * .25f;
            Debug.Log($"Bakery gauge {Screen.width} {label} ms={day.Elapsed} fill={heat.fillAmount:F3} " +
                      $"grey={grey} yellow={yellow} green={green} red={red} seconds={seconds} minArea={minArea:F4}");
            Need(green >= minArea, "Missing perfect interval");
            if (label == "heat-warning") Need(red >= minArea, "Missing red oven warning");
            else Need(grey >= minArea && yellow >= minArea, "Missing grey or yellow oven pixels");
            CheckGaugeCells(label,pixels,rail,band,heat.fillAmount,day.Elapsed);
        }

        // Motion JPEGs exist only at wide width. Keep the same first order in
        // lossless gauge crops at both widths so the last grey pixels can be reviewed.
        void RecordOven()
        {
            if (day.Day != 1 || day.Order != 0 || day.Phase != Service.Baking) return;
            bool small = Screen.width == Acceptance.CompactWidth;
            const int w = 164, h = 55;
            if (ovenFrame == null)
            {
                Directory.CreateDirectory(Path.Combine(captures,"oven"));
                ovenFrame = new Texture2D(w,h,TextureFormat.RGB24,false);
            }
            int left = small ? 228 : 331, top = small ? 22 : 12;
            ovenFrame.ReadPixels(new Rect(left,Screen.height-top-h,w,h),0,0,false);
            ovenFrame.Apply(false);
            var name = $"f{ovenFrames++:D4}-{day.Elapsed:D4}.png";
            File.WriteAllBytes(Path.Combine(captures,"oven",name),ovenFrame.EncodeToPNG());
        }

        void Capture(string label, bool film)
        {
            RecordOven();
            // Keep the original 730 ms regression shot. Separately sample the next
            // available fan stroke and the last half-second on this same order.
            bool fan = !fanCaptured && day.Order == 0 && day.CanFan && day.Elapsed >= day.BakeMs/2;
            bool warning = !warningChecked && day.Order == 0 && day.Phase == Service.Baking && day.RemainingMs <= 500;
            // Once the tray reaches the counter, keep one unobscured view per recipe.
            bool handoff = day.Phase == Service.Serving && day.Elapsed >= 820 && day.Order != lastHandoff;
            if (label == null && !film && !fan && !warning && !handoff) return;
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            if (film)
            {
                File.WriteAllBytes(Path.Combine(captures,"motion", $"f{movieFrame++:D4}.jpg"), frame.EncodeToJPG(93));
            }
            if (fan || warning)
            {
                CheckLayout();
                CheckOven(fan ? "fan-ready" : "heat-warning",frame.GetPixels32());
                fanCaptured |= fan;
                warningChecked |= warning;
            }
            // Lossless evidence for the narrow stitches and pastry details, separate
            // from the numbered regression sequence and the existing review JPEGs.
            if (fan || warning || handoff)
            {
                var detail = Directory.CreateDirectory(Path.Combine(captures,"detail"));
                var sample = handoff ? "serve-" + day.Ticket.Id : fan ? "fan-ready" : "heat-warning";
                File.WriteAllBytes(Path.Combine(detail.FullName,sample+".png"),frame.EncodeToPNG());
                if (handoff) lastHandoff = day.Order;
            }
            // Welcome is before Open is clicked. Wait for the customer at the counter.
            if (label == "02-order") CheckFirstOrder();
            bool compact = Screen.width == Acceptance.CompactWidth;
            // Show the early fill on the small display, and the available action on the wide one.
            // Both timings are also available at both resolutions via 06-oven.png and fan-ready.
            bool baking = compact ? label == "06-oven" : fan;
            string name = label == "02-order" ? "shop-open" : baking ? "shop-baking" :
                label == "11-receipt" ? "shop-settle" : null;
            if (name != null)
            {
                var folder = Directory.CreateDirectory(Path.Combine(captures,"docs","renders"));
                File.WriteAllBytes(Path.Combine(folder.FullName,name+".jpg"),frame.EncodeToJPG(80));
            }
            if (compact && fan) File.WriteAllBytes(Path.Combine(captures,"fan-ready.jpg"),frame.EncodeToJPG(80));
            if (label == null) return;
            File.WriteAllBytes(Path.Combine(captures,label + ".png"),frame.EncodeToPNG());
            shotCount++;
            var pixels = frame.GetPixels32();
            Need(pixels.Count(c => c.r > 248 && c.b > 248 && c.g < 10) <= Acceptance.MaxMissingShaderPixels, "Missing shader " + label);
            Need(pixels.Where((c,i) => i%149==0).Select(c => c.r).Distinct().Count() >= Acceptance.MinRedLevels,"Empty frame " + label);
            CheckLayout();
            if (label == "01-welcome" || label == "02-order" || label == "06-oven") CheckFraming();
            CheckOven(label,pixels);
            Debug.Log($"Bakery view {Screen.width} {label} {day.Phase} {day.Sales} {view.Pose.Action} " +
                      $"xz=({path.X:F3},{path.Z:F3}) yaw={path.Yaw:F2}");
        }

        void Simulate()
        {
            float x = path.X, z = path.Z;
            Vector3 previous = view.Baker.position;
            Tick(Step,Vector2.zero);
            if (!path.Moving) return;

            // Check both the plan and the actual Unity root after glTF's X reflection.
            // Ignore the small height change as the paws move onto the rug.
            float delta = Mathf.Abs(BakerPath.Delta(path.Yaw,BakerPath.Heading(path.X-x,path.Z-z)));
            var step = view.Baker.position - previous;
            step.y = 0;
            float visual = Vector3.Angle(step,view.Baker.forward);
            Need(step.sqrMagnitude > 0 && Acceptance.HeadingMatches(delta) && Acceptance.HeadingMatches(visual),
                $"Heading error at ({x:F3},{z:F3}) path={delta:F3} root={visual:F3}");
            Need(BakerPath.Inside(path.X,path.Z) && BakerPath.Inside((x+path.X)*.5f,(z+path.Z)*.5f),
                $"Outside walkable floor ({x:F3},{z:F3}) to ({path.X:F3},{path.Z:F3})");
            movingFrames++;
            maxHeading = Mathf.Max(maxHeading,delta);
            maxVisualHeading = Mathf.Max(maxVisualHeading,visual);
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
                            case Service.Baked:
                                // Let the film include the final heart warning before pickup.
                                if (day.Elapsed >= (index == 0 ? 1600 : 500)) Click(hud.Action);
                                break;
                            case Service.Bread:
                                if (index == 0) Tap(Station.Counter,view.WindowPoint(2.03f,.6f,.82f));
                                else Click(hud.Action);
                                break;
                        }
                    }
                    Simulate();
                    if (day.Phase == Service.Baking)
                    {
                        Need(hud.Action.gameObject.activeInHierarchy == day.CanFan, "Wrong fan visibility");
                        if (day.CanFan) Need(hud.Action.GetComponentInChildren<Text>().text == "부채질", "Missing fan action");
                    }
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
            Need(movingFrames > 0 && !float.IsInfinity(minText1080) && !float.IsInfinity(minTouch),
                "Missing movement or UI measurements");
            Debug.Log($"Bakery measurements {Screen.width} steps={movingFrames} maxPathDeg={maxHeading:F3} " +
                      $"maxRootDeg={maxVisualHeading:F3} minText1080={minText1080:F2} minTouch={minTouch:F2}");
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
                    if (ovenFrame != null) Destroy(ovenFrame);
                    Debug.Log($"Bakery sequence {Screen.width} frames={ovenFrames}");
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
