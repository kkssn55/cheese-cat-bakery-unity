#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Issue #14: plays the first three minutes after the regular 12-shot day, at both widths.
    // The lesson shots go to lessons/ and docs/renders/onboarding/, never to the numbered
    // sequence, the oven crops or the motion frames.
    public sealed partial class WorkshopEntry
    {
        public static readonly string[] LessonShots =
        {
            "lesson-01-profile", "lesson-02-order", "lesson-03-oven", "lesson-04-assist", "lesson-05-serve",
            "lesson-06-payday", "lesson-07-receipt", "lesson-08-pot", "lesson-09-decor", "lesson-10-share",
            "lesson-11-free"
        };
        static readonly string[] LessonParts = { "Profile card", "Skip lessons", "Coach", "Skip", "Lesson card" };
        bool lessonRun;
        int lessonShots, takenAt;

        Text Words(Component c) => c.GetComponentsInChildren<Text>().First();

        void Reachable(Button button)
        {
            var point = BoundsOf(button).center;
            Need(button.isActiveAndEnabled && button.IsInteractable(), "Inactive control " + button.name);
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point },hits);
            Need(hits.Count > 0 && hits[0].gameObject == button.gameObject, "Covered control " + button.name);
        }

        void CheckCoach(string words)
        {
            var coach = hud.Safe.Find("Shift/Coach");
            Need(words.Length == 0 ? !coach.gameObject.activeInHierarchy :
                coach.gameObject.activeInHierarchy && Words(coach).text == words,
                $"Coach shows '{(coach.gameObject.activeInHierarchy ? Words(coach).text : "")}' instead of '{words}'");
        }

        // No lesson element may touch another visible control, label or floating guide.
        void CheckLessonOverlap()
        {
            var layer = hud.Safe.Find(inside ? "Shift" : "Welcome");
            var visible = layer.Cast<Transform>().Where(t => t.gameObject.activeSelf).ToList();
            foreach (var part in visible.Where(t => LessonParts.Contains(t.name)))
            {
                var mine = BoundsOf(part);
                foreach (var other in visible)
                    if (other != part)
                        Need(!mine.Overlaps(BoundsOf(other)), $"Lesson overlap {part.name} / {other.name}");
            }
        }

        void CheckPot()
        {
            var card = hud.Safe.Find("Shift/Lesson card");
            var cardRect = BoundsOf(card);
            var shape = view.Pot.GetComponentInChildren<Renderer>();
            Need(view.Pot.gameObject.activeInHierarchy && shape.isVisible, "Pot is not shown");
            var box = shape.bounds;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i&1) == 0 ? box.min.x : box.max.x,
                    (i&2) == 0 ? box.min.y : box.max.y, (i&4) == 0 ? box.min.z : box.max.z);
                var pixel = lens.WorldToScreenPoint(corner);
                Need(pixel.z > 0 && Safe.Contains(pixel), "Clipped pot");
                xMin = Mathf.Min(xMin,pixel.x); xMax = Mathf.Max(xMax,pixel.x);
                yMin = Mathf.Min(yMin,pixel.y); yMax = Mathf.Max(yMax,pixel.y);
            }
            var pot = Rect.MinMaxRect(xMin,yMin,xMax,yMax);
            Need(!pot.Overlaps(cardRect), $"Card covers the pot {pot} {cardRect}");
            Need(!BakerPath.Inside(1.38f,-1.42f), "Pot stands on the walkable floor");
            Debug.Log($"Bakery lesson pot {Screen.width} x={pot.xMin:F1}..{pot.xMax:F1} y={pot.yMin:F1}..{pot.yMax:F1} " +
                      $"card={cardRect.xMin:F1}..{cardRect.xMax:F1}");
        }

        void LessonShot(string label)
        {
            if (label == null) return;
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            var folder = Directory.CreateDirectory(Path.Combine(captures,"lessons"));
            File.WriteAllBytes(Path.Combine(folder.FullName,label + ".png"),frame.EncodeToPNG());
            var review = Directory.CreateDirectory(Path.Combine(captures,"docs","renders","onboarding"));
            File.WriteAllBytes(Path.Combine(review.FullName,label + ".jpg"),frame.EncodeToJPG(80));
            Need(label == LessonShots[lessonShots], "Lesson shot out of order " + label);
            lessonShots++;
            var pixels = frame.GetPixels32();
            Need(pixels.Count(c => c.r > 248 && c.b > 248 && c.g < 10) <= Acceptance.MaxMissingShaderPixels, "Missing shader " + label);
            Need(pixels.Where((c,i) => i%149==0).Select(c => c.r).Distinct().Count() >= Acceptance.MinRedLevels,"Empty frame " + label);
            CheckLayout();
            CheckLessonOverlap();
            Debug.Log($"Bakery lesson {Screen.width} {label} {lessons.Step} {day.Phase} gold={day.Gold} assist={day.AssistMs}");
        }

        IEnumerable<string> LessonRound()
        {
            lessonRun = true;
            minTouch = minText1080 = float.PositiveInfinity;
            SetOpen(false);
            day = new OvenDay();
            lessons = new Onboarding();
            path.Restore(0,1.22f,0);
            partialMs = 0;
            cardFolder = Path.Combine(captures,"lessons");
            hud.NameField.text = string.Empty;
            for (int i = 0; i < 30; i++) Simulate();
            yield return null;

            // 0:00 guest start: name and coat. Only letters the shop font draws are accepted.
            Need(hud.Safe.Find("Welcome/Profile card").gameObject.activeInHierarchy, "Missing profile card");
            Need(hud.NameField.onValidateInput("",0,'\uD83D') == '\0' && hud.NameField.onValidateInput("",0,'\u0007') == '\0' &&
                hud.NameField.onValidateInput("",0,'보') == '보', "Name filter changed");
            hud.NameField.text = "보리 ";
            hud.NameField.onEndEdit.Invoke(hud.NameField.text);
            Need(hud.NameField.text == "보리", "Name was not cleaned");
            Click(hud.Coats[(int)Coat.Calico]);
            Need(hud.Chosen == Coat.Calico, "Coat was not chosen");
            Reachable(hud.SkipWelcome);
            Simulate();
            yield return "lesson-01-profile";

            // 0:15 the first guest orders one cheese bread. Opening stays an explicit button.
            Need(!inside && day.Waiting == 1, "The shop opened before the button");
            Click(hud.Open);
            Need(inside && lessons.Step == Lesson.Order && lessons.Name == "보리" && lessons.Coat == Coat.Calico,
                "Lessons did not start with the profile");
            for (int i = 0; i < 53; i++) Simulate();
            // Draw once, so the controls enabled on opening have a canvas depth for the raycast.
            yield return null;
            Need(day.Waiting == 1 && day.Phase == Service.Order && day.Ticket.Id == Bread.Cheese && day.Count == 1 &&
                day.AssistMs == Onboarding.AssistMs, "Expected one cheese guest with the first-take assist");
            CheckCoach("반죽부터 해요");
            Reachable(hud.SkipShift);
            yield return "lesson-02-order";

            // 0:30 knead and put the tray in. No fan strokes: the take relies on the widened window.
            Click(hud.Action);
            int n = 0;
            bool doughShot = false, serveShot = false;
            takenAt = -1;
            while (day.RoundTally.orders == 0 || day.Phase != Service.Idle)
            {
                Need(++n <= 2400, "Stalled first order " + day.Phase);
                string label = null;
                if (!path.Travelling && !day.Busy)
                {
                    switch (day.Phase)
                    {
                        case Service.Dough:
                            if (!doughShot)
                            {
                                CheckCoach("오븐에 넣어요");
                                doughShot = true;
                                label = "lesson-03-oven";
                            }
                            else Click(hud.Action);
                            break;
                        case Service.Baking:
                            if (takenAt < 0 && day.Elapsed >= 4900)
                            {
                                // 4.9 s is "normal" for cheese without help, perfect with ±0.8 s.
                                Need(day.AssistMs == Onboarding.AssistMs && day.Heat == BakeGrade.Perfect &&
                                    Grading.Of(day.Elapsed,day.Ticket.Seconds) == BakeGrade.Under && day.Elapsed < 5500,
                                    $"Assist window missing at {day.Elapsed}");
                                Need(hud.Action.image.sprite == art.mint, "Perfect action is not mint");
                                CheckCoach("지금 꺼내요!");
                                takenAt = day.Elapsed;
                                label = "lesson-04-assist";
                            }
                            else if (takenAt >= 0) Click(hud.Action);
                            break;
                        case Service.Bread:
                            if (!serveShot)
                            {
                                Need(day.Grade == BakeGrade.Perfect, "Assisted take was not perfect");
                                CheckCoach("손님께 건네요");
                                serveShot = true;
                                label = "lesson-05-serve";
                            }
                            else Click(hud.Action);
                            break;
                    }
                }
                if (label != null)
                {
                    yield return label;
                    continue;
                }
                Simulate();
                if (n % 10 == 0) yield return null;
            }
            Need(doughShot && serveShot && takenAt >= 4900 && day.RoundTally.perfect == 1 && day.AssistMs == 0 &&
                lessons.Step == Lesson.Payday, "First order did not finish the lesson");
            CheckCoach("곧 첫 정산해요");
            Simulate();
            yield return "lesson-06-payday";

            // 1:00 first settlement: the round pays its gold; nobody else comes in the opening round.
            for (n = 0; !day.Settling; n++)
            {
                Need(n <= 2000 && day.Waiting == 0 && day.Arrivals == 1, "Unexpected guest in the opening round");
                Simulate();
                if (n % 30 == 0) yield return null;
            }
            int round = day.RoundTally.gold;
            Need(day.Phase == Service.Recess && day.Gold == round && round == 17, "Wrong first payout " + day.Gold);
            Need(hud.Safe.Find("Shift/Till receipt").gameObject.activeInHierarchy &&
                Words(hud.Tomorrow).text == ShopHud.PaydayWords && !hud.SkipShift.gameObject.activeInHierarchy,
                "First settlement card is not shown");
            CheckCoach("");
            Simulate();
            yield return "lesson-07-receipt";

            // 1:20 opening gift, then the 40-gold pot.
            Click(hud.Tomorrow);
            Simulate();
            yield return null;
            Need(day.Round == 1 && lessons.Step == Lesson.Pot && day.Gold == round + Onboarding.OpeningGift && hud.Carding &&
                !hud.Safe.Find("Shift/Till receipt").gameObject.activeInHierarchy, "Missing opening gift card");
            Need(!view.Pot.gameObject.activeSelf, "Pot shown before it was bought");
            yield return "lesson-08-pot";
            Click(hud.Go);
            Simulate();
            yield return null;
            Need(lessons.Step == Lesson.Decor && lessons.Pot && day.Gold == round, "Pot was not paid");
            CheckPot();
            yield return "lesson-09-decor";

            // 2:00 decoration reward, 2:20 the card (declinable).
            Click(hud.Go);
            Simulate();
            yield return null;
            Need(lessons.Step == Lesson.Share && day.Gold == round + Onboarding.DecorReward, "Decoration reward missing");
            Need(Words(hud.Later).text == "다음에" && hud.Safe.Find("Shift/Lesson card/Portrait").gameObject.activeInHierarchy,
                "Share card cannot be declined");
            Reachable(hud.Later);
            yield return "lesson-10-share";
            Click(hud.Go);
            for (int i = 0; i < 4; i++)
            {
                Simulate();
                yield return null;
            }
            var card = Path.Combine(cardFolder,"first-shift.png");
            Need(lessons.Step == Lesson.Done && lessons.Shared && File.Exists(card), "Share card was not written");

            // 3:00 free play: the regular settlement card, then round 2 by the normal rules.
            Need(hud.Safe.Find("Shift/Till receipt").gameObject.activeInHierarchy && !hud.Carding &&
                Words(hud.Tomorrow).text == "다음 판 시작", "Free play did not return to the settlement card");
            CheckCoach("");
            yield return "lesson-11-free";
            Click(hud.Tomorrow);
            Simulate();
            Need(day.Round == 2 && day.AssistMs == 0 && view.Pot.gameObject.activeSelf && day.Gold == round + Onboarding.DecorReward &&
                !hud.SkipShift.gameObject.activeInHierarchy, "Round two did not start after the lessons");
            Need(lessonShots == LessonShots.Length, "Missing lesson shots");
            Debug.Log($"Bakery lessons {Screen.width} shots={lessonShots} take={takenAt} round={round} " +
                      $"gift={Onboarding.OpeningGift} pot={Onboarding.PotCost} decor={Onboarding.DecorReward} gold={day.Gold} " +
                      $"card={new FileInfo(card).Length} minText1080={minText1080:F2} minTouch={minTouch:F2}");
            lessonRun = false;
        }
    }
}
#endif
