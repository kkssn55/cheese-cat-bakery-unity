#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // The guests of the practice rounds have the same joints as the shop's: ears, hats and bags are
    // measured on every step from the door to the line, up to the counter, through the wait and out
    // again, and four moments are filmed. Played after the waiting-line pass at both widths. The
    // limits are those of the shop (WorkshopSwayCheck.cs).
    public sealed partial class WorkshopEntry
    {
        bool practiceRun;
        SwayTrace[] practised;
        // Where each figure was a step ago, and for how many steps it has stood still.
        readonly Dictionary<Transform,(Vector3 at, float yaw, int still)> stood =
            new Dictionary<Transform,(Vector3 at, float yaw, int still)>();
        Transform steppingUp;
        float maxGuestHeading, practiceCalm;
        int calmSteps, calmJoys;

        // Everybody who is drawn: the line, and the guest at the counter.
        List<(Transform figure, BakehouseView.VisitorRig rig, int look, bool served)> Practising()
        {
            var all = counter.Line.Walkers.Where(w => counter.DrawnFor(w) != null)
                .Select(w => (counter.DrawnFor(w), counter.RigFor(w), w.Look % view.Looks, false)).ToList();
            if (view.Visitor != null) all.Add((view.Visitor, view.GuestRig(day.Guest), day.Guest, true));
            return all;
        }

        static CustomerKind KindOf(int look) =>
            ((CustomerKind[])Enum.GetValues(typeof(CustomerKind))).Single(k => SellingFloor.Look(k) == look);

        void MeasurePractice()
        {
            var all = Practising();
            Need(all.Select(g => g.figure).Distinct().Count() == all.Count, "One figure stands in for two guests");
            // Whoever walked up from the line is served in the same figure, so nothing on it jumps.
            Need(steppingUp == null || counter.Line.HeadWalking || view.Visitor == steppingUp, "The next guest changed figures");
            var ahead = counter.Line.Walkers.FirstOrDefault(w => w.Place == 0);
            steppingUp = ahead == null ? null : counter.DrawnFor(ahead);
            foreach (var (figure, rig, look, served) in all)
            {
                Need(rig.Body == figure, $"The joints of {figure.name} move another figure");
                string who = "practice " + KindOf(look);
                bool known = stood.TryGetValue(figure,out var last);
                var way = figure.position - last.at;
                float turn = Mathf.Abs(Mathf.DeltaAngle(last.yaw,figure.eulerAngles.y));
                bool gone = known && way.magnitude > .4f;
                known &= !gone;
                way.y = 0;
                if (known && way.magnitude > .05f*Step)
                {
                    float angle = Vector3.Angle(way,figure.forward);
                    maxGuestHeading = Mathf.Max(maxGuestHeading,angle);
                    Need(Acceptance.HeadingMatches(angle), $"{who} walks sideways {angle:F1}");
                }
                // Turning on the spot swings everything too, and so do a look at the tray and a hop.
                bool moving = !known || way.sqrMagnitude > 1e-10f || turn > .02f || counter.Looking ||
                    served && (day.Phase == Service.Serving || day.Phase == Service.Thanks);
                int still = moving ? 0 : last.still + 1;
                stood[figure] = (figure.position,figure.eulerAngles.y,still);
                float ear = Leaning(rig,SoftKind.Ear,who), kept = Leaning(rig,SoftKind.Kept,who);
                if (counter.Calm)
                {
                    practiceCalm = Mathf.Max(practiceCalm,Mathf.Max(ear,kept));
                    Need(Mathf.Abs(figure.position.y) < .001f, who + " hops with less motion");
                    foreach (var one in rig.Soft) Need(one.Joint.localScale == Vector3.one, $"{who} {one.Part.Name} is stretched");
                    if (known && way.sqrMagnitude > 1e-10f) calmSteps++;
                    if (served && day.Phase == Service.Thanks) calmJoys++;
                    continue;
                }
                var t = practised[look];
                t.still = still;
                t.quiet = still > 60 && ear < 6 ? t.quiet+1 : 0;
                if (moving)
                {
                    t.steps++;
                    t.ear = Mathf.Max(t.ear,ear);
                    t.kept = Mathf.Max(t.kept,kept);
                }
                // Two seconds after the last step only an ear may still twitch.
                else if (still > 60) t.rest = Mathf.Max(t.rest,kept);
            }
        }

        // One step of the round. bake: the tray goes in and out, else the dough stays in the baker's hands.
        void PracticeStep(bool bake)
        {
            Need(!day.Settling, "The practice round ended early");
            if (!path.Travelling && !day.Busy && (day.Phase == Service.Order || bake && (day.Phase == Service.Dough ||
                day.Phase == Service.Bread || day.CanFan || day.CanTake && day.Heat == BakeGrade.Perfect && day.Elapsed >= day.BakeMs)))
                Act();
            Simulate();
            MeasurePractice();
        }

        void PracticeUntil(string what, int steps, bool bake, Func<bool> arrive)
        {
            for (int i = 0; i < steps && !arrive(); i++) PracticeStep(bake);
            Need(arrive(), $"{what} did not happen: {day.Phase} waiting={day.Waiting}");
        }

        // The second day with one guest at the door, the straw hat, and the next one two seconds later.
        IEnumerable<string> PracticeDay()
        {
            SetOpen(false);
            path.Restore(0,1.22f,0);
            var save = new OvenDay().Snapshot(path);
            save.day = 2;
            save.queue[0].look = save.day-1;
            save.nextGuest = 2000;
            day = OvenDay.Restore(save,path);
            Need(day.Day == 2 && day.Waiting == 1 && day.Guest == 1 && day.Phase == Service.Order, "Could not set up the practice round");
            lessons = Onboarding.Finished();
            partialMs = 0;
            stood.Clear();
            steppingUp = null;
            for (int i = 0; i < 30; i++) Simulate();
            yield return null;
            Click(hud.Open);
            yield return null;
        }

        IEnumerable<string> PracticeRound()
        {
            practiceRun = true;
            practised = Enumerable.Range(0,view.Looks).Select(i => new SwayTrace()).ToArray();
            Need(!counter.Calm, "Less motion is on");
            for (int look = 0; look < view.Looks; look++)
                Need(view.GuestRig(look).Soft.Count(one => one.Part.Kind == SoftKind.Ear) == 2 &&
                    view.GuestRig(look).Soft.Any(one => one.Part.Kind == SoftKind.Kept), KindOf(look) + " has nothing that swings");

            // In at the door and up to the counter.
            foreach (var v in PracticeDay()) yield return v;
            PracticeUntil("The first step",60,false,() => view.Visitor != null && counter.Line.Walkers.Count == 0 && stood.Count > 0);
            for (int i = 0; i < 4; i++) PracticeStep(false);
            foreach (var v in Film("practice-walk",view.Visitor,3,.9f,.63f,() => PracticeStep(false))) yield return v;

            // Standing: an ear that has been quiet for half a second twitches by itself.
            Transform Twitching()
            {
                foreach (var (figure, rig, look, _) in Practising())
                {
                    if (practised[look].quiet < 15) continue;
                    var near = rig.Soft.Where(one => one.Part.Kind == SoftKind.Ear)
                        .OrderBy(one => Vector3.Dot(one.Joint.position,lens.transform.forward)).First();
                    if (near.Out > 0) return figure;
                }
                return null;
            }
            PracticeUntil("A twitch",900,false,() => Twitching());
            foreach (var v in Film("practice-idle",Twitching(),2,.55f,.94f,() => PracticeStep(false))) yield return v;

            // Two more come in and line up. Then the first is served, and hops, turns and leaves.
            PracticeUntil("A full line",1800,false,() => day.Waiting == 3 && Settled);
            PracticeUntil("The first thanks",1800,true,() => day.Phase == Service.Thanks);
            Need(day.Grade == BakeGrade.Perfect, "The first guest is not delighted");
            foreach (var v in Film("practice-joy",view.Visitor,3,.9f,.7f,() => PracticeStep(true))) yield return v;

            // The school bag goes from the line to the counter with its back to the camera.
            PracticeUntil("The next guest",120,true,() => counter.Line.Walkers.Any(w => w.Place == 0 && w.Stride > .6f));
            foreach (var v in Film("practice-bag",counter.DrawnFor(counter.Line.Walkers.Single(w => w.Place == 0)),4,.9f,.63f,
                () => PracticeStep(false))) yield return v;
            PracticeUntil("The next order",120,false,() => !counter.Line.HeadWalking && view.Visitor != null);
            PracticeUntil("The wait of all three",600,false,() => practised.All(t => t.steps > 30 && t.rest > 0));
            for (int look = 0; look < practised.Length; look++)
            {
                var t = practised[look];
                var kind = KindOf(look);
                Debug.Log($"Bakery sway {Screen.width} practice {kind} ear={t.ear:F1} kept={t.kept:F1} rest={t.rest:F2} steps={t.steps}");
                Need(t.ear >= 5, $"The ears of practice {kind} are stiff {t.ear:F1}");
                Need(t.kept >= 2, $"What practice {kind} wears is stiff {t.kept:F1}");
                Need(t.rest <= 3, $"Practice {kind} never comes to rest {t.rest:F1}");
            }

            // Less motion, by the call the setting makes: the same walk, wait and thanks once more, with
            // everything as it was modelled and nobody off the floor.
            PracticeMotion(true);
            Need(counter.Calm, "The setting does not reach the practice rounds");
            foreach (var v in PracticeDay()) yield return v;
            PracticeUntil("The calm thanks",1800,true,() => day.Phase == Service.Thanks);
            PracticeUntil("The calm way out",120,true,() => day.Phase != Service.Thanks);
            Need(practiceCalm == 0 && calmSteps > 60 && calmJoys > 30, $"Less motion still swings {practiceCalm} in {calmSteps}/{calmJoys}");
            PracticeMotion(false);
            yield return null;
            Debug.Log($"Bakery sway {Screen.width} practice complete looks={practised.Length} strips=4 calm={practiceCalm:F1} maxDeg={maxGuestHeading:F2}");
            practiceRun = false;
        }
    }
}
#endif
