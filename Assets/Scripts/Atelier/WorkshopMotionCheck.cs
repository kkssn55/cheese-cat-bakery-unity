#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // Issue #4 section 8, motion sign-off. Played last at both widths. The baker is drawn alone in
    // front of plain paper with the game's own camera, model, clips and BakerPose, and is judged on
    // what its joints do over time, never on one still: the elbow, wrist and shoulder of the waving
    // forepaw 30 times a second, the picture itself over every fifth of a second, and how far a planted
    // hind paw drifts during a step. The stills (four directions) and the film frames it writes are
    // for the reviewer; they go to docs/renders/motion and motion-wave, never to the numbered sequence.
    public sealed partial class WorkshopEntry
    {
        const int StudioLayer = 29, StudioSide = 300, FilmRate = 20;
        // The view is 2.2 floor units square, centred on the middle of the baker.
        const float StudioPitch = 10, StudioHalf = 1.1f, StudioCentre = .93f, FilmLead = .5f;
        static readonly Color32 StudioPaper = new Color32(246,240,226,255);
        // Front, one side, back, the other side.
        static readonly float[] Turns = { 0, 90, 180, 270 };
        bool motionRun;

        static bool Paper(Color32 c) =>
            Mathf.Abs(c.r - StudioPaper.r) + Mathf.Abs(c.g - StudioPaper.g) + Mathf.Abs(c.b - StudioPaper.b) <= 6;

        // One view of the baker turned on the spot. The whole baker has to be in it.
        Color32[] StudioView(float turn, RenderTexture target, Texture2D read, string name)
        {
            view.Baker.rotation = Quaternion.Euler(0,turn,0);
            var pixels = Grab(target,read);
            int drawn = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (Paper(pixels[i])) continue;
                drawn++;
                int x = i % StudioSide, y = i / StudioSide;
                Need(x > 0 && y > 0 && x < StudioSide-1 && y < StudioSide-1, $"Baker leaves the studio view {name} {turn}");
            }
            Need(drawn * 10 >= pixels.Length, $"Baker missing from the studio view {name} {turn}: {drawn}");
            return pixels;
        }

        static void Paste(Texture2D sheet, int column, Color32[] pixels) =>
            sheet.SetPixels32(column*StudioSide,0,StudioSide,StudioSide,pixels);

        // The pose the baker was drawn in last, from the four directions, side by side. Answers the front.
        Color32[] StudioSheet(string name, RenderTexture target, Texture2D read, string folder)
        {
            var sheet = new Texture2D(StudioSide*Turns.Length,StudioSide,TextureFormat.RGB24,false);
            try
            {
                Color32[] front = null;
                for (int i = 0; i < Turns.Length; i++)
                {
                    var pixels = StudioView(Turns[i],target,read,name);
                    // The back is not the front again.
                    if (i == 0) front = pixels;
                    else Need(Changed(front,pixels) > 0, $"Studio view {name} {Turns[i]} repeats the front");
                    Paste(sheet,i,pixels);
                }
                File.WriteAllBytes(Path.Combine(folder,name+".jpg"),sheet.EncodeToJPG(90));
                return front;
            }
            finally { Destroy(sheet); }
        }

        // Two pictures that should show different poses do.
        static void Differ(Color32[] a, Color32[] b, string what) =>
            Need(Changed(a,b) >= Acceptance.MinMovingPixelShare * a.Length, $"{what} show one pose: {Changed(a,b)} pixels differ");

        static int Changed(Color32[] a, Color32[] b)
        {
            int n = 0;
            for (int i = 0; i < a.Length; i++)
                if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 24) n++;
            return n;
        }

        // 0 with the joint straight.
        static float Flex(Transform a, Transform b, Transform c) => Vector3.Angle(b.position - a.position, c.position - b.position);

        // Farthest a planted hind paw drifts over the floor during one step. The walk clip stays on the
        // spot; the baker moves BakerPath.Stride along its facing in each BakerPath.WalkPeriod.
        float FootSlip(Transform foot, out int planted)
        {
            int n = Acceptance.WalkSamplesPerStep;
            var height = new float[n];
            var along = new float[n];
            for (int i = 0; i < n; i++)
            {
                view.Pose.Play("Walk",i * BakerPath.WalkPeriod / n,1);
                var local = Quaternion.Inverse(view.Baker.rotation) * (foot.position - view.Baker.position);
                height[i] = local.y;
                along[i] = local.z + BakerPath.Stride * i / n;
            }
            float low = height.Min();
            var down = height.Select(h => h - low <= Acceptance.StanceLift).ToArray();
            planted = down.Count(d => d);
            Need(planted > 0 && planted < n, $"{foot.name} is never planted or never lifted: {planted}/{n}");
            // Start in the air, so a stance that runs over the end of the clip stays in one piece.
            int start = Array.FindIndex(down, d => !d);
            float slip = 0, near = float.PositiveInfinity, far = float.NegativeInfinity;
            for (int k = 0; k <= n; k++)
            {
                int i = (start + k) % n;
                if (k < n && down[i])
                {
                    float at = along[i] + (start + k >= n ? BakerPath.Stride : 0);
                    near = Mathf.Min(near,at);
                    far = Mathf.Max(far,at);
                    continue;
                }
                if (far >= near) slip = Mathf.Max(slip,far - near);
                near = float.PositiveInfinity;
                far = float.NegativeInfinity;
            }
            return slip;
        }

        // The joints are read as soon as they are posed. A skinned mesh takes its pose once a frame,
        // so every pose that is drawn waits for the frame first: pose, yield, then draw.
        IEnumerable<string> SignMotion(RenderTexture target, Texture2D read)
        {
            var pose = view.Pose;
            Transform arm = pose.Bone("Arm_R"), elbow = pose.Bone("Elbow_R"), paw = pose.Bone("Paw_R");
            Transform footL = pose.Bone("Foot_L"), footR = pose.Bone("Foot_R");
            Need(arm && elbow && paw && footL && footR, "Missing a joint of the rig");
            var folder = Directory.CreateDirectory(Path.Combine(captures,"docs","renders","motion")).FullName;
            bool wide = Screen.width == Acceptance.WideWidth;

            // The wave, joint by joint, as the baker plays it.
            int rate = Acceptance.MotionSamplesPerSecond, count = Mathf.RoundToInt(WaveArm.Seconds * rate);
            var bend = new List<float>();
            var lift = new List<float>();
            var up = new List<float>();
            var flick = new List<float>();
            int most = 0, least = -1;
            float highest = float.NegativeInfinity;
            view.Baker.rotation = Quaternion.identity;
            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)rate;
                pose.Play("Wave",t,1);
                float e = Flex(arm,elbow,paw);
                // 0 with the upper arm hanging straight down, 180 straight up.
                float s = Vector3.Angle(elbow.position - arm.position, Vector3.down);
                float w = pose.BendSign * Mathf.DeltaAngle(0,paw.localEulerAngles.z);
                float h = paw.position.y - view.Baker.position.y;
                bend.Add(e);
                lift.Add(s);
                if (e > bend[most]) most = i;
                if (t >= WaveArm.RaiseEnd && t <= WaveArm.LowerStart)
                {
                    up.Add(e);
                    flick.Add(w);
                    if (least < 0 || e < bend[least]) least = i;
                    highest = Mathf.Max(highest,paw.position.y - elbow.position.y);
                }
                if (i % 3 == 0)
                    Debug.Log($"Bakery motion wave {Screen.width} t={t:F2} shoulder={s:F1} elbow={e:F1} wrist={w:F1} paw={h:F3}");
            }
            float slack = Acceptance.MotionSlackDegrees;
            int turns = MotionTrace.Reversals(up,slack);
            int still = Mathf.Max(MotionTrace.LongestStill(up,slack),MotionTrace.LongestStill(flick,slack));
            Need(MotionTrace.Range(bend) >= Acceptance.MinWaveElbowSwing,
                $"The wave's elbow swings only {MotionTrace.Range(bend):F1} degrees");
            Need(turns >= Acceptance.MinWaveReversals, $"The wave's forearm turns round only {turns} times");
            Need(MotionTrace.Range(flick) >= Acceptance.MinWavePawSwing,
                $"The wave's paw swings only {MotionTrace.Range(flick):F1} degrees about the wrist");
            Need(still <= Mathf.FloorToInt(Acceptance.MaxWaveStillSeconds * rate),
                $"The waving forepaw holds still for {still / (float)rate:F2} s");
            Need(highest > 0, "The waving paw never rises above its elbow");
            Need(Mathf.Abs(bend[0] - bend[count]) <= .5f, "The wave does not end as it starts");

            // Four directions of the wave at its greatest bend and at the other end of the swing.
            pose.Play("Wave",most / (float)rate,1);
            yield return null;
            var bent = StudioSheet("wave-bent",target,read,folder);
            pose.Play("Wave",least / (float)rate,1);
            yield return null;
            var open = StudioSheet("wave-open",target,read,folder);
            Differ(bent,open,"The two stills of the wave");

            // The walk: how far a planted paw drifts, and one stride from the four directions.
            view.Baker.rotation = Quaternion.identity;
            float slipL = FootSlip(footL,out int plantedL), slipR = FootSlip(footR,out int plantedR);
            float slip = Mathf.Max(slipL,slipR);
            Need(slip <= Acceptance.MaxFootSlip, $"A planted paw slips {slip:F3} floor units in the walk");
            int stride = 0;
            float widest = float.NegativeInfinity;
            for (int i = 0; i < Acceptance.WalkSamplesPerStep; i++)
            {
                pose.Play("Walk",i * BakerPath.WalkPeriod / Acceptance.WalkSamplesPerStep,1);
                float apart = Mathf.Abs(footL.position.z - footR.position.z);
                if (apart <= widest) continue;
                widest = apart;
                stride = i;
            }
            pose.Play("Walk",stride * BakerPath.WalkPeriod / Acceptance.WalkSamplesPerStep,1);
            yield return null;
            Differ(open,StudioSheet("walk-stride",target,read,folder),"The wave and the walk");

            // The film, as the welcome screen plays it: idle, the wave with its blend in, idle again.
            // Front and three quarters from the waving side. The picture must keep changing while the
            // paw is up.
            view.Baker.rotation = Quaternion.identity;
            pose.Play("Wave",WaveArm.RaiseEnd,1);
            float side = Vector3.Dot(paw.position - view.Baker.position,Vector3.right) > 0 ? -40 : 40;
            var film = wide ? Directory.CreateDirectory(Path.Combine(captures,"motion-wave")).FullName : null;
            var pair = new Texture2D(StudioSide*2,StudioSide,TextureFormat.RGB24,false);
            var fronts = new List<Color32[]>();
            int frames = Mathf.RoundToInt((FilmLead*2 + WaveArm.Seconds) * FilmRate);
            int apartFrames = Mathf.RoundToInt(Acceptance.MaxWaveStillSeconds * FilmRate);
            float moving = float.PositiveInfinity;
            try
            {
                pose.Play("Idle",0,1);
                for (int f = 0; f < frames; f++)
                {
                    float t = f / (float)FilmRate - FilmLead;
                    bool waving = t >= 0 && t < WaveArm.Seconds;
                    pose.Play(waving ? "Wave" : "Idle",waving ? t : t < 0 ? t + FilmLead : t - WaveArm.Seconds,1f/FilmRate);
                    yield return null;
                    var front = StudioView(0,target,read,"film");
                    Paste(pair,0,front);
                    Paste(pair,1,StudioView(side,target,read,"film"));
                    if (film != null) File.WriteAllBytes(Path.Combine(film,$"w{f:D3}.jpg"),pair.EncodeToJPG(88));
                    if (!waving || t < WaveArm.RaiseEnd || t > WaveArm.LowerStart)
                    {
                        fronts.Clear();
                        continue;
                    }
                    fronts.Add(front);
                    if (fronts.Count <= apartFrames) continue;
                    moving = Mathf.Min(moving,Changed(fronts[fronts.Count-1-apartFrames],front) / (float)front.Length);
                }
            }
            finally { Destroy(pair); }
            Need(!float.IsInfinity(moving) && moving >= Acceptance.MinMovingPixelShare,
                $"The picture stops while the paw is up: {moving*100:F2}% changes");

            Debug.Log($"Bakery motion {Screen.width} complete elbow={bend.Min():F1}..{bend.Max():F1} swing={MotionTrace.Range(bend):F1} " +
                      $"turns={turns} wrist={flick.Min():F1}..{flick.Max():F1} shoulder={lift.Min():F1}..{lift.Max():F1} " +
                      $"still={still / (float)rate:F2}s moving={moving*100:F2}% slip={slip:F3} left={slipL:F3}/{plantedL} right={slipR:F3}/{plantedR} " +
                      $"stride={BakerPath.Stride} period={BakerPath.WalkPeriod} stills=3 film={(film == null ? 0 : frames)}");
        }

        IEnumerable<string> MotionRound()
        {
            motionRun = true;
            yield return null;
            var parts = view.Baker.GetComponentsInChildren<Renderer>(true);
            var layers = parts.Select(r => r.gameObject.layer).ToArray();
            var lensAt = lens.transform.position;
            var lensTurn = lens.transform.rotation;
            float lensSize = lens.orthographicSize;
            int mask = lens.cullingMask;
            var clear = lens.clearFlags;
            var backdrop = lens.backgroundColor;
            var lensTarget = lens.targetTexture;
            var stand = view.Baker.position;
            var facing = view.Baker.rotation;
            var scale = view.Baker.localScale;
            var target = new RenderTexture(StudioSide,StudioSide,24,RenderTextureFormat.ARGB32);
            var read = new Texture2D(StudioSide,StudioSide,TextureFormat.RGB24,false);
            try
            {
                foreach (var r in parts) r.gameObject.layer = StudioLayer;
                lens.cullingMask = 1 << StudioLayer;
                lens.clearFlags = CameraClearFlags.SolidColor;
                lens.backgroundColor = StudioPaper;
                lens.targetTexture = target;
                view.Baker.localScale = Vector3.one;
                view.Baker.position = BakehouseView.World(0,.006f,1.22f);
                var q = Quaternion.Euler(StudioPitch,180,0);
                lens.orthographicSize = StudioHalf;
                lens.transform.SetPositionAndRotation(view.Baker.position + Vector3.up * StudioCentre + q * Vector3.back * 16,q);
                foreach (var step in SignMotion(target,read)) yield return step;
            }
            finally
            {
                for (int i = 0; i < parts.Length; i++) parts[i].gameObject.layer = layers[i];
                lens.cullingMask = mask;
                lens.clearFlags = clear;
                lens.backgroundColor = backdrop;
                lens.targetTexture = lensTarget;
                lens.orthographicSize = lensSize;
                lens.transform.SetPositionAndRotation(lensAt,lensTurn);
                view.Baker.localScale = scale;
                view.Baker.SetPositionAndRotation(stand,facing);
                RenderTexture.active = null;
                Destroy(target);
                Destroy(read);
            }
            yield return null;
            motionRun = false;
        }
    }
}
#endif
