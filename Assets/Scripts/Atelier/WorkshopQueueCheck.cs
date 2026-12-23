#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // Issue #14: the second and third guests of the queue in 3D. Played after the regular 12-shot day
    // and before the onboarding pass, on day 2 at both widths. The shots go to queue/ and
    // docs/renders/queue/, never to the numbered sequence, the oven crops or the motion frames.
    public sealed partial class WorkshopEntry
    {
        public static readonly string[] QueueShots = { "queue-2", "queue-3", "queue-oven", "queue-advance" };
        // Share of their own pixels a guest keeps: the guest at the counter nearly whole, a guest in
        // line enough to read face and coat behind the one in front.
        const float MinHeadShown = .9f, MinLineShown = .35f;
        bool queueRun;
        int queueShots;
        float maxLineHeading;
        int lineSteps;

        // The box of every part of a model that is drawn. For a rigid part this is Renderer.bounds: the
        // upright box in its own frame, and the box in the room around the corners of that. The bounds
        // of a skin are the farthest it may ever reach, so its points are posed on the joints as they
        // stand now and boxed by the same rule. The rigid original under a skin is not drawn.
        static IEnumerable<(Renderer part, Bounds box)> Boxes(Transform model)
        {
            foreach (var part in model.GetComponentsInChildren<Renderer>())
            {
                if (!part.enabled) continue;
                if (!(part is SkinnedMeshRenderer skin)) { yield return (part,part.bounds); continue; }
                var bones = skin.bones;
                var rest = skin.sharedMesh.bindposes;
                var joints = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++) joints[i] = model.worldToLocalMatrix * bones[i].localToWorldMatrix * rest[i];
                var points = skin.sharedMesh.vertices;
                var weights = skin.sharedMesh.boneWeights;
                var low = Vector3.positiveInfinity;
                var high = Vector3.negativeInfinity;
                for (int i = 0; i < points.Length; i++)
                {
                    var w = weights[i];
                    var p = joints[w.boneIndex0].MultiplyPoint3x4(points[i])*w.weight0 + joints[w.boneIndex1].MultiplyPoint3x4(points[i])*w.weight1 +
                        joints[w.boneIndex2].MultiplyPoint3x4(points[i])*w.weight2 + joints[w.boneIndex3].MultiplyPoint3x4(points[i])*w.weight3;
                    low = Vector3.Min(low,p);
                    high = Vector3.Max(high,p);
                }
                var box = new Bounds(model.TransformPoint((low+high)*.5f),Vector3.zero);
                for (int i = 0; i < 8; i++)
                    box.Encapsulate(model.TransformPoint(new Vector3((i&1) == 0 ? low.x : high.x,(i&2) == 0 ? low.y : high.y,(i&4) == 0 ? low.z : high.z)));
                yield return (part,box);
            }
        }

        // Plan radius at the model's own heading, from its upright bounds (no diagonal corner).
        static float Radius(Transform model)
        {
            var turn = model.rotation;
            model.rotation = Quaternion.identity;
            var centre = model.position;
            float r = 0;
            foreach (var (_, box) in Boxes(model))
                r = Mathf.Max(r, Mathf.Abs(box.min.x - centre.x), Mathf.Abs(box.max.x - centre.x),
                    Mathf.Abs(box.min.z - centre.z), Mathf.Abs(box.max.z - centre.z));
            model.rotation = turn;
            return r;
        }

        // Screen box of all eight corners of a model's bounds. It must sit whole inside the safe area
        // and the edge guide.
        Rect ScreenBox(Transform model, string name)
        {
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            float guide = ShopHud.EdgeGuide(Screen.dpi/160);
            foreach (var (part, box) in Boxes(model))
            {
                Need(part.isVisible, "Not rendered " + name);
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i&1) == 0 ? box.min.x : box.max.x,
                        (i&2) == 0 ? box.min.y : box.max.y, (i&4) == 0 ? box.min.z : box.max.z);
                    var pixel = lens.WorldToScreenPoint(corner);
                    Need(pixel.z > 0 && Safe.Contains(pixel), $"Clipped {name} {pixel}");
                    Need(pixel.x >= guide && pixel.x <= Screen.width - guide, $"{name} past the edge guide {pixel}");
                    xMin = Mathf.Min(xMin,pixel.x); xMax = Mathf.Max(xMax,pixel.x);
                    yMin = Mathf.Min(yMin,pixel.y); yMax = Mathf.Max(yMax,pixel.y);
                }
            }
            return Rect.MinMaxRect(xMin,yMin,xMax,yMax);
        }

        // Like PotShown: the model drawn alone on magenta gives its outline, and the scene with and
        // without it shows which of those pixels it still owns.
        float Shown(Transform model, RenderTexture target, Texture2D read)
        {
            var parts = model.GetComponentsInChildren<Renderer>();
            var layers = parts.Select(r => r.gameObject.layer).ToArray();
            int mask = lens.cullingMask;
            var clear = lens.clearFlags;
            var backdrop = lens.backgroundColor;
            Color32[] alone, bare;
            try
            {
                foreach (var r in parts) r.gameObject.layer = PotLayer;
                // A skin takes its pose once a frame, so it is left out by its layer and never switched off.
                lens.cullingMask = mask & ~(1 << PotLayer);
                bare = Grab(target,read);
                lens.cullingMask = 1 << PotLayer;
                lens.clearFlags = CameraClearFlags.SolidColor;
                lens.backgroundColor = Color.magenta;
                alone = Grab(target,read);
            }
            finally
            {
                for (int i = 0; i < parts.Length; i++) parts[i].gameObject.layer = layers[i];
                lens.cullingMask = mask;
                lens.clearFlags = clear;
                lens.backgroundColor = backdrop;
            }
            var full = Grab(target,read);
            int own = 0, shown = 0;
            for (int i = 0; i < alone.Length; i++)
            {
                if (Backdrop(alone[i])) continue;
                own++;
                if (!Same(full[i],bare[i])) shown++;
            }
            Need(own > 0, "Draws no pixels: " + model.name);
            return (float)shown / own;
        }

        List<(WaitingLine.Walker walker, Transform model)> InLine() =>
            counter.Line.Walkers.Select(w => (w, counter.DrawnFor(w))).ToList();

        bool Settled => counter.Line.Walkers.All(w => w.Standing && w.Place > 0) &&
            counter.Line.Walkers.Count == Math.Max(0, day.Waiting - 1);

        // Each walking guest faces where they go, within the same 45 degrees as the baker.
        void CheckLineSteps(Dictionary<WaitingLine.Walker,Vector3> before)
        {
            foreach (var (w, model) in InLine())
            {
                Need(model != null && model.gameObject.activeInHierarchy, "Guest in line is not drawn");
                if (before.TryGetValue(w,out var last) && w.Moving)
                {
                    var step = model.position - last;
                    step.y = 0;
                    if (step.sqrMagnitude > 1e-8f)
                    {
                        var facing = model.forward;
                        facing.y = 0;
                        float angle = Vector3.Angle(step,facing);
                        maxLineHeading = Mathf.Max(maxLineHeading,angle);
                        lineSteps++;
                        Need(Acceptance.HeadingMatches(angle), $"Guest in line walks sideways {angle:F1} at ({w.X:F2},{w.Z:F2})");
                    }
                }
                before[w] = model.position;
            }
        }

        void CheckQueue(string label)
        {
            var line = InLine().Where(p => p.walker.Place > 0).ToList();
            Need(line.Count == day.Waiting - 1 || label == "queue-advance", $"Line shows {line.Count} for {day.Waiting} waiting");
            Need(view.Queued == line.Count > 0, "Bubble does not follow the line");
            var shift = hud.Safe.Find("Shift");
            var controls = shift.Cast<Transform>().Where(t => t.gameObject.activeSelf).ToList();
            var ticket = shift.Find("Ticket");
            var boxes = new List<string>();
            var target = new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
            var read = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var lensTarget = lens.targetTexture;
            float headShown = 1, potShown = 1;
            var shares = new List<string>();
            try
            {
                lens.targetTexture = target;
                foreach (var (w, model) in line)
                {
                    string name = $"guest in place {w.Place}";
                    // Standing side on to the screen, looking at the counter.
                    Need(!w.Standing || Mathf.Abs(Mathf.DeltaAngle(model.eulerAngles.y,-WaitingLine.StandYaw)) < .1f,
                        $"{name} faces {model.eulerAngles.y:F1}");
                    var box = ScreenBox(model,name);
                    foreach (var c in controls)
                        Need(!box.Overlaps(BoundsOf(c)), $"{c.name} covers the {name} {box} {BoundsOf(c)}");
                    float share = Shown(model,target,read);
                    Need(share >= MinLineShown, $"{name} hidden: {share:F2}");
                    shares.Add($"p{w.Place}={share:F2}");
                    boxes.Add($"p{w.Place}={box.xMin:F0}..{box.xMax:F0}x{box.yMin:F0}..{box.yMax:F0}");
                }
                if (view.Visitor != null && view.Visitor.gameObject.activeInHierarchy)
                {
                    headShown = Shown(view.Visitor,target,read);
                    Need(headShown >= MinHeadShown, $"Guest at the counter hidden by the line: {headShown:F2}");
                }
                // The first decoration keeps its own view with a full line in front of the counter.
                bool placed = view.Pot.gameObject.activeSelf;
                view.Pot.gameObject.SetActive(true);
                try
                {
                    potShown = PotShown(target,read);
                    Need(potShown >= MinPotShown, $"Pot hidden by the line: {potShown:F2}");
                }
                finally { view.Pot.gameObject.SetActive(placed); }
            }
            finally
            {
                lens.targetTexture = lensTarget;
                RenderTexture.active = null;
                Destroy(target);
                Destroy(read);
            }

            // Plan view: nobody stands in anybody, nor in the pot.
            var bodies = line.Select(p => (name: "place " + p.walker.Place, model: p.model)).ToList();
            if (view.Visitor != null && view.Visitor.gameObject.activeInHierarchy) bodies.Add(("counter", view.Visitor));
            float minGap = float.PositiveInfinity;
            for (int a = 0; a < bodies.Count; a++)
            {
                var pa = bodies[a].model.position;
                float ra = Radius(bodies[a].model);
                var pot = view.Pot.position;
                float potGap = new Vector2(pa.x-pot.x,pa.z-pot.z).magnitude - ra - Radius(view.Pot);
                Need(potGap >= 0, $"{bodies[a].name} stands in the pot: {potGap:F3}");
                for (int b = a+1; b < bodies.Count; b++)
                {
                    var pb = bodies[b].model.position;
                    float gap = new Vector2(pa.x-pb.x,pa.z-pb.z).magnitude;
                    minGap = Mathf.Min(minGap,gap);
                    Need(gap >= WaitingLine.Spacing*.95f, $"{bodies[a].name} and {bodies[b].name} overlap: {gap:F3}");
                }
            }
            if (ticket.gameObject.activeSelf)
            {
                var bubble = BoundsOf(ticket);
                var meter = shift.Find("Oven timer");
                Need(!meter.gameObject.activeSelf || !bubble.Overlaps(BoundsOf(meter)), "Lifted bubble covers the oven gauge");
                var head = view.Visitor != null && view.Visitor.gameObject.activeInHierarchy ? ScreenBox(view.Visitor,"counter guest") : default;
                // The tail still points at the guest who ordered.
                Need(head.width == 0 || bubble.center.x > head.xMin && bubble.center.x < head.xMax + bubble.width*.25f,
                    $"Bubble away from the guest at the counter {bubble} {head}");
            }
            CheckLayout();
            Debug.Log($"Bakery queue shot {Screen.width} {label} {day.Phase} waiting={day.Waiting} " +
                      $"head={headShown:F2} {string.Join(" ",shares)} pot={potShown:F2} minGap={minGap:F3} " +
                      $"bubble={(ticket.gameObject.activeSelf ? BoundsOf(ticket).ToString() : "hidden")} {string.Join(" ",boxes)}");
        }

        void QueueShot(string label)
        {
            if (label == null) return;
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            var folder = Directory.CreateDirectory(Path.Combine(captures,"queue"));
            File.WriteAllBytes(Path.Combine(folder.FullName,label + ".png"),frame.EncodeToPNG());
            var review = Directory.CreateDirectory(Path.Combine(captures,"docs","renders","queue"));
            File.WriteAllBytes(Path.Combine(review.FullName,label + ".jpg"),frame.EncodeToJPG(80));
            Need(label == QueueShots[queueShots], "Queue shot out of order " + label);
            queueShots++;
            var pixels = frame.GetPixels32();
            Need(pixels.Count(c => c.r > 248 && c.b > 248 && c.g < 10) <= Acceptance.MaxMissingShaderPixels, "Missing shader " + label);
            Need(pixels.Where((c,i) => i%149==0).Select(c => c.r).Distinct().Count() >= Acceptance.MinRedLevels,"Empty frame " + label);
            CheckQueue(label);
        }

        IEnumerable<string> QueueRound()
        {
            queueRun = true;
            Need(day.Day == 2 && day.Round == 1 && day.Phase == Service.Order && day.Waiting == 1, "Expected one guest on day 2");
            var before = new Dictionary<WaitingLine.Walker,Vector3>();
            // Take the order, so the guest at the counter keeps their place, and keep the dough while
            // two more guests come in and line up.
            Click(hud.Action);
            int n = 0;
            bool two = false;
            while (true)
            {
                Need(++n <= 2400, $"Line did not fill: waiting={day.Waiting} {day.Phase}");
                Need(!day.Settling, "Round ended before the line filled");
                if (!path.Travelling && !day.Busy && day.Phase == Service.Order) Click(hud.Action);
                Simulate();
                CheckLineSteps(before);
                if (!two && day.Waiting == 2 && Settled)
                {
                    two = true;
                    yield return "queue-2";
                    continue;
                }
                if (day.Waiting == 3 && Settled) break;
                yield return null;
            }
            yield return "queue-3";

            // Serve the guest at the counter with the line waiting. The bubble stays clear of the gauge.
            bool oven = false;
            for (n = 0; day.Phase != Service.Thanks; n++)
            {
                Need(n <= 2400 && !day.Settling, "Stalled with a full line " + day.Phase);
                if (!path.Travelling && !day.Busy)
                {
                    switch (day.Phase)
                    {
                        case Service.Dough:
                        case Service.Bread: Click(hud.Action); break;
                        case Service.Baking:
                            if (day.CanFan || day.CanTake && day.Heat == BakeGrade.Perfect && day.Elapsed >= day.BakeMs)
                                Click(hud.Action);
                            break;
                    }
                }
                Simulate();
                CheckLineSteps(before);
                if (!oven && day.Phase == Service.Baking && day.CanFan && day.Waiting == 3)
                {
                    oven = true;
                    yield return "queue-oven";
                    continue;
                }
                yield return null;
            }
            Need(oven, "No oven view with the line");

            // The guest leaves; the next walks from place 1 to the counter and the line moves up.
            bool walked = false;
            int version = counter.Line.HeadVersion;
            float from = -1;
            for (n = 0; !walked || counter.Line.HeadWalking || !Settled; n++)
            {
                Need(n <= 600 && !day.Settling, "Line did not move up");
                Simulate();
                CheckLineSteps(before);
                var promoted = counter.Line.Walkers.FirstOrDefault(w => w.Place == 0);
                if (promoted != null && from < 0) from = promoted.Distance;
                if (!walked && promoted != null && promoted.Distance - from > .45f)
                {
                    walked = true;
                    Need(counter.Line.HeadVersion == version + 1 && !counter.Line.HeadFromDoor, "Next guest came from the door");
                    Need(view.Visitor == null, "Two guests drawn at the counter");
                    yield return "queue-advance";
                    continue;
                }
                yield return null;
            }
            var stand = BakehouseView.World(CounterScene.WaitX,0,CounterScene.WaitZ);
            Need(view.Visitor != null && Vector2.Distance(new Vector2(view.Visitor.position.x,view.Visitor.position.z),
                new Vector2(stand.x,stand.z)) < .01f, "Next guest did not take the counter in place");
            Need(day.Waiting == 2 && counter.Line.Walkers.Single().Place == 1, "Line did not move up by one");
            Need(lineSteps > 0, "No walking guest in line");
            Debug.Log($"Bakery queue {Screen.width} complete shots={queueShots} steps={lineSteps} maxDeg={maxLineHeading:F2}");
            queueRun = false;
        }
    }
}
#endif
