using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        readonly Image[] seatBadges=new Image[3], seatMenu=new Image[3];
        int seat;
        bool withSnack;

        void BuildReservations()
        {
            for(int i=0;i<3;i++)
            {
                var tag=seatBadges[i]=Picture(service,"Table order "+(i+1),linen);
                Cloth(tag,Color.white,24);
                seatMenu[i]=Art(tag.transform,art.Tool("pin_bread"),0,1,26,22);
            }
        }

        void PositionReservations(BakehouseView room)
        {
            for(int i=0;i<3;i++)
            {
                var tag=seatBadges[i];
                bool active=i<Store.Tables && Store.Table(i).paid==0 && Store.Hours!=ShopHours.Closed;
                tag.gameObject.SetActive(active);
                if (!active) continue;
                var p=lensPosition(room,WorkPlace.Window+i);
                // The visible badge sits on the 3D table. Its physical 44pt
                // target is the full table, including the cat behind the bread.
                Place(tag.transform,0,0,p.x+10,p.y-9,32,26);
                seatMenu[i].sprite=art.MenuPicture(Store.TableMenu(i));
                tag.color=Store.CanSetAside(i) ? Butter : Color.white;
            }
        }

        void VisitTable(int i)
        {
            seat=i;
            withSnack=false;
            ShowPage(Page.Table);
        }

        void TablePage()
        {
            var id=Store.TableMenu(seat);
            var ticket=Store.Table(seat);
            var menu=BakeryMenu.Get(id);
            bool prep=Store.Hours==ShopHours.Preparing;
            Title((seat+1)+"번 테이블   ·   "+(prep ? "오늘의 예약" : ticket.paid>0 ? "서빙 완료" : "창가 손님"));
            Art(Leaf,art.MenuPicture(id),-116,18,133,104);
            InkAt(Leaf,menu.Name,23,89,54,213,31);
            int quoted=ticket.paid>0 ? ticket.paid : Store.TableQuote(seat,withSnack);
            InkAt(Leaf,(ticket.paid>0 ? "받은 돈  " : "한 접시  ")+quoted+"G",20,89,16,213,28).color=LeafInk;
            InkAt(Leaf,"진열 "+Store.Stock(id)+"개    재료 "+Store.Packs(id)+"개분",16,89,-16,213,23);
            if (prep)
            {
                var setup=Store.Seating(seat);
                Line($"{SettingName(Store.At(seat))}  ·  {setup.seats}인석  ·  최대 {setup.turns}회  ·  팁 {setup.tip}G",-53,16);
                Choice("Set menu","메뉴 바꾸기",-139,-103,134,()=>ShowPage(Page.TableMenu),art.mint);
                Choice("Add setting","가구 배치",0,-103,130,()=>OpenDecor(seat));
                Choice("Find packs","재료 사기",139,-103,134,()=>Market(id));
                return;
            }
            if (ticket.paid>0)
            {
                string turn=Store.FullDay(seat) ? "오늘 예약 끝" : "다음 접시까지 "+(Store.StayLeft(seat)+999)/1000+"초";
                Line($"{ticket.served}명  ·  합계 {ticket.total}G  ·  {turn}",-53,16);
                Choice("Table back","가게로",0,-102,179,BackPage);
                return;
            }
            if (Store.TableRun>=0 || run.Pending>0 || !Store.HandsFree)
            {
                Line(Store.TableRun>=0 ? (Store.TableRun+1)+"번 테이블로 가져갈 빵을 챙겼어요." : "하던 일을 마치고 차려 줘요.",-53,16);
                Choice("Table back","가게로",0,-102,179,BackPage);
                return;
            }
            if (Store.CanSetAside(seat))
            {
                Line(Store.Snacks>0 ? "간식을 곁들이면 빵값을 20% 더 받아요." : "진열대에서 이 빵 하나를 가져와요.",-53,16);
                if (Store.Snacks>0)
                    Choice("Treat",withSnack ? "간식 빼기" : "간식 곁들이기 ("+Store.Snacks+")",-107,-102,193,()=>
                    {
                        withSnack=!withSnack;
                        ShowPage(Page.Table);
                    },art.mint);
                Choice("Serve table","차려 주기  "+quoted+"G",Store.Snacks>0 ? 106 : 0,-102,192,()=>
                {
                    if (!run.DeliverTo(seat,withSnack)) return;
                    Post();
                    ShowPage(Page.Floor);
                });
                return;
            }
            Line("이 빵을 구워서 진열하면 차려 줄 수 있어요.",-53,16);
            Choice("Mix table","한 개 준비하기",0,-102,194,()=>
            {
                if (!MixingSheet.Editable(run)) return;
                mixing=new MixingSheet(run);
                if (!mixing.Choose(menu)) return;
                mixing.Portions(1);
                ShowPage(Page.Mix);
            });
        }
    }
}
