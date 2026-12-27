using UnityEngine;

namespace CheeseCat.Atelier
{
    // The imported walk is a short, relaxed step. A shorter cook needs a quicker trot for
    // the pantry aisle. Sample from distance, extend the stance at the hip and lift the heel
    // on the return stroke. All offsets follow the sampled joints and are cleared by Play.
    sealed class ShopMotion
    {
        readonly BakehouseView room;
        readonly Transform head, chest, left, right, earL, earR, cap, tip, tail1, tail2, tail3;
        float headTurn, lean, swivel, pivotOffset, ear, focus, hand;
        WorkPlace last;
        public ShopMotion(BakehouseView view)
        {
            room = view;
            BakerPose rig = room.Pose;
            head = rig.Bone("Head");
            chest = rig.Bone("Chest");
            left = rig.Bone("Hip_L");
            right = rig.Bone("Hip_R");
            earL = rig.Bone("Ear_L");
            earR = rig.Bone("Ear_R");
            cap = rig.Bone("Cap");
            tip = rig.Bone("Bell");
            tail1 = rig.Bone("Tail01");
            tail2 = rig.Bone("Tail02");
            tail3 = rig.Bone("Tail03");
        }

        internal void Nuzzle(float amount,float time)
        {
            float sway=Mathf.Sin(9*time);
            head.localRotation*=Quaternion.Euler(-13*amount,7*sway*amount,11*amount);
            earL.localRotation*=Quaternion.Euler(0,-6*amount,15*amount);
            earR.localRotation*=Quaternion.Euler(0,6*amount,-15*amount);
            chest.localRotation*=Quaternion.Euler(-3*amount,0,5*sway*amount);
            tail2.localRotation*=Quaternion.Euler(0,24*sway*amount,0);
            tail3.localRotation*=Quaternion.Euler(0,18*sway*amount,0);
        }

        static void Step(Transform hip,float cycle,float weight)
        {
            float swing = Mathf.Sin(cycle*2*Mathf.PI);
            float lift = 1-Mathf.Cos((cycle-.433f)*2*Mathf.PI);
            hip.localPosition += weight*new Vector3(0,.019f*lift,.048f*swing);
        }

        static float Follow(float value,float target,float speed,float dt) =>
            Mathf.Lerp(value,target,1-Mathf.Exp(-speed*dt));

        public void Draw(ShopRun run,float time,float dt)
        {
            var cook = run.Cook;
            var store = run.Store;
            var body = room.Baker;
            if (run.Reached != WorkPlace.Floor) last = run.Reached;
            bool holding = store.Step == BakeStep.OnTray || store.Step == BakeStep.Dough || store.InBowl>0;
            bool mix = store.Step == BakeStep.Kneading;
            bool turning = !cook.Moving && cook.Active && Mathf.Abs(cook.Turn) > .02f;
            bool reaching = run.ReachTime > 0 && !mix;
            // Turning steps advance the feet without advancing Travel. Keep the body,
            // hat and bell on the same cycle as both hips after a change of direction.
            if (turning) pivotOffset = Mathf.Repeat(pivotOffset + dt*1.25f, 1);
            float phase = Mathf.Repeat(cook.Travel/ShopFloor.Stride + pivotOffset, 1);
            float theta = 2*Mathf.PI*phase;
            float speed = cook.PaceRatio;
            float weight = Mathf.Abs(Mathf.Sin(theta-.433f*2*Mathf.PI));
            float turn = -cook.Turn;
            headTurn = Follow(headTurn,turn*14,17,dt);
            lean = Follow(lean,speed*3.4f,15,dt);
            swivel = Follow(swivel,turn*(1-speed*.6f),11,dt);
            ear = Follow(ear,run.Reached!=WorkPlace.Floor ? 1 : 0,24,dt);
            hand = reaching ? Mathf.Sin(Mathf.PI*Mathf.Clamp01(run.ReachTime/(ShopRun.Pantry(last) ? .27f : .36f))) : 0;
            float lift = weight*weight*.021f*speed;
            body.SetPositionAndRotation(BakehouseView.World(cook.X,.005f+lift,cook.Z),Quaternion.Euler(0,-cook.Yaw,0));
            string clip = mix ? "Knead" : cook.Moving || turning ? holding ? "CarryWalk" : "Walk" :
                reaching ? "Serve" : holding ? "Carry" : "Idle";
            float elapsed = time;
            if (cook.Moving || turning) elapsed = phase*BakerPath.WalkPeriod;
            else if (mix) elapsed = (BakeryBusiness.KneadTime-store.Remaining)*.001f;
            else if (reaching) elapsed = .18f + hand*.49f;

            room.Pose.Play(clip,elapsed,dt);
            focus = Follow(focus,mix || reaching ? 0 : holding ? 3 : cook.Moving ? 7 : 17,9,dt);
            if (cook.Moving)
            {
                Step(left,phase,speed);
                Step(right,phase+.5f,speed);
            }
            float flick = Mathf.Pow(Mathf.Max(0,Mathf.Sin(time*1.71f)),25);
            chest.localRotation *= Quaternion.Euler(lean+hand*9,0,swivel*4);
            head.localRotation *= Quaternion.Euler(-focus+1.7f*Mathf.Sin(time*2.7f),headTurn,-3*swivel);
            earL.localRotation *= Quaternion.Euler(0,-8*flick,8*ear+11*flick);
            earR.localRotation *= Quaternion.Euler(0,-5*flick,-9*ear-5*flick);
            cap.localRotation *= Quaternion.Euler(.73f*lean,-headTurn*.46f,2*speed*Mathf.Sin(theta-.45f));
            tip.localRotation *= Quaternion.Euler(3*lean,-headTurn,8*speed*Mathf.Sin(theta-1.2f));
            tail1.localRotation *= Quaternion.Euler(0,swivel*9,0);
            tail2.localRotation *= Quaternion.Euler(0,swivel*12,0);
            tail3.localRotation *= Quaternion.Euler(3*Mathf.Sin(time*3),swivel*17,0);
        }
    }
}
