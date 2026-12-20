using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud : System.IDisposable
    {
        public Button Action { get; private set; }
        public Button Tomorrow { get; private set; }
        public Button Sound { get; private set; }
        public Button Haptics { get; private set; }
        Image wallet, progress, order, loaf, stamp, report, meter, heat;
        Text money, count, request, next, summary, score, soundLabel, hapticsLabel, seconds, nextLabel;
        const float GaugeWidth = 155, GaugeHeight = 52, ActionClearance = 80, ClockGap = 6, QueueGap = 1;
        const float RailLeft = 56, RailWidth = 42, RailHeight = 16, RailY = 21;
        // The guest's order bubble (issue #14): the bread's picture, then the lettering. The paper keeps
        // its two ends at their own shape (speech.png's border: the round corner on the left, the paw
        // badge on the right) and only its plain middle is stretched, so it is wide enough for the
        // longest order to end before the badge. Its height is unchanged: the oven gauge is just above.
        public const float BubbleWidth = 182, BubbleHeight = 64;
        // Inside the bubble, from its left edge: the picture's box and the lettering's box. The
        // lettering ends where the paper's right end, with the paw badge, begins.
        public const float LoafLeft = 11, LoafRight = 46, InkLeft = 50, InkRight = 151;
        // Both stay inside the paper's stitches, which run at .245 and .79 of its height.
        public const float LoafBottom = .27f, LoafTop = .77f, InkBottom = .365f, InkTop = .725f;
        // The fill follows the grade zone (issue #4 §2): yellow up to the end of the
        // perfect window, orange while over-baked, and red only once the bread is burnt.
        static readonly Color32 BakingYellow = new Color32(255,215,64,255);
        static readonly Color32 OverOrange = new Color32(255,158,44,255);
        static readonly Color32 AlertRed = new Color32(241,64,50,255);
        Sprite stripes;
        int lastSeconds = -1;
        string cachedBadge, cachedRequest, cachedMoney, cachedReport;
        Bread cachedLoaf = Bread.None;

        public void Connect(UnityAction act, UnityAction tomorrow, UnityAction sound, UnityAction haptics)
        {
            wallet = Picture(shop,"Sales",art.honey);
            Place(wallet.transform,0,1,60,-31,104,42);
            var icon = Picture(wallet.transform,"Coin",art.coin);
            Place(icon.transform,0,.5f,21,0,31,31);
            money = Caption(wallet.transform,"0",19,.36f,.23f,.88f,.74f);

            progress = Picture(shop,"Today",art.mint);
            FitBadges();
            count = Caption(progress.transform,"",17,.235f,.23f,.89f,.74f);
            order = Picture(shop,"Ticket",art.speech);
            order.type = Image.Type.Sliced;
            // The paper's whole height is the bubble's height; its ends are drawn at that same scale.
            order.pixelsPerUnitMultiplier = art.speech.rect.height / BubbleHeight;
            // The reviewed picture itself, whole and untinted. It starts as the first bread of the menu.
            loaf = Picture(order.transform,"Loaf",art.OrderPicture(OvenDay.Orderable[0].Id));
            loaf.preserveAspect = true;
            loaf.rectTransform.anchorMin = new Vector2(LoafLeft/BubbleWidth,LoafBottom);
            loaf.rectTransform.anchorMax = new Vector2(LoafRight/BubbleWidth,LoafTop);
            loaf.rectTransform.offsetMin = loaf.rectTransform.offsetMax = Vector2.zero;
            request = Caption(order.transform,"",16,InkLeft/BubbleWidth,InkBottom,InkRight/BubbleWidth,InkTop);
            stamp = Press(shop,"Goal",art.paw,act).image;
            meter = Picture(shop,"Oven timer",art.bar);
            // The first 35% of oven_fill is a chef's hat. Fill just the striped
            // interior, so 12% elapsed also paints 12% of the visible track.
            var source = art.fill.texture;
            var crop = new Rect(.38f*source.width,.24f*source.height,.5f*source.width,.34f*source.height);
            stripes = Sprite.Create(source,crop,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            StitchedPaper("Remainder",art.remainder,RailLeft,RailWidth);
            heat = Picture(meter.transform,"Heat",stripes);
            Place(heat.transform,0,0,RailLeft+RailWidth*.5f,RailY,RailWidth,RailHeight);
            heat.type = Image.Type.Filled;
            heat.fillMethod = Image.FillMethod.Horizontal;
            StitchedPaper("Perfect interval",art.perfect,RailLeft+RailWidth,10);
            seconds = Caption(meter.transform,"",15,.71f,.25f,.91f,.56f);
            meter.gameObject.SetActive(false);
            Action = Press(shop,"Work",art.honey,act);
            Action.gameObject.SetActive(false);
            next = Caption(Action.transform,"",21,.24f,.23f,.89f,.74f);
            Sound = Press(shop,"Sound",art.mint,sound);
            Place(Sound.transform,0,0,116,35,97,50);
            soundLabel = Caption(Sound.transform,"",15,.24f,.23f,.89f,.74f);
            // Same paper, size and label as the sound toggle, stacked above it. Beside it there is
            // no room at 640 wide: only 36pt remain between it and the centred oven action.
            Haptics = Press(shop,"Haptics",art.mint,haptics);
            Place(Haptics.transform,0,0,116,91,97,50);
            hapticsLabel = Caption(Haptics.transform,"",15,.24f,.23f,.89f,.74f);

            report = Picture(shop,"Till receipt",art.paper);
            Place(report.transform,.5f,.5f,0,0,420,268);
            summary = Caption(report.transform,"",25,.125f,.68f,.875f,.815f);
            score = Caption(report.transform,"",17,.1f,.335f,.9f,.68f);
            Tomorrow = Press(report.transform,"Next day",art.honey,tomorrow);
            Place(Tomorrow.transform,.5f,0,0,58,187,56);
            nextLabel = Caption(Tomorrow.transform,"내일 문 열기",19,.24f,.23f,.89f,.74f);
        }

        void StitchedPaper(string name, Sprite paper, float left, float width)
        {
            var band = Box(meter.transform,name).gameObject.AddComponent<RawImage>();
            // Sample the woven area between whole source texels. In a nearly full
            // oven just three columns of the 350 px grey artwork can remain. The
            // old fractional right edge filtered its bottom seam into a flat area
            // on some GPUs. Neither the on-screen rect nor the fill cut moves.
            band.texture = paper.texture;
            band.uvRect = paper == art.remainder
                ? new Rect(136f/350f,.195f,147f/350f,.43f)
                : new Rect(.38f,.195f,.434f,.43f);
            band.raycastTarget = false;
            Place(band.transform,0,0,left+width*.5f,RailY,width,RailHeight);
        }

        public void Dispose()
        {
            // Only the cropped sprite is owned by this HUD. The texture belongs to the project.
            if (stripes == null) return;
            if (Application.isPlaying) Object.Destroy(stripes);
            else Object.DestroyImmediate(stripes);
            stripes = null;
        }

        void FitBadges()
        {
            // Reserve the timer's space for the whole shift, so nothing jumps
            // when the baker puts the tray in. The oven is just left of centre.
            const float badgeRight = 230, gap = 6, ovenOffset = 16;
            bool stack = (Safe.sizeDelta.x-GaugeWidth)*.5f < badgeRight+gap+ovenOffset;
            Place(progress.transform,0,1,stack ? 63 : 175,stack ? -78 : -31,110,42);
        }

        public void SoundLabel(bool audible) => soundLabel.text = FeedbackSettings.SoundLabel(audible);
        public void HapticsLabel(bool on) => hapticsLabel.text = FeedbackSettings.HapticsLabel(on);

        static bool Over(Component t, Vector2 point) => t != null && t.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)t.transform,point);

        bool OnShopUI(Vector2 point) => Over(Home,point) || Over(stamp,point) || Over(Action,point) || Over(Tomorrow,point)
            || Over(Sound,point) || Over(Haptics,point) || Over(progress,point) || Over(wallet,point) || Over(report,point) || Over(meter,point)
            || OverLessons(point) || OverInvest(point);

        void Float(Image image, Vector3 point, float w, float h, float lift)
        {
            float x = Mathf.Clamp((point.x - last.xMin)/scale, w*.5f+5, last.width/scale-w*.5f-5);
            // Keep floating guides above the bottom action button (top edge 44+63/2 = 75.5).
            float y = Mathf.Clamp((point.y - last.yMin)/scale+lift, h*.5f+ActionClearance, last.height/scale-h*.5f-62);
            Place(image.transform,0,0,x,y,w,h);
        }

        static string Verb(OvenDay day)
        {
            switch (day.Phase)
            {
                case Service.Order: return "반죽하기";
                case Service.Dough: return "오븐에 쏙";
                case Service.Baking:
                    return day.CanFan ? "부채질" : day.Heat == BakeGrade.Burnt ? "버리기" : "빵 꺼내기";
                case Service.Bread: return "건네기";
                default: return string.Empty;
            }
        }

        public static Color32 FillColour(BakeGrade heat) =>
            heat == BakeGrade.Burnt ? AlertRed : heat == BakeGrade.Over ? OverOrange : BakingYellow;

        public static string Request(OvenDay day) =>
            day.Count > 1 ? $"{day.Ticket.Name} {day.Count}개" : day.Ticket.Name + " 주세요";

        // One card for both the 60-second round and the three-round day (issue #4 §4).
        public static string Receipt(OvenDay day, out string title, out string button)
        {
            var t = day.Closed ? day.DayTally : day.RoundTally;
            title = day.Closed ? $"{day.Day}일째 영업 끝" : $"{day.Round}판 정산";
            button = day.Closed ? "내일 문 열기" : "다음 판 시작";
            var pick = day.Candidate;
            // What was bought on this card comes first: it is on the menu from the next round.
            var fresh = day.FreshMenu;
            string invest = fresh.Count == 1 ? $"새 메뉴: {fresh[0].Name} · 판매가 +{day.BonusPercent}%"
                : fresh.Count > 1 ? $"새 메뉴 {fresh.Count}종 · 판매가 +{day.BonusPercent}%"
                : pick != null ? $"다음 투자: {pick.Name} {pick.UnlockCost}골드"
                : day.Goal != null ? $"다음 목표: {day.Goal.Name} {day.Goal.UnlockCost}골드" : "모든 메뉴를 열었어요";
            return $"빵 {t.served}개 · 최고 콤보 {t.bestCombo} · {Standing(t)}\n" +
                   $"{Grading.Label(BakeGrade.Perfect)} {t.perfect} · 보통 {t.normal} · " +
                   $"{Grading.Label(BakeGrade.Raw)} {t.raw} · {Grading.Label(BakeGrade.Burnt)} {t.burnt}\n" +
                   $"골드 +{t.gold} (팁 {t.tips}) · 지갑 {day.Gold}\n" + invest;
        }

        // Reputation only falls, when a guest gives up (issue #4 §3). Show the change,
        // so a good round reads as "unchanged" instead of a flat score of zero.
        public static string Standing(Tally t) =>
            t.reputation == 0 ? "평판 그대로" : $"평판 {t.reputation} (떠난 손님 {t.left}명)";

        public void Display(OvenDay day, BakehouseView view, float clock)
        {
            bool settling = day.Settling;
            report.gameObject.SetActive(settling);
            shade.gameObject.SetActive(settling && shop.gameObject.activeSelf);
            if (settling)
            {
                string body = Receipt(day,out var title,out var button);
                if (body != cachedReport || title != summary.text)
                {
                    cachedReport = body;
                    summary.text = title;
                    score.text = body;
                    nextLabel.text = button;
                }
            }
            // The investment card (issue #14) takes the settlement card's place while it is open.
            ShowOffers(day);
            // The wallet shows this round's takings at once. They are paid out only once, at settlement.
            string wealth = (settling ? day.Gold : day.Gold + day.RoundTally.gold).ToString();
            if (wealth != cachedMoney) money.text = cachedMoney = wealth;
            string badge = $"{day.Round}판 {(day.RoundLeftMs+999)/1000}초";
            if (badge != cachedBadge) count.text = cachedBadge = badge;
            bool serving = !settling;
            Home.gameObject.SetActive(serving);
            wallet.gameObject.SetActive(serving);
            progress.gameObject.SetActive(serving);
            Sound.gameObject.SetActive(serving);
            Haptics.gameObject.SetActive(serving);
            bool showRequest = serving && day.Present && day.Phase != Service.Thanks &&
                day.Phase != Service.Serving && day.Phase != Service.Bread;
            order.gameObject.SetActive(showRequest);
            if (showRequest)
            {
                string wish = Request(day);
                if (wish != cachedRequest) request.text = cachedRequest = wish;
                var bread = day.Ticket.Id;
                if (bread != cachedLoaf)
                {
                    cachedLoaf = bread;
                    // Every bread a guest can order has a picture. Without one the lettering stands alone.
                    var picture = art.OrderPicture(bread);
                    loaf.gameObject.SetActive(picture != null);
                    if (picture != null) loaf.sprite = picture;
                }
                // With guests in line beside the one who ordered, rest it on top of the bounds of the
                // guest furthest back, measured in the scene so it holds at every zoom. The tail still
                // points down at the guest at the counter, and it stays below the oven gauge.
                var guest = view.WindowPoint(3.68f,1.45f,.52f);
                float lift = BubbleHeight*.5f + 4;
                if (view.Queued)
                {
                    float top = 0;
                    for (int place = 1; place < WaitingLine.Places; place++)
                        top = Mathf.Max(top, view.WindowPoint(WaitingLine.PlaceX[place]-WaitingLine.Reach,
                            WaitingLine.Top, WaitingLine.PlaceZ[place]-WaitingLine.Reach).y);
                    lift = Mathf.Max(lift, (top-guest.y)/scale + BubbleHeight*.5f + QueueGap);
                }
                Float(order,guest,BubbleWidth,BubbleHeight,lift);
            }
            bool oven = day.Phase == Service.Baking;
            meter.gameObject.SetActive(oven);
            if (oven)
            {
                // Sit beside the mantel clock on the chimney, level with it, instead of over it.
                // Move from the oven anchor by whole pixels only, so the stitched rail keeps the
                // pixel phase its rendering checks were registered with (no blurred stitches).
                var arch = view.WindowPoint(BakerPath.HearthX,2.21f,-1.35f);
                float ox = arch.x;
                float oy = last.yMax - Mathf.Max(8+GaugeHeight*.5f,(last.yMax-arch.y)/scale-GaugeHeight*.5f-14)*scale;
                var dial = view.ClockRect();
                float tx = Mathf.Min(dial.xMax+(ClockGap+GaugeWidth*.5f)*scale, last.xMax-(GaugeWidth*.5f+5)*scale);
                float ty = Mathf.Min(last.yMax-(8+GaugeHeight*.5f)*scale, dial.center.y);
                float cx = ox + Mathf.Round(tx-ox), cy = oy + Mathf.Round(ty-oy);
                Place(meter.transform,0,1,(cx-last.xMin)/scale,-(last.yMax-cy)/scale,GaugeWidth,GaugeHeight);
                heat.fillAmount = Mathf.Clamp01((float)day.Elapsed/day.BakeMs);
                heat.color = FillColour(day.Heat);
                int remaining = (day.RemainingMs+999)/1000;
                if (remaining != lastSeconds)
                {
                    lastSeconds = remaining;
                    seconds.text = remaining+"초";
                }
            }

            // Reuse the same control and handler. During the fan cooldown there is no
            // empty paper, stale label or invisible input target over the floor.
            bool available = serving && day.Target != Station.None && (!oven || day.CanFan || day.CanTake);
            Action.interactable = available;
            Action.gameObject.SetActive(available);
            next.text = available ? Verb(day) : string.Empty;
            bool take = oven && day.CanTake;
            bool perfect = take && day.Heat == BakeGrade.Perfect;
            bool urgent = take && day.Heat >= BakeGrade.Over;
            if (available)
            {
                // Always centred (issue #14): the floor right of the counter is where the line waits.
                Place(Action.transform,.5f,0,0,44,154,60);
                Action.image.sprite = perfect ? art.mint : art.honey;
                Action.image.color = urgent ? new Color(1,.69f,.65f,1) : Color.white;
            }
            bool guide = available && !oven;
            stamp.gameObject.SetActive(guide);
            if (guide)
            {
                stamp.color = Color.white;
                Vector3 at = day.Target == Station.Board ? view.WindowPoint(-2.11f,.82f,.45f)
                    : day.Target == Station.Hearth ? view.WindowPoint(BakerPath.HearthX,1.52f,-1.02f)
                    : view.WindowPoint(2.05f,1.08f,.58f);
                Float(stamp,at,50,55,29+3*Mathf.Sin(clock*4));
            }
        }
    }
}
