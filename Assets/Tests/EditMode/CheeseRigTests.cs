using System.Collections.Generic;
using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CheeseCat.Tests
{
    public sealed class CheeseRigTests
    {
        const string Path = "Assets/Models/Atelier/Cheese.glb";
        static readonly string[] Clips = { "Idle", "Walk", "Wave", "Knead", "Carry", "CarryWalk", "Serve", "Cheer" };

        [Test]
        public void EverySkinnedPartHasTheSameSkeleton()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            Assert.That(model, Is.Not.Null);
            var parts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.That(parts.Length, Is.EqualTo(Acceptance.SkinnedParts));
            foreach (var part in parts)
            {
                Assert.That(part.bones.Length, Is.EqualTo(Acceptance.JointCount), part.name);
                Assert.That(part.bones.All(b => b != null), Is.True);
                Assert.That(part.sharedMesh.bindposes.Length, Is.EqualTo(Acceptance.JointCount));
                Assert.That(part.bones, Is.EqualTo(parts[0].bones));
            }
            var joints = parts[0].bones.ToDictionary(b => b.name);
            Assert.That(joints["Tail03"].parent, Is.EqualTo(joints["Tail02"]));
            Assert.That(joints["Tail02"].parent, Is.EqualTo(joints["Tail01"]));
            Assert.That(joints["Bell"].parent, Is.EqualTo(joints["Fold"]));
            foreach (var side in new[] { "L", "R" })
            {
                Assert.That(joints["Ear_" + side].parent, Is.EqualTo(joints["Head"]));
                Assert.That(joints["Eye_" + side].parent, Is.EqualTo(joints["Head"]));
            }
        }

        [Test]
        public void AllEightClipsActuallyMoveTheImportedCharacter()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>().ToArray();
            Assert.That(clips.Length, Is.EqualTo(Acceptance.ClipCount));
            Assert.That(clips.Select(c => c.name), Is.EquivalentTo(Clips));
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Path));
            try
            {
                var joints = model.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                foreach (var clip in clips)
                {
                    Assert.That(clip.length, Is.GreaterThan(Acceptance.MinClipSecondsExclusive), clip.name);
                    clip.SampleAnimation(model, 0);
                    var initial = joints.Select(b => b.position).ToArray();
                    float distance = 0;
                    for (int i = 1; i <= Acceptance.SamplesPerClip; i++)
                    {
                        clip.SampleAnimation(model, i * clip.length / Acceptance.SamplesPerClip);
                        for (int j = 0; j < joints.Length; j++)
                            distance = Mathf.Max(distance, Vector3.Distance(joints[j].position, initial[j]));
                    }
                    Assert.That(distance, Is.GreaterThan(Acceptance.MinJointTravelExclusive), clip.name);
                }
            }
            finally { Object.DestroyImmediate(model); }
        }

        static float Bend(Transform arm, Transform elbow, Transform paw) =>
            Vector3.Angle(elbow.position - arm.position, paw.position - elbow.position);

        // Issue #4 section 8. Signed off on the joints of the imported rig over the whole clip,
        // sampled 30 times a second: the forearm swings from the elbow and turns round, the paw
        // swings about the wrist, and nothing holds still while the paw is up.
        [Test]
        public void TheWaveSwingsTheForearmFromTheElbow()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>().ToArray();
            var wave = clips.Single(c => c.name == "Wave");
            Assert.That(wave.length, Is.EqualTo(WaveArm.Seconds).Within(.001f));
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Path));
            try
            {
                var pose = new BakerPose(model, clips);
                Transform arm = pose.Joint("Arm_R"), elbow = pose.Joint("Elbow_R"), paw = pose.Joint("Paw_R");
                Transform otherElbow = pose.Joint("Elbow_L"), head = pose.Joint("Head");
                Assert.That(new[] { arm, elbow, paw, otherElbow, head }.All(j => j != null), Is.True);
                int rate = Acceptance.MotionSamplesPerSecond, count = Mathf.RoundToInt(WaveArm.Seconds * rate);
                var clipOnly = new List<float>();
                var bent = new List<float>();
                var waving = new List<float>();
                var flick = new List<float>();
                float highest = float.NegativeInfinity;
                for (int i = 0; i <= count; i++)
                {
                    float t = i / (float)rate;
                    // The clip as imported: a straight arm swung from the shoulder.
                    wave.SampleAnimation(model, t);
                    clipOnly.Add(Bend(arm, elbow, paw));
                    var left = otherElbow.localRotation;
                    var look = head.localRotation;
                    // The same moment as the baker plays it.
                    pose.Play("Wave", t, 0);
                    float angle = Bend(arm, elbow, paw);
                    bent.Add(angle);
                    float swing = Mathf.DeltaAngle(0, paw.localEulerAngles.z);
                    if (t >= WaveArm.RaiseEnd && t <= WaveArm.LowerStart)
                    {
                        waving.Add(angle);
                        flick.Add(swing);
                        highest = Mathf.Max(highest, Vector3.Dot(paw.position - elbow.position, model.transform.up));
                    }
                    // Only the right forepaw changes.
                    Assert.That(Quaternion.Angle(otherElbow.localRotation, left), Is.LessThan(.01f), "left elbow at " + t);
                    Assert.That(Quaternion.Angle(head.localRotation, look), Is.LessThan(.01f), "head at " + t);
                }
                Assert.That(MotionTrace.Range(clipOnly), Is.LessThan(20), "the imported clip alone");
                Assert.That(MotionTrace.Range(bent), Is.GreaterThanOrEqualTo(Acceptance.MinWaveElbowSwing));
                Assert.That(MotionTrace.Reversals(waving, Acceptance.MotionSlackDegrees),
                    Is.GreaterThanOrEqualTo(Acceptance.MinWaveReversals));
                Assert.That(MotionTrace.Range(flick), Is.GreaterThanOrEqualTo(Acceptance.MinWavePawSwing));
                int still = Mathf.FloorToInt(Acceptance.MaxWaveStillSeconds * rate);
                Assert.That(MotionTrace.LongestStill(waving, Acceptance.MotionSlackDegrees), Is.LessThanOrEqualTo(still));
                Assert.That(MotionTrace.LongestStill(flick, Acceptance.MotionSlackDegrees), Is.LessThanOrEqualTo(still));
                // The bend lifts the paw above the elbow, on whichever side the importer put the arm.
                Assert.That(highest, Is.GreaterThan(0));
                // The clip starts and ends as before, so it still loops and blends into the next action.
                Assert.That(bent[0], Is.EqualTo(clipOnly[0]).Within(.01f));
                Assert.That(bent[count], Is.EqualTo(clipOnly[count]).Within(.5f));

                // No other action is touched: the right forepaw is posed exactly as its clip says.
                var plain = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Path));
                try
                {
                    var joints = plain.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                    var names = new[] { "Arm_R", "Elbow_R", "Paw_R" };
                    var bare = names.Select(n => joints.Single(j => j.name == n)).ToArray();
                    var rest = bare.Select(j => j.localRotation).ToArray();
                    foreach (var clip in clips.Where(c => c.name != "Wave"))
                    {
                        for (int i = 0; i <= Acceptance.SamplesPerClip; i++)
                        {
                            float t = i * clip.length / Acceptance.SamplesPerClip * .999f;
                            for (int j = 0; j < bare.Length; j++) bare[j].localRotation = rest[j];
                            clip.SampleAnimation(plain, t);
                            pose.Play(clip.name, t, 1);
                            for (int j = 0; j < bare.Length; j++)
                                Assert.That(Quaternion.Angle(pose.Joint(names[j]).localRotation, bare[j].localRotation),
                                    Is.LessThan(.01f), $"{clip.name} {names[j]} at {t}");
                        }
                    }
                }
                finally { Object.DestroyImmediate(plain); }
            }
            finally { Object.DestroyImmediate(model); }
        }
    }
}
