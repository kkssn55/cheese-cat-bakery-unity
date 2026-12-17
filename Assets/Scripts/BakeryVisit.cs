#if UNITY_EDITOR // Preserved only for the CounterStudy regression fixture.
using CheeseCat;
using UnityEngine;
using UnityEngine.UI;
using static BakeryWidgets;

public sealed partial class BakeryPanel
{
    RawImage idle;
    Image pose, progress, thanks, guide;
    Button visitor;
    long departure, noticeUntil;
    const int FarewellMs = 1900;
    bool CanDeliver => !loop.ServedCheese && loop.Ready && loop.Batch.Id == Bread.Cheese;

    void MakeVisit(Texture2D cheese)
    {
        idle = Box(shop, "치즈", 117, 80, 150f * cheese.width / cheese.height, 150)
            .gameObject.AddComponent<RawImage>();
        idle.texture = cheese;
        idle.raycastTarget = false;
        pose = Art(shop, "Baker pose", art.ovenPose, 107, 80, 150, 150);
        visitor = ui.Tap(shop, "First guest", art.student, 518, 117, 108, 113, () =>
        {
            // A queued second pointer must not refill the oven after a hand-off.
            if (CanDeliver) Oven();
        });
        visitor.transition = Selectable.Transition.None;
        visitor.image.preserveAspect = true;
        thanks = Art(shop, "Thanks", art.heart, 548, 75, 43, 43);
        var track = Art(shop, "Bake progress", art.ovenTrack, 309, 174, 142, 54, false);
        progress = Art(track.transform, "Heat", art.ovenFill, 0, 0, 142, 54, false);
        progress.type = Image.Type.Filled;
        progress.fillMethod = Image.FillMethod.Horizontal;
        progress.fillOrigin = (int)Image.OriginHorizontal.Left;
    }

    void ShowVisit()
    {
        long now = clock();
        bool baking = loop.Batch != null;
        bool farewell = now < departure;
        bool happy = loop.Ready || farewell;
        idle.gameObject.SetActive(!baking && !happy);
        pose.gameObject.SetActive(baking || happy);
        pose.sprite = happy ? art.happyPose : art.ovenPose;
        visitor.gameObject.SetActive(!loop.ServedCheese || farewell);
        visitor.interactable = CanDeliver;
        visitor.image.raycastTarget = visitor.interactable;
        thanks.gameObject.SetActive(farewell);
        progress.transform.parent.gameObject.SetActive(baking);
        progress.fillAmount = loop.BakeProgress;

        // One guide, never a second hit target. Don't cover text or the ingredient slots.
        VisitStep step = loop.NextStep;
        bool oven = !loop.ServedCheese && step != VisitStep.Baking;
        bool till = step == VisitStep.Income || step == VisitStep.PlacePlant ||
                    step == VisitStep.PlantReward || step == VisitStep.Invest;
        guide.gameObject.SetActive(oven || till);
        guide.rectTransform.anchoredPosition = CanDeliver ? new Vector2(554, -79)
            : oven ? new Vector2(588, -249) : new Vector2(458, -51);
        AnimateVisit(now);
    }

    void AnimateVisit(long now)
    {
        if (guide.gameObject.activeSelf)
        {
            float phase = (now % 1250) / 1250f * 2 * Mathf.PI;
            guide.rectTransform.localScale = Vector3.one * (1 + .065f * Mathf.Sin(phase));
        }
        if (now < departure)
        {
            float t = Mathf.Clamp01((departure - now) / (float)FarewellMs);
            thanks.rectTransform.anchoredPosition = new Vector2(548, -65 - 10 * t);
            visitor.image.color = thanks.color = new Color(1, 1, 1, Mathf.Clamp01(t * 4));
        }
    }

    string FirstHint()
    {
        switch (loop.NextStep)
        {
            case VisitStep.Ingredients:
                var m = loop.Ingredients;
                if (m.Matches(default)) return "치즈빵 주문이야!\n밀가루 1  우유 1";
                if (m.Matches(new Mix(1, 0, 0))) return "밀가루를 담았어!\n우유도 하나 넣자";
                if (m.Matches(new Mix(0, 1, 0))) return "우유를 담았어!\n밀가루도 하나 넣자";
                return "치즈빵은 밀가루 1\n우유 1이 필요해";
            case VisitStep.Till:
                return "첫 손님이 웃었어!\n계산대 수입을 모으자";
            case VisitStep.Income: return "수입이 세 번 쌓였어\n첫 목표를 받아 봐";
            case VisitStep.PlacePlant: return "작은 화분으로\n가게를 꾸며 보자";
            case VisitStep.PlantReward: return "화분이 잘 어울려!\n꾸미기 보상을 받아 봐";
            case VisitStep.Invest: return "계산대와 새 메뉴 중\n어디에 투자할까?";
            default: return "다음엔 어떤 빵을\n구워 볼까?";
        }
    }
}
#endif
