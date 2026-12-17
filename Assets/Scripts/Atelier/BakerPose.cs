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
        }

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
            if (blend >= 1) return;
            blend = Mathf.Min(1, blend + dt / .135f);
            float weight = Mathf.SmoothStep(0, 1, blend);
            for (int i = 0; i < bones.Length; i++) prior[i].Blend(bones[i], weight);
        }
    }
}
