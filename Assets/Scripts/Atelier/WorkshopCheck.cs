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
        string lastHandoff;
        bool fanCaptured, warningChecked, burntChecked;
        readonly HashSet<Bread> handed = new HashSet<Bread>();
        // The single opening guest of day 1, round 1 (issue #4 §3), keeps the detailed shots.
        bool First => day.Day == 1 && day.Round == 1 && day.Waiting > 0;
        float maxHeading, maxVisualHeading;
        float minTouch = float.PositiveInfinity, minText1080 = float.PositiveInfinity;
        float edgeLeft = float.PositiveInfinity, edgeRight = float.NegativeInfinity;
        Texture2D frame, ovenFrame;
        int ovenFrames;
        const float Step = 1f/30;
        float profileDpi, pixelsPerPoint=1;

        partial void ConfigureCheck()
        {
            var args=Environment.GetCommandLineArgs();
            bool full=args.Contains("-bakery-check");
            if (!full && !args.Contains("-bakery-density-check")) { PrepareVisit(args); return; }
            isolated=true;
            float inset=Screen.width==Acceptance.CompactWidth ? Acceptance.CompactCutout : Acceptance.WideCutout;
            float bottom=Acceptance.BottomInset;
            // Additional store-only replays at native pixel sizes. The original
            // full CI run always takes precedence, even if both flags are set.
            if (!full)
            {
                switch ((Screen.width,Screen.height))
                {
                    case (1334,750): pixelsPerPoint=2; profileDpi=326; inset=bottom=0; break;
                    case (2556,1179): pixelsPerPoint=3; profileDpi=460; break;
                    case (2160,1620): pixelsPerPoint=2; profileDpi=264; inset=0; bottom=20; break;
                    default:
                        Debug.LogError("Bakery check failed: unsupported screen profile");
                        Application.Quit(1);
                        return;
                }
                Debug.Log($"Bakery density {Screen.width}x{Screen.height} scale={pixelsPerPoint} dpi={profileDpi} sides={inset} bottom={bottom}");
                inset*=pixelsPerPoint;
                bottom*=pixelsPerPoint;
            }
            testSafe=new Rect(inset,bottom,Screen.width-2*inset,Screen.height-bottom);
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
            Need(hits.Count > 0 && hits[0].gameObject == button.gameObject, "Covered control " + button.name + " by " +
                (hits.Count > 0 ? hits[0].gameObject.name : "nothing") + " in " + day.Phase);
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
            float guide = ShopHud.EdgeGuide(ShopDensity);
            foreach (var button in hud.Safe.GetComponentsInChildren<Selectable>())
            {
                var r = BoundsOf(button);
                float target = Mathf.Min(r.width,r.height)/pixelsPerPoint;
                minTouch = Mathf.Min(minTouch,target);
                Need(Acceptance.FitsTouch(target,1), $"Small target {button.name} {target:F2}");
                Need(r.xMin >= Safe.xMin && r.xMax <= Safe.xMax && r.yMin >= Safe.yMin && r.yMax <= Safe.yMax,
                    "Unsafe target " + button.name);
                Need(r.xMin >= guide && r.xMax <= Screen.width-guide, $"Target past the {guide}pt edge guide {button.name} {r}");
                edgeLeft = Mathf.Min(edgeLeft,r.xMin);
                edgeRight = Mathf.Max(edgeRight,r.xMax);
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
                Need(box.xMin >= guide && box.xMax <= Screen.width-guide, $"Text past the {guide}pt edge guide {t.transform.parent.name}");
                Need(gen.characterCountVisible >= t.text.Count(x => x != '\n') &&
                    gen.lineCount <= t.text.Count(x => x == '\n')+1, "Text cut off or wrapped " + t.transform.parent.name);
                int size = gen.fontSizeUsedForBestFit;
                float reference = (float)size * Acceptance.ReferenceHeight / Screen.height;
                minText1080 = Mathf.Min(minText1080,reference);
                Need(Acceptance.FitsText(size,Screen.height),
                    $"Small text {t.transform.parent.name} {size}px ({reference:F2}px at 1080p)");
            }
            // Wherever a guest's order is shown, its bubble holds the bread's picture (WorkshopBubbleCheck.cs).
            CheckBubble();
        }

        void CheckFraming(string label)
        {
            // Project all eight bounds corners, not just each prop's pivot.
            var scene = view.Root.GetComponentsInChildren<MeshFilter>();
            // Issue #4 section 8: the least room each edge of the safe area leaves the props, in pixels.
            float top = float.PositiveInfinity, left = top, right = top, bottom = top;
            foreach (var prop in art.furniture)
            {
                // Find the source mesh inside the inactive template library. The
                // projected renderer below must still be a live, visible instance.
                var mesh = prop.GetComponentInChildren<MeshFilter>(true).sharedMesh;
                var instance = scene.Single(part => part.sharedMesh == mesh);
                var box = instance.GetComponent<Renderer>().bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i&1) == 0 ? box.min.x : box.max.x,
                        (i&2) == 0 ? box.min.y : box.max.y, (i&4) == 0 ? box.min.z : box.max.z);
                    var pixel = lens.WorldToScreenPoint(corner);
                    Need(pixel.z > 0 && Safe.Contains(pixel), "Clipped furniture " + prop.name);
                    top = Mathf.Min(top,Safe.yMax - pixel.y);
                    bottom = Mathf.Min(bottom,pixel.y - Safe.yMin);
                    left = Mathf.Min(left,pixel.x - Safe.xMin);
                    right = Mathf.Min(right,Safe.xMax - pixel.x);
                }
            }
            Debug.Log($"Bakery framing {Screen.width} {label} props={art.furniture.Length} top={top:F1} left={left:F1} " +
                      $"right={right:F1} bottom={bottom:F1}");
        }

        void CheckFirstOrder()
        {
            Need(inside && First && day.Waiting == 1 && day.Phase == Service.Order && day.Ticket.Id == Bread.Cheese,
                "Expected the single cheese guest after opening");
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
            // Registered after the gauge moved beside the mantel clock (PR #7 review). The rail
            // keeps its size and offsets inside the gauge; only the gauge origin changed.
            Debug.Log($"Bakery rail {Screen.width} {label} x0={x0} split={split} start={start} end={end} top={top} bottom={bottom}");
            // 640: +99,-5 px from the old oven-centred spot; 852: +112,0 px. Same sub-pixel phase.
            int expected = small ? (early ? 393 : fan ? 413 : 425) : (early ? 508 : fan ? 529 : 542);
            Need(split == expected && (small
                ? x0 == 388 && start == 428 && end == 437 && top == 52 && bottom == 67
                : x0 == 502 && start == 546 && end == 556 && top == 36 && bottom == 52),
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

            // 5,500 ms is 0.917T: still the under-baked zone, so the fill is yellow (issue #4 §2).
            // Red is reserved for burnt trays and is checked by the separate oven-burnt sample.
            Cell(x0,split,"yellow",Yellow,false);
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
            if (day.CanFan || day.CanTake)
            {
                string verb = day.CanFan ? "부채질" : day.Heat == BakeGrade.Burnt ? "버리기" : "빵 꺼내기";
                Need(hud.Action.gameObject.activeInHierarchy && hud.Action.IsInteractable() &&
                    hud.Action.GetComponentInChildren<Text>().text == verb, "Missing oven action " + verb);
                Need(Mathf.Abs(BoundsOf(hud.Action).center.x-Safe.center.x) < 1, "Off-centre oven action");
            }
            if (!baking) return;
            var box = BoundsOf(meter);
            var arch = view.WindowPoint(BakerPath.HearthX,1.52f,-1.02f);
            // The gauge stays above the oven mouth, beside the mantel clock, and never covers it.
            var dial = view.ClockRect();
            Need(box.xMin >= Safe.xMin && box.xMax <= Safe.xMax && box.yMax <= Safe.yMax &&
                box.yMin > arch.y, "Gauge off the oven");
            Need(!box.Overlaps(dial), $"Gauge covers the clock {box} {dial}");
            Need(box.xMin >= dial.xMax && box.xMin - dial.xMax <= 12 &&
                box.center.y >= dial.yMin && box.center.y <= dial.yMax, $"Gauge away from the clock {box} {dial}");
            foreach (string name in new[] { "Sales","Today","Ticket" })
                Need(!box.Overlaps(BoundsOf(hud.Safe.Find("Shift/"+name))),"Gauge covers " + name);
            int seconds = Mathf.CeilToInt(day.RemainingMs/1000f);
            Need(meter.GetComponentInChildren<Text>().text == seconds+"초","Wrong time left");
            var heat = meter.Find("Heat").GetComponent<Image>();
            Need(Mathf.Approximately(heat.fillAmount,Mathf.Min(1f,(float)day.Elapsed/day.BakeMs)),"Wrong oven fraction");
            Need(heat.color == (Color)ShopHud.FillColour(day.Heat),"Fill colour does not follow the grade zone");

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
            Debug.Log($"Bakery gauge {Screen.width} {label} box={box} clock={dial} ms={day.Elapsed} fill={heat.fillAmount:F3} " +
                      $"grey={grey} yellow={yellow} green={green} red={red} seconds={seconds} minArea={minArea:F4}");
            Need(green >= minArea, "Missing perfect interval");
            if (label == "oven-burnt")
            {
                Need(day.Heat == BakeGrade.Burnt && heat.fillAmount == 1, "Burnt sample is not burnt");
                Need(red >= minArea && yellow == 0, "Missing red burnt fill");
                return;
            }
            if (label == "07-golden")
            {
                // New with issue #4: the tray now waits in the oven at 0.95T, so only
                // 5% of the rail is grey. Require the perfect grade, yellow fill and the band.
                Need(day.Heat == BakeGrade.Perfect && heat.fillAmount >= .95f && yellow >= minArea && red == 0,
                    "Missing perfect oven state");
                return;
            }
            Need(grey >= minArea && yellow >= minArea, "Missing grey or yellow oven pixels");
            CheckGaugeCells(label,pixels,rail,band,heat.fillAmount,day.Elapsed);
        }

        // Motion JPEGs exist only at wide width. Keep the same first order in
        // lossless gauge crops at both widths so the last grey pixels can be reviewed.
        void RecordOven()
        {
            if (!First || day.Phase != Service.Baking) return;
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
            if (inStoreCheck) { StoreShot(label); return; }
            // The onboarding pass (WorkshopLessonCheck.cs) keeps its own folder and counts.
            if (lessonRun)
            {
                LessonShot(label);
                return;
            }
            // So does the waiting-line pass (WorkshopQueueCheck.cs).
            if (queueRun)
            {
                QueueShot(label);
                return;
            }
            // And the investment pass (WorkshopInvestCheck.cs).
            if (investRun)
            {
                InvestShot(label);
                return;
            }
            // And the order bubble pass (WorkshopBubbleCheck.cs).
            if (bubbleRun)
            {
                BubbleShot(label);
                return;
            }
            // The motion pass (WorkshopMotionCheck.cs) draws off screen and keeps its own files, and so do
            // the films of the practice guests (WorkshopPracticeCheck.cs).
            if (motionRun || practiceRun) return;
            RecordOven();
            // Keep the original 730 ms regression shot. Separately sample the next
            // available fan stroke and the last half-second on this same order.
            bool fan = !fanCaptured && First && day.CanFan && day.Elapsed >= day.BakeMs/2;
            bool warning = !warningChecked && First && day.Phase == Service.Baking && day.RemainingMs <= 500;
            bool burnt = !burntChecked && day.Phase == Service.Baking && day.Heat == BakeGrade.Burnt;
            // Once the tray reaches the counter, keep one unobscured view per recipe.
            string serving = $"{day.Day}-{day.Round}-{day.RoundTally.orders}";
            bool handoff = day.Phase == Service.Serving && day.Elapsed >= 820 && serving != lastHandoff;
            if (label == null && !film && !fan && !warning && !burnt && !handoff) return;
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            if (film)
            {
                File.WriteAllBytes(Path.Combine(captures,"motion", $"f{movieFrame++:D4}.jpg"), frame.EncodeToJPG(93));
            }
            if (fan || warning || burnt)
            {
                CheckLayout();
                CheckOven(fan ? "fan-ready" : warning ? "heat-warning" : "oven-burnt",frame.GetPixels32());
                fanCaptured |= fan;
                warningChecked |= warning;
                burntChecked |= burnt;
            }
            // Lossless evidence for the narrow stitches and pastry details, separate
            // from the numbered regression sequence and the existing review JPEGs.
            bool card = label == "round-receipt";
            if (fan || warning || burnt || handoff || card)
            {
                var detail = Directory.CreateDirectory(Path.Combine(captures,"detail"));
                var sample = card ? label : handoff ? "serve-" + day.Ticket.Id : fan ? "fan-ready" :
                    warning ? "heat-warning" : "oven-burnt";
                File.WriteAllBytes(Path.Combine(detail.FullName,sample+".png"),frame.EncodeToPNG());
                if (handoff)
                {
                    lastHandoff = serving;
                    handed.Add(day.Ticket.Id);
                }
                if (card)
                {
                    CheckLayout();
                    return;
                }
            }
            // Welcome is before Open is clicked. Wait for the customer at the counter.
            if (label == "02-order") CheckFirstOrder();
            bool compact = Screen.width == Acceptance.CompactWidth;
            // Show the early fill on the small display, and the available action on the wide one.
            // Both timings are also available at both resolutions via 06-oven.png and fan-ready.
            bool baking = compact ? label == "06-oven" : fan;
            string name = label == "01-welcome" ? "shop-welcome" : label == "02-order" ? "shop-open" :
                baking ? "shop-baking" : label == "11-receipt" ? "shop-settle" : null;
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
            if (label == "01-welcome" || label == "02-order" || label == "06-oven") CheckFraming(label);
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
            foreach (var screen in TradingDay()) yield return screen;
            StartHistoryProbe();
            yield return null;
            Need(!managing && !inside && hud.Open.isActiveAndEnabled,"History fixture unavailable");
            minTouch = minText1080 = float.PositiveInfinity;
            edgeLeft = float.PositiveInfinity;
            edgeRight = float.NegativeInfinity;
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
            // The haptics toggle is reachable, flips only the haptics channel and names its state.
            // The check starts with both channels off and never writes PlayerPrefs.
            foreach (bool expected in new[] { true, false })
            {
                Click(hud.Haptics);
                Need(buzzing == expected && feedback.Haptics == expected && !feedback.Sound,
                    "Haptics toggle did not switch to " + expected);
                Need(hud.Haptics.GetComponentInChildren<Text>().text == FeedbackSettings.HapticsLabel(expected),
                    "Haptics label does not show " + expected);
            }

            // Day 1, round 1: one cheese guest, served by tapping the 3D stations and
            // taking the tray out inside the perfect window.
            Tap(Station.Board, view.WindowPoint(-2.74f,.57f,.87f));
            int n = 0;
            while (First)
            {
                Need(++n <= 1800, "Stalled service " + day.Phase);
                var before = day.Phase;
                if (!path.Travelling && !day.Busy)
                {
                    switch (day.Phase)
                    {
                        case Service.Dough: Tap(Station.Hearth,view.WindowPoint(BakerPath.HearthX,1.06f,-1.17f)); break;
                        case Service.Baking:
                            if (day.CanFan || day.CanTake && day.Elapsed >= day.BakeMs) Click(hud.Action);
                            break;
                        case Service.Bread: Tap(Station.Counter,view.WindowPoint(2.03f,.6f,.82f)); break;
                    }
                }
                Simulate();
                if (day.Phase == Service.Baking)
                {
                    Need(hud.Action.gameObject.activeInHierarchy == (day.CanFan || day.CanTake), "Wrong oven action visibility");
                    if (day.CanFan) Need(hud.Action.GetComponentInChildren<Text>().text == "부채질", "Missing fan action");
                }
                string label = null;
                if (n == 19) label = "03-walk";
                if (day.Phase == Service.Kneading && day.Elapsed >= 250 && shotCount == 3) label = "04-knead";
                if (before == Service.Kneading && day.Phase == Service.Dough) label = "05-dough";
                if (day.Phase == Service.Baking && day.Elapsed >= 730 && shotCount == 5) label = "06-oven";
                if (day.Phase == Service.Baking && day.Heat == BakeGrade.Perfect && shotCount == 6) label = "07-golden";
                if (day.Phase == Service.Bread && path.Moving && path.X > .42f && shotCount == 7) label = "08-carry";
                if (day.Phase == Service.Serving && day.Elapsed >= 650 && shotCount == 8) label = "09-serve";
                if (day.Phase == Service.Thanks && day.Elapsed >= 600 && shotCount == 9) label = "10-cheer";
                yield return label;
            }
            Need(day.RoundTally.orders == 1 && day.RoundTally.perfect == 1 && day.Combo == 1 &&
                day.Grade == BakeGrade.Perfect && day.RoundTally.tips > 0, "Opening order was not perfect");
            // Nobody else comes in the opening round. Wait out the 60-second clock.
            for (n = 0; !day.Settling; n++)
            {
                Need(n <= 2000 && day.Waiting == 0, "Unexpected guest in the opening round");
                Simulate();
                if (n % 30 == 0) yield return null;
            }
            Need(day.Phase == Service.Recess && day.Gold == day.RoundTally.gold && day.RoundTally.Valid, "Wrong round payout");
            yield return "round-receipt";
            int paid = day.Gold;
            Click(hud.Tomorrow);
            Need(day.Round == 2 && day.Gold == paid, "Did not start round two");
            // A control enabled this frame has no canvas depth yet, so the UI raycast
            // cannot hit it until it has been drawn once. Let one frame render.
            Simulate();
            yield return null;

            // Rounds 2 and 3 by button only. Burn exactly one tray in round 2 for the red sample.
            n = 0;
            while (!day.Closed)
            {
                Need(++n <= 12000, "Stalled day " + day.Phase);
                if (day.Phase == Service.Recess)
                {
                    Need(day.Gold == paid + day.RoundTally.gold, "Round paid twice or not at all");
                    paid = day.Gold;
                    Click(hud.Tomorrow);
                    Simulate();
                    yield return null;
                    continue;
                }
                var before = day.Phase;
                bool burn = day.Round == 2 && day.DayTally.burnt == 0;
                if (!path.Travelling && !day.Busy)
                {
                    switch (day.Phase)
                    {
                        case Service.Order:
                        case Service.Dough:
                        case Service.Bread: Click(hud.Action); break;
                        case Service.Baking:
                            if (day.CanFan || day.CanTake && (burn ? burntChecked && day.Heat == BakeGrade.Burnt
                                : day.Heat == BakeGrade.Perfect && day.Elapsed >= day.BakeMs))
                                Click(hud.Action);
                            break;
                    }
                }
                Simulate();
                if (before != day.Phase || n % 15 == 0 || day.CanFan || day.Heat == BakeGrade.Burnt && !burntChecked)
                    yield return null;
            }
            var total = day.DayTally;
            Need(total.Valid && total.burnt == 1 && total.perfect >= 3 && day.Gold == total.gold && day.Best == total.gold,
                "Wrong day receipt");
            Need(handed.SetEquals(new[] { Bread.Cheese, Bread.Croissant, Bread.Cake }), "Missing served recipe " + string.Join(",",handed));
            Debug.Log($"Bakery day {Screen.width} served={total.served} orders={total.orders} perfect={total.perfect} " +
                      $"normal={total.normal} raw={total.raw} burnt={total.burnt} combo={total.bestCombo} " +
                      $"tips={total.tips} gold={total.gold} reputation={total.reputation}");
            yield return "11-receipt";
            Click(hud.Tomorrow);
            for (int i = 0; i < 50; i++) Simulate();
            Need(day.Day == 2 && day.Round == 1 && day.Sales == 0 && day.Gold == total.gold && day.Phase == Service.Order,
                "Did not open tomorrow");
            yield return "12-tomorrow";
            Need(movingFrames > 0 && !float.IsInfinity(minText1080) && !float.IsInfinity(minTouch),
                "Missing movement or UI measurements");
            Debug.Log($"Bakery measurements {Screen.width} steps={movingFrames} maxPathDeg={maxHeading:F3} " +
                      $"maxRootDeg={maxVisualHeading:F3} minText1080={minText1080:F2} minTouch={minTouch:F2} " +
                      $"edgeLeft={edgeLeft:F1} edgeRight={Screen.width-edgeRight:F1}");
            // Issue #14: the second and third guests in line on day 2, then the first three minutes of
            // a new guest, on a fresh day.
            foreach (var label in QueueRound()) yield return label;
            // Their ears, hats and bags while they walk, wait and leave.
            foreach (var label in PracticeRound()) yield return label;
            foreach (var label in LessonRound()) yield return label;
            // Issue #14: a bread bought on the settlement card, and the round after it.
            foreach (var label in InvestRound()) yield return label;
            // Issue #14: the bread picture in the order bubble, for every bread a guest can order.
            foreach (var label in BubbleRound()) yield return label;
            // Issue #4 section 8: the wave and the walk, judged on joints that move.
            foreach (var label in MotionRound()) yield return label;
        }

        IEnumerator Start()
        {
            if (!isolated)
            {
                if (visiting) yield return Visit();
                yield break;
            }
            yield return null;
            var frames = (profileDpi>0 ? TradingDay() : Round()).GetEnumerator();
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
                    Debug.LogError("Bakery check failed " + e);
                    Application.Quit(1);
                    break;
                }
                if (!more)
                {
                    if (profileDpi>0)
                    {
                        Application.Quit(storeViews==ExpectedShopFrames && inkFrames==storeViews ? 0 : 1);
                        break;
                    }
                    if (ovenFrame != null) Destroy(ovenFrame);
                    Debug.Log($"Bakery sequence {Screen.width} frames={ovenFrames}");
                    Debug.Log($"Bakery complete {Screen.width} shots {shotCount} film {movieFrame}");
                    Application.Quit(shotCount == Acceptance.ViewsPerSize ? 0 : 1);
                    break;
                }
                yield return end;
                try { Capture(frames.Current,film && First); }
                catch (Exception e)
                {
                    Debug.LogError("Bakery check failed " + e);
                    Application.Quit(1);
                    break;
                }
                yield return null;
            }
        }
    }
}
#endif
