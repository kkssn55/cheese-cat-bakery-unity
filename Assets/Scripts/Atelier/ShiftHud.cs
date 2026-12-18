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
        Image wallet, progress, order, stamp, report, meter, heat;
        Text money, count, request, next, summary, score, soundLabel, seconds;
        const float GaugeWidth = 155, GaugeHeight = 52;
        const float RailLeft = 56, RailWidth = 42, RailHeight = 16, RailY = 21;
        const int WarningMs = OvenDay.GoldenMs / 4;
        static readonly Color32 BakingYellow = new Color32(255,215,64,255);
        static readonly Color32 AlertRed = new Color32(241,64,50,255);
        Sprite stripes;
        int lastSeconds = -1;
        bool cachedReady;
        int cachedOrder = -1, cachedSales = -1, cachedServed = -1, cachedDay = -1;

        public void Connect(UnityAction act, UnityAction tomorrow, UnityAction sound)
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
            request = Caption(order.transform,"",16,.095f,.365f,.775f,.725f);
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

            report = Picture(shop,"Till receipt",art.paper);
            Place(report.transform,.5f,.5f,0,0,368,231);
            summary = Caption(report.transform,"",27,.125f,.635f,.875f,.795f);
            score = Caption(report.transform,"",18,.1f,.394f,.9f,.635f);
            Tomorrow = Press(report.transform,"Next day",art.honey,tomorrow);
            Place(Tomorrow.transform,.5f,0,0,58,187,56);
            Caption(Tomorrow.transform,"내일 문 열기",19,.24f,.23f,.89f,.74f);
        }

        void StitchedPaper(string name, Sprite paper, float left, float width)
        {
            var band = Box(meter.transform,name).gameObject.AddComponent<RawImage>();
            // Both sheets keep oven_track's native size and stitches. The palette
            // and monochrome weave are in the art, with no runtime colour wash.
            band.texture = paper.texture;
            band.uvRect = new Rect(.38f,.195f,.434f,.43f);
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

        public void SoundLabel(bool audible) => soundLabel.text = audible ? "소리 켬" : "소리 끔";

        static bool Over(Component t, Vector2 point) => t != null && t.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)t.transform,point);

        bool OnShopUI(Vector2 point) => Over(Home,point) || Over(stamp,point) || Over(Action,point) || Over(Tomorrow,point)
            || Over(Sound,point) || Over(progress,point) || Over(wallet,point) || Over(report,point) || Over(meter,point);

        void Float(Image image, Vector3 point, float w, float h, float lift)
        {
            float x = Mathf.Clamp((point.x - last.xMin)/scale, w*.5f+5, last.width/scale-w*.5f-5);
            float y = Mathf.Clamp((point.y - last.yMin)/scale+lift, h*.5f+72, last.height/scale-h*.5f-62);
            Place(image.transform,0,0,x,y,w,h);
        }

        static string Verb(Service step)
        {
            switch (step)
            {
                case Service.Order: return "반죽하기";
                case Service.Dough: return "오븐에 쏙";
                case Service.Baking: return "부채질";
                case Service.Baked: return "빵 꺼내기";
                case Service.Bread: return "건네기";
                default: return string.Empty;
            }
        }

        public void Display(OvenDay day, BakehouseView view, float clock)
        {
            report.gameObject.SetActive(day.Closed);
            shade.gameObject.SetActive(day.Closed && shop.gameObject.activeSelf);
            if (day.Closed)
            {
                summary.text = day.Day + "일째 영업 끝";
                score.text = $"오늘 매출  {day.Sales}골드\n노릇하게 구운 빵  {day.Hearts}개";
            }
            bool ready = day.Phase == Service.Baked;
            if (ready != cachedReady || day.Day != cachedDay || day.Order != cachedOrder ||
                day.Served != cachedServed || day.Sales != cachedSales)
            {
                cachedReady = ready;
                cachedDay = day.Day;
                cachedServed = day.Served;
                cachedSales = day.Sales;
                cachedOrder = day.Order;
                money.text = day.Sales.ToString();
                count.text = $"손님 {day.Order+1}/{OvenDay.Orders}";
                request.text = ready ? day.Ticket.Grade + " 완성" : day.Ticket.Name + " 주세요";
            }
            bool serving = !day.Closed;
            Home.gameObject.SetActive(serving);
            wallet.gameObject.SetActive(serving);
            progress.gameObject.SetActive(serving);
            Sound.gameObject.SetActive(serving);
            bool showRequest = serving && day.Phase != Service.Thanks && day.Phase != Service.Serving && day.Phase != Service.Bread;
            order.gameObject.SetActive(showRequest);
            if (showRequest)
                Float(order,view.WindowPoint(3.68f,1.45f,.52f),158,64,36);
            bool oven = day.Phase == Service.Baking;
            meter.gameObject.SetActive(oven);
            if (oven)
            {
                var arch = view.WindowPoint(BakerPath.HearthX,2.21f,-1.35f);
                float y = Mathf.Max(8+GaugeHeight*.5f,(last.yMax-arch.y)/scale-GaugeHeight*.5f-14);
                Place(meter.transform,0,1,(arch.x-last.xMin)/scale,-y,GaugeWidth,GaugeHeight);
                heat.fillAmount = Mathf.Clamp01((float)day.Elapsed/day.BakeMs);
                heat.color = day.RemainingMs <= WarningMs ? AlertRed : BakingYellow;
                int remaining = (day.RemainingMs+999)/1000;
                if (remaining != lastSeconds)
                {
                    lastSeconds = remaining;
                    seconds.text = remaining+"초";
                }
            }

            // Reuse the same control and handler. During the cooldown there is no
            // empty paper, stale label or invisible input target over the floor.
            bool available = day.Target != Station.None && (!oven || day.CanFan);
            Action.interactable = available;
            Action.gameObject.SetActive(available);
            next.text = available ? Verb(day.Phase) : string.Empty;
            // Baking ends when the tray is ready. From then on only the pickup
            // controls show the two-second heart window and its final warning.
            bool urgent = ready && day.Elapsed >= OvenDay.GoldenMs-WarningMs;
            if (available)
            {
                if (oven || ready) Place(Action.transform,.5f,0,0,44,154,60);
                else Place(Action.transform,1,0,-99,44,174,63);
                Action.image.sprite = ready && !urgent ? art.mint : art.honey;
                Action.image.color = urgent ? new Color(1,.69f,.65f,1) : Color.white;
            }
            bool guide = available && !oven;
            stamp.gameObject.SetActive(guide);
            if (guide)
            {
                stamp.color = urgent ? (Color)AlertRed : Color.white;
                Vector3 at = day.Target == Station.Board ? view.WindowPoint(-2.11f,.82f,.45f)
                    : day.Target == Station.Hearth ? view.WindowPoint(BakerPath.HearthX,1.52f,-1.02f)
                    : view.WindowPoint(2.05f,1.08f,.58f);
                Float(stamp,at,50,55,29+3*Mathf.Sin(clock*4));
            }
        }
    }
}
