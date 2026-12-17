using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        public Button Action { get; private set; }
        public Button Tomorrow { get; private set; }
        public Button Sound { get; private set; }
        Image wallet, progress, order, stamp, report, meter, heat;
        Text money, count, request, next, summary, score, soundLabel;
        bool cachedReady;
        int cachedOrder = -1, cachedSales = -1, cachedServed = -1, cachedDay = -1;

        public void Connect(UnityAction act, UnityAction tomorrow, UnityAction sound)
        {
            wallet = Picture(shop,"Sales",art.honey);
            Place(wallet.transform,0,1,68,-31,117,42);
            var icon = Picture(wallet.transform,"Coin",art.coin);
            Place(icon.transform,0,.5f,22,0,35,35);
            money = Caption(wallet.transform,"0",19,.36f,.23f,.88f,.74f);

            progress = Picture(shop,"Today",art.mint);
            Place(progress.transform,0,1,194,-31,126,42);
            count = Caption(progress.transform,"",17,.235f,.23f,.89f,.74f);
            order = Picture(shop,"Ticket",art.speech);
            request = Caption(order.transform,"",16,.095f,.365f,.775f,.725f);
            stamp = Press(shop,"Goal",art.paw,act).image;
            meter = Picture(shop,"Oven timer",art.bar);
            Place(meter.transform,.5f,0,0,32,155,52);
            heat = Picture(meter.transform,"Heat",art.fill);
            Place(heat.transform,.5f,.5f,0,0,155,52);
            heat.type = Image.Type.Filled;
            heat.fillMethod = Image.FillMethod.Horizontal;
            Action = Press(shop,"Work",art.honey,act);
            Place(Action.transform,1,0,-99,44,174,63);
            next = Caption(Action.transform,"",21,.24f,.23f,.89f,.74f);
            Sound = Press(shop,"Sound",art.mint,sound);
            Place(Sound.transform,0,0,58,35,97,50);
            soundLabel = Caption(Sound.transform,"",15,.24f,.23f,.89f,.74f);

            report = Picture(shop,"Till receipt",art.paper);
            Place(report.transform,.5f,.5f,0,0,368,231);
            summary = Caption(report.transform,"",27,.125f,.635f,.875f,.795f);
            score = Caption(report.transform,"",18,.1f,.394f,.9f,.635f);
            Tomorrow = Press(report.transform,"Next day",art.honey,tomorrow);
            Place(Tomorrow.transform,.5f,0,0,58,187,56);
            Caption(Tomorrow.transform,"내일 문 열기",19,.24f,.23f,.89f,.74f);
        }

        public void SoundLabel(bool audible) => soundLabel.text = audible ? "소리 켬" : "소리 끔";

        static bool Over(Component t, Vector2 point) => t != null && t.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)t.transform,point);

        bool OnShopUI(Vector2 point) => Over(Home,point) || Over(stamp,point) || Over(Action,point) || Over(Tomorrow,point)
            || Over(Sound,point) || Over(progress,point) || Over(wallet,point) || Over(report,point);

        void Float(Image image, Vector3 point, float w, float h, float lift)
        {
            float x = Mathf.Clamp((point.x - last.xMin)/scale, w*.5f+5, last.width/scale-w*.5f-5);
            float y = Mathf.Clamp((point.y - last.yMin)/scale+lift, h*.5f+72, last.height/scale-h*.5f-62);
            Place(image.transform,0,0,x,y,w,h);
        }

        static string Verb(Service step, bool fan)
        {
            switch (step)
            {
                case Service.Order: return "반죽하기";
                case Service.Kneading: return "반죽 중";
                case Service.Dough: return "오븐에 쏙";
                case Service.Baking: return fan ? "불 지피기" : "굽는 중";
                case Service.Baked: return "빵 꺼내기";
                case Service.Bread: return "건네기";
                case Service.Serving: return "건네는 중";
                default: return "고마워요";
            }
        }

        public void Display(OvenDay day, BakehouseView view, float clock)
        {
            report.gameObject.SetActive(day.Closed);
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
            wallet.gameObject.SetActive(serving);
            progress.gameObject.SetActive(serving);
            Sound.gameObject.SetActive(serving);
            Action.gameObject.SetActive(serving);
            bool showRequest = serving && day.Phase != Service.Thanks && day.Phase != Service.Serving && day.Phase != Service.Bread;
            order.gameObject.SetActive(showRequest);
            if (showRequest)
                Float(order,view.WindowPoint(3.38f,1.45f,.52f),170,68,35);
            bool oven = day.Phase == Service.Baking;
            meter.gameObject.SetActive(oven);
            if (oven) heat.fillAmount = Mathf.Clamp01((float)day.Elapsed/day.BakeMs);

            Action.interactable = serving && !day.Busy && (!oven || day.CanFan);
            Action.image.sprite = day.Phase == Service.Baked ? art.mint : art.honey;
            next.text = Verb(day.Phase,day.CanFan);
            bool guide = Action.interactable && !oven;
            stamp.gameObject.SetActive(guide);
            if (guide)
            {
                Vector3 at = day.Target == Station.Board ? view.WindowPoint(-2.11f,.82f,.45f)
                    : day.Target == Station.Hearth ? view.WindowPoint(BakerPath.HearthX,1.52f,-1.02f)
                    : view.WindowPoint(2.05f,1.08f,.58f);
                Float(stamp,at,50,55,29+3*Mathf.Sin(clock*4));
            }
        }
    }
}
