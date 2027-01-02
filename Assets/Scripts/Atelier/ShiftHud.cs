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
        Image wallet, walletCoin, progress, order, loaf, stamp, report, meter, heat;
        bool wideWallet;
        Text money, count, request, next, summary, score, soundLabel, hapticsLabel, seconds, nextLabel;
        float GaugeWidth => U(248);
        float GaugeHeight => U(64);
        float RailWidth => U(132);
        float ActionClearance => ActionHeight+Gap;
        // Leave a full touch row for Home, Sound and Haptics on the left.
        // Stack the return key above the two switches only if the centred
        // action would otherwise crowd them. Keep the coach at the right.
        bool StackHome => Safe.sizeDelta.x<2*(IconSize+2*Touch+3*Gap)+Touch;
        float SwitchStart => StackHome ? 0 : IconSize+Gap;
        float WorkWidth => Mathf.Clamp(Safe.sizeDelta.x-2*(SwitchStart+2*Touch+2*Gap),Touch,U(228));
        // The reviewed loaf has a minimum size relative to screen height. On
        // 4:3 tablets the canvas matches both axes and falls below that size.
        // Grow the whole ticket so the words keep their gap beside the loaf.
        float BubbleUnit => Mathf.Max(Unit,height/(Theme.reference.y*scale),.58f*pixelsPerPoint/scale);
        // The guest can stand close to the right edge of a short safe
        // area. Keep the tail on the guest without scaling the type or loaf down.
        float BubbleWidth => Mathf.Min(339*BubbleUnit, Safe.sizeDelta.x*.426f);
        float BubbleHeight => 94*BubbleUnit;
        float ReceiptWidth => DialogW;
        float ReceiptHeight => U(364)+ActionHeight;
        public const float LoafLeft = .033f, LoafRight = .265f, InkLeft = .279f, InkRight = .96f;
        public const float LoafBottom = .117f, LoafTop = .883f, InkBottom = .205f, InkTop = .795f;
        const float ClockGap=5, QueueGap=3;
        int lastSeconds = -1;
        string cachedBadge, cachedRequest, cachedMoney, cachedReport;
        Bread cachedLoaf = Bread.None;

        public void Connect(UnityAction act, UnityAction tomorrow, UnityAction sound, UnityAction haptics)
        {
            wallet=Sheet(shop,"Sales",PaperRole.Chip,U(152),U(56),true);
            walletCoin=Symbol(wallet.transform,art.Tool("coin"),0,0,U(36),Pigment.Cheese400);
            money=Caption(wallet.transform,"0",Theme.smallButton,.322f,.07f,.94f,.93f);
            progress=Sheet(shop,"Today",PaperRole.Chip,U(168),U(56),true);
            FitBadges();
            count=Caption(progress.transform,"",Theme.smallButton,.065f,.08f,.935f,.92f);
            order=Sheet(shop,"Ticket",PaperRole.Dialogue,BubbleWidth,BubbleHeight);
            loaf=Picture(order.transform,"Loaf",art.OrderPicture(OvenDay.Orderable[0].Id));
            loaf.rectTransform.anchorMin=new Vector2(LoafLeft,LoafBottom);
            loaf.rectTransform.anchorMax=new Vector2(LoafRight,LoafTop);
            loaf.rectTransform.offsetMin=loaf.rectTransform.offsetMax=Vector2.zero;
            request=Caption(order.transform,"",Theme.body,InkLeft,InkBottom,InkRight,InkTop);
            stamp=Key(shop,"Goal",act,0,0,Touch,Touch,null,PaperRole.Icon,true).image;
            Surface(stamp).Hint="지금 할 일";
            Symbol(Face(stamp),art.Tool("star"),0,0,U(36),Pigment.Cheese400);

            meter=Sheet(shop,"Oven timer",PaperRole.Chip,GaugeWidth,GaugeHeight,true);
            float x=-U(32),h=Theme.gaugeHeight;
            var rest=Gauge(meter.transform,"Remainder",x,0,RailWidth,h,Pigment.Cream200);
            heat=Gauge(rest.transform,"Heat",0,0,RailWidth,h,Pigment.Cheese400);
            float window=U(28);
            Gauge(meter.transform,"Perfect interval",x+(RailWidth+window)*.5f,0,window,h,Pigment.Mint500);
            seconds=Caption(meter.transform,"",Theme.smallButton,.772f,.07f,.956f,.93f);
            meter.gameObject.SetActive(false);
            Action=Key(shop,"Work",act,0,0,WorkWidth,ActionHeight,null,PaperRole.Primary);
            Action.gameObject.SetActive(false);
            next=Caption(Face(Action),"",Theme.button,.055f,.09f,.945f,.91f,TextAnchor.MiddleCenter,true);
            Sound=Key(shop,"Sound",sound,0,0,Touch,Touch,null,PaperRole.Secondary,true);
            soundLabel=Caption(Face(Sound),"",Theme.caption,.05f,.08f,.95f,.92f);
            Haptics=Key(shop,"Haptics",haptics,0,0,Touch,Touch,null,PaperRole.Secondary,true);
            FitSwitches();
            hapticsLabel=Caption(Face(Haptics),"",Theme.caption,.05f,.08f,.95f,.92f);

            report=Sheet(shop,"Till receipt",PaperRole.Panel,ReceiptWidth,ReceiptHeight);
            summary=Label(report.transform,"",Theme.title,0,ReceiptHeight/2-U(56),
                ReceiptWidth-2*Theme.padding,U(56),TextAnchor.MiddleCenter,true);
            BakerySign(summary,U(56),true);
            score=Label(report.transform,"",Theme.body,0,ActionHeight/2-U(32),ReceiptWidth-2*Theme.padding,U(224));
            Tomorrow=Key(report.transform,"Next day",tomorrow,0,0,U(220),ActionHeight,null,PaperRole.Primary);
            Place(Tomorrow.transform,.5f,0,0,Theme.padding+ActionHeight/2,U(220),ActionHeight);
            nextLabel=Caption(Face(Tomorrow),"내일 문 열기",Theme.button,.04f,.08f,.96f,.92f,TextAnchor.MiddleCenter,true);
        }

        public void Dispose()
        {
            ReleasePhoto();
            stock.Dispose();
        }

        void FitBadges()
        {
            float width=U(wideWallet ? 264 : 184);
            Place(wallet.transform,0,1,width/2,-U(28),width,U(56));
            Position(walletCoin.transform,U(BakeryTheme.KeyArt)-width/2,0,U(36),U(36));
            FitTotal(money,wideWallet ? .24f : .32f,wideWallet);
            Place(progress.transform,0,1,width+U(84)+Gap,-U(28),U(168),U(56));
            if (Haptics) FitSwitches();
        }

        void FitSwitches()
        {
            float remaining=(Safe.sizeDelta.x-WorkWidth)/2-SwitchStart-2*Gap;
            float w=Mathf.Clamp(remaining/2,Touch,U(144)),cx=SwitchStart+w/2;
            Place(Sound.transform,0,0,cx,Touch/2,w,Touch);
            Place(Haptics.transform,0,0,cx+w+Gap,Touch/2,w,Touch);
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
            float y = Mathf.Clamp((point.y - last.yMin)/scale+lift, h*.5f+ActionClearance, last.height/scale-h*.5f-GaugeHeight-Gap);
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

        static Pigment HeatColour(BakeGrade grade) => grade==BakeGrade.Burnt ? Pigment.Cocoa600 :
            grade==BakeGrade.Over ? Pigment.Cheese600 : Pigment.Cheese400;

        public static string Request(OvenDay day) =>
            day.Count > 1 ? $"{day.Ticket.Name} {day.Count}개" : day.Ticket.Name + " 주세요";

        // One card for both the 60-second round and the three-round day (issue #4 §4).
        public static string Receipt(OvenDay day, out string title, out string button)
        {
            var t = day.Closed ? day.DayTally : day.RoundTally;
            title = day.Closed ? $"{Count(day.Day)}일째 영업 끝" : $"{day.Round}판 정산";
            button = day.Closed ? "내일 문 열기" : "다음 판 시작";
            var pick = day.Candidate;
            // What was bought on this card comes first: it is on the menu from the next round.
            var fresh = day.FreshMenu;
            string invest = fresh.Count == 1 ? $"새 메뉴: {fresh[0].Name} · 판매가 +{day.BonusPercent}%"
                : fresh.Count > 1 ? $"새 메뉴 {fresh.Count}종 · 판매가 +{day.BonusPercent}%"
                : pick != null ? $"다음 투자: {pick.Name} {Count(pick.UnlockCost)}골드"
                : day.Goal != null ? $"다음 목표: {day.Goal.Name} {Count(day.Goal.UnlockCost)}골드" : "모든 메뉴를 열었어요";
            return $"빵 {t.served}개 · 최고 콤보 {t.bestCombo} · {Standing(t)}\n" +
                   $"{Grading.Label(BakeGrade.Perfect)} {t.perfect} · 보통 {t.normal} · " +
                   $"{Grading.Label(BakeGrade.Raw)} {t.raw} · {Grading.Label(BakeGrade.Burnt)} {t.burnt}\n" +
                   $"골드 +{Count(t.gold)} (팁 {Count(t.tips)}) · 지갑 {Count(day.Gold)}\n" + invest;
        }

        // Reputation only falls, when a guest gives up (issue #4 §3). Show the change,
        // so a good round reads as "unchanged" instead of a flat score of zero.
        public static string Standing(Tally t) =>
            t.reputation == 0 ? "평판 그대로" : $"평판 {t.reputation} (떠난 손님 {t.left}명)";

        public void Display(OvenDay day, BakehouseView view, float clock)
        {
            bool settling = day.Settling;
            report.gameObject.SetActive(settling);
            SetShade(settling && shop.gameObject.activeSelf);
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
            int total=day.Gold+(settling ? 0 : Mathf.Min(OvenDay.MaxGold-day.Gold,day.RoundTally.gold));
            if (wideWallet!=LongTotal(total))
            {
                wideWallet=LongTotal(total);
                FitBadges();
            }
            string wealth=Count(total);
            if (wealth!=cachedMoney) money.text=cachedMoney=wealth;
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
                float lift = BubbleHeight*.5f + U(8);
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
                var dial=view.ClockRect();
                float x=(dial.xMax-last.xMin)/scale+ClockGap+GaugeWidth/2;
                float y=Mathf.Max(GaugeHeight/2,(last.yMax-dial.center.y)/scale);
                Place(meter.transform,0,1,Mathf.Min(x,Safe.sizeDelta.x-GaugeWidth/2),-y,GaugeWidth,GaugeHeight);
                Level(heat,(float)day.Elapsed/day.BakeMs,RailWidth,Theme.gaugeHeight);
                Surface(heat).Paint(HeatColour(day.Heat));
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
                // Keep the pickup action clear of the queue and of the sound controls.
                Place(Action.transform,.5f,0,0,ActionHeight/2,WorkWidth,ActionHeight);
                Surface(Action).Paint(perfect ? Pigment.Mint500 : urgent ? Pigment.Cheese500 : Pigment.Cheese400);
            }
            bool guide = available && !oven;
            stamp.gameObject.SetActive(guide);
            if (guide)
            {
                Vector3 at = day.Target == Station.Board ? view.WindowPoint(-2.11f,.82f,.45f)
                    : day.Target == Station.Hearth ? view.WindowPoint(BakerPath.HearthX,1.52f,-1.02f)
                    : view.WindowPoint(2.05f,1.08f,.58f);
                Float(stamp,at,Touch,Touch,Touch*.65f+U(8)*Mathf.Sin(clock*4));
            }
        }
    }
}
