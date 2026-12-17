using System.Linq;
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
    }
}
