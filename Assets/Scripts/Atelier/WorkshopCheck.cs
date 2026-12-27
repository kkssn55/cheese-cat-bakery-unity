#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Isolated player smoke. Excluded from device builds, it never uses PlayerPrefs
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
        Texture2D frame, ovenFrame;
        int ovenFrames;
        const float Step = 1f/30;

        bool shopOnly;
#if UNITY_STANDALONE_LINUX
        partial void ConfigureCheck()
        {
            if (!Environment.GetCommandLineArgs().Contains("-bakery-check")) return;
            isolated = true;
            tradeOnly=Environment.GetCommandLineArgs().Contains("-bakery-trade-check");
            tradeFilm=tradeOnly && Environment.GetEnvironmentVariable("BAKERY_TRADE_FILM")=="1";
            uiReview=(!tradeFilm && tradeOnly) || Environment.GetCommandLineArgs().Contains("-bakery-ui-check");
            bool small = Screen.width == Acceptance.CompactWidth;
            // An iPad has no cutout beside the shop, only the home indicator below.
            bool button = Screen.width == Acceptance.SmallWidth;
            shopOnly = !uiReview && (button || Screen.width == Acceptance.TabletWidth);
            float inset = shopOnly ? 0 : small ? Acceptance.CompactCutout : Acceptance.WideCutout;
            float below = button ? 0 : Acceptance.BottomInset;
            testSafe = new Rect(inset,below, Screen.width-2*inset, Screen.height-below);
            if (Screen.width==1920 && Screen.height==1080)
                testSafe=new Rect(0,0,1920,1080);
            if (Screen.width==2622 && Screen.height==1206)
                testSafe=new Rect(186,60,2250,1146);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            captures = Environment.GetEnvironmentVariable("BAKERY_FRAMES");
            Directory.CreateDirectory(captures);
        }

#endif
        void Tap(Station station, Vector3 pixel)
        {
            Need(input.Hit(pixel) == station, "3D hit failed " + station);
            input.Pointer(pixel,true,false,Safe,hud.Contains);
            input.Pointer(pixel,false,true,Safe,hud.Contains);
            Need(path.Destination == station, "Tap did not reach " + station);
        }

        void CheckLayout()
        {
            CheckVisibleHud(1);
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

        // Compare the three drawn nine-slices with the fraction reported by
        // the oven. Count the whole pill, including the four rounded corners,
        // then independently check the middle line at its expected position.
        void CheckGaugeCells(string label,Color32[] pixels,Rect rail,Rect band,float fraction)
        {
            bool early=label=="06-oven", fan=label=="fan-ready";
            bool timed=early || fan || label=="heat-warning";
            if (timed) Need(day.Elapsed==(early ? 733 : fan ? 3733 : 5500),"Sample moved "+label);
            int Edge(float v) => Mathf.CeilToInt(v-.5f);
            int x0=Edge(rail.xMin), split=Edge(rail.xMin+fraction*rail.width);
            int start=Edge(band.xMin), end=Edge(band.xMax);
            int top=Screen.height-Edge(rail.yMax), bottom=Screen.height-Edge(rail.yMin);
            Debug.Log($"Bakery rail {Screen.width} {label} x0={x0} split={split} start={start} end={end} top={top} bottom={bottom}");
            Need(Mathf.Abs(rail.height-art.theme.gaugeHeight*hud.Safe.lossyScale.x)<.1f &&
                Mathf.Abs(rail.xMax-band.xMin)<.1f && Mathf.Abs(rail.yMax-band.yMax)<.1f &&
                Mathf.Abs(rail.height-band.height)<.1f,"Rail geometry changed");
            bool Matches(Color32 p,Pigment ink)
            {
                var swatch=art.theme[ink];
                return Mathf.Max(Mathf.Abs(p.r-swatch.r),Mathf.Max(Mathf.Abs(p.g-swatch.g),
                    Mathf.Abs(p.b-swatch.b)))<=6;
            }
            void Cell(int left,int right,Pigment ink,bool hasLeft,bool hasRight)
            {
                int count=0, centres=0, area=(right-left)*(bottom-top);
                int centre=(top+bottom)/2;
                for(int y=top;y<bottom;y++)
                for(int x=left;x<right;x++)
                {
                    var p=pixels[(Screen.height-1-y)*Screen.width+x];
                    if (!Matches(p,ink)) continue;
                    count++;
                    if (y==centre) centres++;
                }
                Debug.Log($"Bakery cell {Screen.width} {label} {ink} x={left}..{right-1} y={top}..{bottom-1} "+
                    $"hit={count}/{area} centre={centres}/{right-left}");
                // A standalone slice has two rounded ends. The exposed
                // remainder is a crop of a full-length rail: its right cap
                // retains the full 24-unit diameter even with 11px left.
                int diameter=hasLeft ? Math.Min(right-left,bottom-top) : bottom-top;
                int corners=Mathf.CeilToInt(.13f*diameter*diameter)*((hasLeft ? 1 : 0)+(hasRight ? 1 : 0));
                Need(area>0 && count>=.85f*(area-corners) && centres>=right-left-2,
                    $"Gauge missing {ink} on {label}");
            }
            Cell(x0,split,label=="oven-burnt" ? Pigment.Cocoa600 : Pigment.Cheese400,true,true);
            if (timed) Cell(split,start,Pigment.Cream200,false,true);
            Cell(start,end,Pigment.Mint500,true,true);
        }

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
            var rest=meter.Find("Remainder");
            var heat=rest.Find("Heat").GetComponent<PaperSurface>();
            var rail=BoundsOf(rest);
            var progress=BoundsOf(heat);
            float fraction=Mathf.Clamp01((float)day.Elapsed/day.BakeMs);
            Need(Mathf.Abs(progress.xMin-rail.xMin)<.1f &&
                Mathf.Abs(progress.width-rail.width*fraction)<.1f,"Wrong oven fraction");
            Need(heat.fill==(day.Heat==BakeGrade.Burnt ? Pigment.Cocoa600 :
                day.Heat==BakeGrade.Over ? Pigment.Cheese600 : Pigment.Cheese400),"Wrong gauge colour");
            if (label=="06-oven") Need(day.Elapsed==733 && !day.CanFan,"Missing early oven sample");
            if (label=="07-golden") Need(day.Heat==BakeGrade.Perfect && fraction>=.95f,"Missing perfect tray");
            if (label=="oven-burnt") Need(day.Heat==BakeGrade.Burnt && fraction==1,"Missing burnt tray");
            Debug.Log($"Bakery gauge {Screen.width} {label} box={box} clock={dial} ms={day.Elapsed} "+
                $"fill={fraction:F3} seconds={seconds} tone={heat.fill}");
            CheckGaugeCells(label,pixels,rail,BoundsOf(meter.Find("Perfect interval")),fraction);
        }

        // The full screen remains the primary reference. The lossless crop
        // follows the new gauge and includes the first and last pixel of each cap.
        void RecordOven()
        {
            if (!First || day.Phase != Service.Baking) return;
            const int w = 164, h = 55;
            if (ovenFrame == null)
            {
                Directory.CreateDirectory(Path.Combine(captures,"oven"));
                ovenFrame = new Texture2D(w,h,TextureFormat.RGB24,false);
            }
            var box=BoundsOf(hud.Safe.Find("Shift/Oven timer"));
            int left=Mathf.RoundToInt(box.center.x-w*.5f), top=Mathf.Max(0,Mathf.RoundToInt(Screen.height-box.center.y-h*.5f));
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
            // The motion pass (WorkshopMotionCheck.cs) draws off screen and keeps its own files.
#if UNITY_STANDALONE_LINUX
            if (motionRun) return;
#endif
            if (!uiReview) RecordOven();
            // Keep the original 730 ms regression shot. Separately sample the next
            // available fan stroke and the last half-second on this same order.
            bool fan = !fanCaptured && First && day.CanFan && day.Elapsed >= day.BakeMs/2;
            bool warning = !warningChecked && First && day.Phase == Service.Baking && day.RemainingMs <= 500;
            bool burnt = !burntChecked && day.Phase == Service.Baking && day.Heat == BakeGrade.Burnt;
            // Once the tray reaches the counter, keep one unobscured view per recipe.
            string serving = $"{day.Day}-{day.Round}-{day.RoundTally.orders}";
            bool handoff = day.Phase == Service.Serving && day.Elapsed >= 820 && serving != lastHandoff &&
                (!uiReview || !handed.Contains(day.Ticket.Id));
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
                SaveFrame(detail.FullName,sample);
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
            SaveFrame(captures,label);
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

            // Rounds 2 and 3 by button only. Burn exactly one tray in round 2 for the cocoa sample.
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
            foreach (var label in LessonRound()) yield return label;
            // Issue #14: a bread bought on the settlement card, and the round after it.
            foreach (var label in InvestRound()) yield return label;
            // Issue #14: the bread picture in the order bubble, for every bread a guest can order.
            foreach (var label in BubbleRound()) yield return label;
            // Issue #4 section 8: the wave and the walk, judged on joints that move.
#if UNITY_STANDALONE_LINUX
            if (!uiReview)
                foreach (var label in MotionRound()) yield return label;
#endif
        }

#if UNITY_STANDALONE_LINUX
        IEnumerator Start()
        {
            if (!isolated) yield break;
            yield return null;
            if (Environment.GetCommandLineArgs().Contains("-village-music-check"))
            {
                yield return RecordVillageMusic();
                yield break;
            }
            yield return RunChecks();
        }
#endif

        IEnumerator RunChecks()
        {
            // By default the full rush runs at the two film sizes. UI review covers it on every device.
            var frames = (tradeOnly ? InspectTrading() : shopOnly ? TradingDay() : Round()).GetEnumerator();
            if (tradeFilm) Directory.CreateDirectory(Path.Combine(captures,"decisions"));
            var end = new WaitForEndOfFrame();
            frame = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var film = !uiReview && Screen.width == Acceptance.WideWidth;
            if (film) Directory.CreateDirectory(Path.Combine(captures,"motion"));
            for (;;)
            {
                bool more;
                try { more = frames.MoveNext(); }
                catch (Exception e)
                {
                    CheckFailed(e);
                    break;
                }
                if (!more)
                {
                    if (ovenFrame != null) Destroy(ovenFrame);
                    Debug.Log($"Bakery sequence {Screen.width} frames={ovenFrames}");
                    Debug.Log($"Bakery complete {Screen.width} shots {shotCount} film {movieFrame}");
                    try { CheckDone(); }
                    catch (Exception e) { CheckFailed(e); }
                    break;
                }
                if (uiReview && frames.Current==null && !NeedRenderedStep()) continue;
                yield return end;
                try
                {
                    if (tradeFilm) StoreDecisionFrame(frames.Current);
                    else Capture(frames.Current,film && First);
                    if (uiReview && measure!=null && printed==null) HideLetters();
                }
                catch (Exception e)
                {
                    CheckFailed(e);
                    break;
                }
                if (uiReview && measure!=null && !storePaper)
                {
                    yield return null;
                    yield return end;
                    try
                    {
                        frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
                        MeasurePaper(frame.GetPixels32());
                    }
                    catch (Exception e)
                    {
                        CheckFailed(e);
                        break;
                    }
                }
                yield return null;
            }
        }
    }
}
#endif
