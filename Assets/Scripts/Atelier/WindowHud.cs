using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        void WindowPage()
        {
            Panel(Store.CanDecorate ? MenuW : DialogW,U(276));
            if (Store.CanDecorate)
            {
                VisitHeading("창가 우유 세트");
                TopLink("Choose decor","창가 꾸미기",OpenStyles);
            }
            else Title("창가 우유 세트");
            var plain=Store.EstimateBoard(Store.MenuSelection,false);
            var combo=Store.EstimateBoard(Store.MenuSelection,true);
            var id=Store.Featured.Id;
            int milk=BakeryBusiness.MilkPrice(id);
            Draw(Leaf,art.MenuPicture(id),-U(40),FirstY-U(36),U(70),U(65));
            Draw(Leaf,art.Tool("milk"),U(40),FirstY-U(36),U(54),U(65));
            string when=Store.PreviewTomorrow ? "내일 " : "";
            Line($"{Name(id)}에 +{milk}골드 · {when}우유 원가 {Store.ForecastMilkCost}",FirstY-U(94),Theme.body);
            Line("창가 손님이 정가 이상으로 살 때 함께 팔아요.",FirstY-U(134),Theme.caption);
            int gain=combo.Margin-plain.Margin;
            string reason=Store.Decor==WindowStyle.Original ? "" : " · 창가 팁 포함";
            Ribbon(Store.TableGuests==0 && !Store.PreviewTomorrow ? "새 테이블은 내일부터 손님을 받아요." :
                $"{when}세트 {combo.Cups}개 예상 · 이익 {Signed(gain)}골드"+reason,FirstY-U(177));
            var r=Store.Report;
            Line($"오늘 우유 {r.cups}잔   ·   매출 {r.drinks}   ·   이익 {r.drinks-r.cups*Store.MilkCost}골드",
                FirstY-U(223),Theme.caption);
            Line(Store.OfferMilk ? "세트 판매 중" : "빵만 판매 중",FirstY-U(258),Theme.caption);
            Footer("Leave sets","돌아가기",BackPage,-1,false);
            bool enabled=!Store.OfferMilk;
            Footer("Change sets",enabled ? "세트도 팔기" : "빵만 팔기",()=>
            {
                if (!Store.SetMilk(enabled)) return;
                Post(Foley.Page);
                ShowPage(Page.Window);
            },1);
        }
    }
}
