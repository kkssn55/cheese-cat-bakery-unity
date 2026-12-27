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
            Surface(mail).Paint(waiting ? Pigment.Cheese400 : Pigment.Cream100);
            Surface(mail).Hint=waiting ? "단골의 편지와 오늘 장부" : "오늘 장부";
        }

        static string OrderName(Bread bread) => bread==Bread.None ? "주문한 빵" : ShopMenu.Get(bread).Name;

        void PostPage()
        {
            var letter=Store.Letter;
            if (!Store.HasLetter)
            {
                Panel(DialogW,U(211));
                Title("단골의 편지");
                Symbol(Leaf,Theme.letter,0,FirstY-U(33),U(55));
                string current=letter.left==0 ? "빵을 기다리는 단골이 편지를 보내요." :
                    $"{OrderName(letter.bread)} 한 개에 팁 {letter.tip}골드 · {letter.left}번 남음";
                Ribbon(current,FirstY-U(91));
                Line($"오늘 받은 단골 팁  {Store.Report.neighbour}골드",FirstY-U(135));
                Line($"다음 편지까지 영업 {Store.PostSeconds}초",FirstY-U(175),Theme.caption);
                Footer("Return to counter","영업 계속",()=>ShowPage(Page.Floor));
                return;
            }
            Panel(MenuW,U(253));
            Title("단골의 편지");
            TopLink("Open ledger","오늘 장부",()=>ShowPage(Page.Ledger));
            Line("다음 네 번의 판매에 어떤 빵을 추천할까요?",FirstY-TextRow*.5f,Theme.body);
            int issue=letter.issue;
            float w=(Inner-Theme.cardGap)*.5f;
            void One(bool second)
            {
                var v=Store.ReadLetter(second);
                float x=(second ? 1 : -1)*(w+Theme.cardGap)*.5f;
                var row=Note("Invitation",x,FirstY-U(123),w,U(158)).transform;
                Draw(row,v.Bread==Bread.None ? Theme.letter : art.MenuPicture(v.Bread),0,U(40),U(55),U(55));
                Label(row,OrderName(v.Bread),Theme.body,0,0,w-2*Theme.padding,TextRow);
                Label(row,$"다음 손님 4명 중 {v.InLine}명 주문",Theme.caption,0,-U(42),w-Theme.padding,TextRow);
                Footer(second ? "Second choice" : "First choice","한 개에 +"+v.Tip+"골드",()=>
                {
                    if (!Store.Answer(issue,second)) return;
                    Post(Foley.Page);
                    ShowPage(Page.Floor);
                    Notify(OrderName(v.Bread)+" · 단골 팁 +"+v.Tip+"골드");
                },second ? 1 : -1,!second);
            }
            One(false);
            One(true);
            Line(letter.left>0 ? $"고르면 남은 {letter.left}번을 새 추천으로 바꿔요." :
                "주문대로 건넸을 때만 팁을 받아요. 지점 납품은 제외해요.",FirstY-U(227),Theme.caption);
        }
    }
}
