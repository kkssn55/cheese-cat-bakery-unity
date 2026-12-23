using System;
using System.Collections.Generic;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // Imported glTF clips omit constant channels. Reset to the rig's own rest pose
    // before sampling so a wave cannot leave an arm raised on the next clip.
    public sealed class BakerPose
    {
        struct Joint
        {
            public Vector3 position, scale;
            public Quaternion rotation;
            public Joint(Transform t)
            {
                position = t.localPosition;
                scale = t.localScale;
                rotation = t.localRotation;
            }
            public void Restore(Transform t)
            {
                t.localPosition = position;
                t.localRotation = rotation;
                t.localScale = scale;
            }
            public void Blend(Transform t, float weight)
            {
                t.localPosition = Vector3.Lerp(position, t.localPosition, weight);
                t.localRotation = Quaternion.Slerp(rotation, t.localRotation, weight);
                t.localScale = Vector3.Lerp(scale, t.localScale, weight);
            }
        }

        readonly GameObject model;
        readonly Transform[] bones;
        readonly Transform left, right;
        // Issue #4 section 8: the wave's forearm swings from the elbow (WaveArm).
        readonly Transform arm, elbow;
        readonly Quaternion armRest, pawRest;
        readonly float lift;
        readonly Dictionary<string, AnimationClip> motions = new Dictionary<string, AnimationClip>();
        readonly Joint[] rest, prior;
        float blend;
        public string Action { get; private set; }
        public Vector3 Paws => (left.position + right.position) * .5f;

        public BakerPose(GameObject model, AnimationClip[] clips)
        {
            this.model = model;
            foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
            foreach (var legacy in model.GetComponentsInChildren<Animation>()) legacy.enabled = false;
            foreach (var clip in clips) motions.Add(clip.name, clip);
            bones = model.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            rest = new Joint[bones.Length];
            prior = new Joint[bones.Length];
            for (int i = 0; i < bones.Length; i++) rest[i] = new Joint(bones[i]);
            left = Array.Find(bones, b => b.name == "Paw_L");
            right = Array.Find(bones, b => b.name == "Paw_R");
            arm = Array.Find(bones, b => b.name == "Arm_R");
            elbow = Array.Find(bones, b => b.name == "Elbow_R");
            armRest = arm.localRotation;
            pawRest = right.localRotation;
            // The forearm bends about the rig's Z axis. Which way round lifts the paw depends on the
            // importer's handedness, so try a quarter turn each way on the resting arm.
            lift = Raised(90) >= Raised(-90) ? 1 : -1;
        }

        float Raised(float degrees)
        {
            var kept = elbow.localRotation;
            elbow.localRotation = Quaternion.AngleAxis(degrees, Vector3.forward) * kept;
            float height = Vector3.Dot(right.position - elbow.position, model.transform.up);
            elbow.localRotation = kept;
            return height;
        }

        // The clip lifts a straight arm. Keep part of that lift, bend the elbow on top of the clip's
        // own small turn, and let the paw swing about the wrist behind the forearm.
        void Swing(float t)
        {
            arm.localRotation = Quaternion.Slerp(armRest, arm.localRotation, WaveArm.ArmShare(t));
            elbow.localRotation = Quaternion.AngleAxis(lift * WaveArm.Elbow(t), Vector3.forward) * elbow.localRotation;
            right.localRotation = pawRest * Quaternion.AngleAxis(lift * WaveArm.Paw(t), Vector3.forward);
        }

        // For the motion checks: a joint by its name in the rig, as it is posed now, and which way
        // round its Z axis the forearm bends towards the upper arm.
        public Transform Bone(string name) => Array.Find(bones, b => b.name == name);
        public float BendSign => lift;
        public float Length(string action) => motions[action].length;

        public void Play(string action, float elapsed, float dt)
        {
            if (Action != action)
            {
                blend = Action == null ? 1 : 0;
                for (int i = 0; i < bones.Length; i++) prior[i] = new Joint(bones[i]);
                Action = action;
            }
            for (int i = 0; i < bones.Length; i++) rest[i].Restore(bones[i]);
            var clip = motions[action];
            float t = action == "Serve" || action == "Cheer" ?
                Mathf.Clamp(elapsed, 0, clip.length) : Mathf.Repeat(elapsed, clip.length);
            clip.SampleAnimation(model, t);
            if (action == "Wave") Swing(t);
            if (blend >= 1) return;
            blend = Mathf.Min(1, blend + dt / .135f);
            float weight = Mathf.SmoothStep(0, 1, blend);
            for (int i = 0; i < bones.Length; i++) prior[i].Blend(bones[i], weight);
        }
    }
}
