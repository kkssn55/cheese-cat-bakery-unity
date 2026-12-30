using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        bool hasMail;

        void DrawMail()
        {
            bool waiting=Store.HasLetter;
            if (waiting==hasMail) return;
            hasMail=waiting;
            journalIcon.sprite=waiting ? Theme.letter : art.Tool("book");
            Surface(journalButton).Paint(waiting ? Pigment.Mint500 : Pigment.Cream100);
            Surface(journalButton).Hint=waiting ? "단골의 편지와 오늘 장부" : "오늘 장부";
        }

        static string OrderName(Bread bread) => bread==Bread.None ? "주문한 빵" : ShopMenu.Get(bread).Name;

        void PostPage()
        {
            var letter=Store.Letter;
            if (!Store.HasLetter)
            {
                Panel(DialogW,U(212));
                Title("단골의 편지");
                Symbol(Leaf,Theme.letter,0,FirstY-U(32),U(56));
                string current=letter.left==0 ? "빵을 기다리는 단골이 편지를 보내요." :
                    $"{OrderName(letter.bread)} 한 개에 팁 {letter.tip}골드 · {letter.left}번 남음";
                Ribbon(current,FirstY-U(92));
                Line($"오늘 받은 단골 팁  {Store.Report.neighbour}골드",FirstY-U(136));
                Line($"다음 편지까지 영업 {Store.PostSeconds}초",FirstY-U(176),Theme.caption);
                Footer("Return to counter","영업 계속",()=>ShowPage(Page.Floor));
                return;
            }
            Panel(MenuW,U(252));
            Title("단골의 편지");
            TopLink("Open ledger","오늘 장부",()=>ShowPage(Page.Ledger));
            Line("다음 손님 4명의 주문과 예산을 살펴봐요.",FirstY-TextRow*.5f,Theme.body);
            int issue=letter.issue;
            float w=(Inner-Theme.cardGap)*.5f;
            void One(bool second)
            {
                var v=Store.ReadLetter(second);
                float x=(second ? 1 : -1)*(w+Theme.cardGap)*.5f;
                var row=Note("Invitation",x,FirstY-U(124),w,U(160)).transform;
                string name=OrderName(v.Bread);
                float halfName=U(name.Length*Theme.body*.5f);
                Draw(row,v.Bread==Bread.None ? Theme.letter : art.RecipePicture(v.Bread),
                    -halfName-U(8),U(48),U(56),U(56));
                Label(row,name,Theme.body,U(36),U(48),2*halfName+U(24),TextRow);
                Label(row,$"주문 {v.InLine}명 · 구매 예상 {v.Buyers}명",Theme.caption,0,-U(8),w-Theme.padding,TextRow);
                Label(row,$"진열 {v.OnShelf}개 · 준비 중 {v.Preparing}개",Theme.caption,0,-U(48),w-Theme.padding,TextRow);
                Footer(second ? "Second choice" : "First choice","한 개에 +"+v.Tip+"골드",()=>
                {
                    if (!Store.Answer(issue,second)) return;
                    Post(Foley.Page);
                    ShowPage(Page.Floor);
                    Notify($"{name} 판매 시 단골 팁 {v.Tip}골드");
                },second ? 1 : -1,!second);
            }
            One(false);
            One(true);
            Line(letter.left>0 ? $"고르면 남은 {letter.left}번을 새 추천으로 바꿔요." :
                "매장 판매 4번 동안 주문대로 건네면 팁을 받아요.",FirstY-U(228),Theme.body);
        }
    }
}
