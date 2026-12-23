using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        readonly int[] basket=new int[BakeryMenu.Slots];
        readonly List<Bread> marketList=new List<Bread>();
        readonly Text[] amounts=new Text[3];
        readonly Button[] plus=new Button[3], minus=new Button[3];
        Text basketLabel,afterBuy;
        Button pay;
        int firstPack;
        Bread refillBread;
        bool showFacilities;
        string investmentName,investmentEffect;

        void Market(Bread focus=Bread.None,bool restock=false)
        {
            if (Store.Hours==ShopHours.Closed) return;
            buyingForMix=restock;
            Array.Clear(basket,0,basket.Length);
            marketList.Clear();
            void Offer(Bread id)
            {
                if (id!=Bread.None && Store.CanOrder(id) && !marketList.Contains(id)) marketList.Add(id);
            }
            Offer(Bread.Loaf);
            Offer(Bread.Croissant);
            Offer(Bread.Cheese);
            foreach (var r in BakeryMenu.All) Offer(r.Id);
            bool preparing=Store.Hours==ShopHours.Preparing;
            if (focus==Bread.None || !marketList.Contains(focus)) focus=preparing ? Store.Featured.Id : NeedPack();
            if (!marketList.Contains(focus)) focus=Store.Target.Id;
            refillBread=focus;
            firstPack=Math.Max(0,marketList.IndexOf(focus)/3*3);
            int funds=Store.Cash;
            void Suggest(Bread id,int n)
            {
                if (id==Bread.None || !Store.CanOrder(id) || basket[(int)id]>0 || !marketList.Contains(id) ||
                    marketList.IndexOf(id)/3!=firstPack/3) return;
                int cost=Store.KitPrice(id);
                int count=Math.Min(Math.Max(0,n-Store.Packs(id)),funds/cost);
                basket[(int)id]=count;
                while (count>0 && Store.BasketCost(basket)<0) basket[(int)id]=--count;
                funds-=count*cost;
            }
            if (restock) Suggest(focus,mixing.Count);
            else if (Store.TotalPacks==0 && preparing && Store.Trial==null)
            {
                // The group's three come on top of what the visitors before it take.
                int Morning(Bread id) => id==Store.PartyBread ? Math.Max(3,Store.PartyNeed) : 3;
                Suggest(focus,Morning(focus));
                var second=focus==Store.Trend ? Store.WeatherBread : Store.Trend;
                Suggest(second,Morning(second));
                if (funds==Store.Cash) Suggest(Bread.Loaf,1);
            }
            else Suggest(focus,Store.Trial?.Id==focus ? 1 : focus!=Store.Wanted ? Store.Portions :
                Math.Max(Store.Portions,Store.OrderSize(Store.Completed)-Store.Reserved(focus)));
            ShowPage(Page.Market);
        }

        void UpdateBill()
        {
            int bill=Store.BasketCost(basket);
            afterBuy.text="남는 돈 "+Count(Store.Cash-bill)+"G";
            pay.interactable=bill>0 && bill<=Store.Cash;
            basketLabel.text=bill>0 ? bill+"G 구입" : "수량 선택";
            for (int n=0;n<3 && n+firstPack<marketList.Count;n++)
            {
                var id=marketList[firstPack+n];
                int qty=basket[(int)id];
                amounts[n].text=qty+"개";
                basket[(int)id]++;
                int larger=Store.BasketCost(basket);
                basket[(int)id]=qty;
                plus[n].interactable=larger>0 && larger<=Store.Cash;
                minus[n].interactable=qty>0;
            }
        }

        void PurchaseIngredients()
        {
            // Keep the whole forecast to the left of the shortcut, even for the longest bread name.
            InkAt(Leaf,"재료 사기",23,-140,101,130,37,TextAnchor.MiddleLeft);
            InkAt(Leaf,Weather+", "+Name(Store.Trend)+" 인기",15,5,101,134,21).name="Market heading";
            Choice("Shortages","부족분",121,106,87,OpenRefill,art.mint,16,50);
            for(int i=0;i<3 && i+firstPack<marketList.Count;i++)
            {
                var id=marketList[firstPack+i];
                var r=BakeryMenu.Get(id);
                float y=54-52.5f*i;
                int packs=Store.Packs(id), wanted=Store.Demand(id);
                Art(Leaf,Concealed(r) ? art.Tool("pin_star") : art.MenuPicture(id),-190,y,42,38);
                InkAt(Leaf,BowlName(r),16,-116,y+11,92,21,TextAnchor.MiddleLeft);
                InkAt(Leaf,Store.KitPrice(id)+"G",16,-36,y+11,54,21,TextAnchor.MiddleRight).color=
                    Store.KitPrice(id)>BakeryMenu.Cost(id) ? RoseInk : LeafInk;
                Meter(Leaf,-120,y-11,84,9,Part(packs,wanted),packs<wanted ? BarRose : BarLeaf);
                InkAt(Leaf,packs+"/"+wanted+"개분",14,-42,y-11,66,18,TextAnchor.MiddleRight);
                minus[i]=Choice("Less "+id,"-",42,y,53,()=>{ basket[(int)id]--; UpdateBill(); },art.mint,22,50);
                amounts[i]=InkAt(Leaf,"",18,103,y,58,25);
                plus[i]=Choice("More "+id,"+",166,y,53,()=>{ basket[(int)id]++; UpdateBill(); },art.honey,22,50);
            }
            if (marketList.Count-firstPack==1 && Store.Trial!=null)
            {
                Line(Store.Trial.Hint,-10);
                Line("한 개만 먼저 구워서 맛을 확인해요.",-41,16);
            }
            if (marketList.Count>3)
                Choice("More packs","다음",-171,-104,72,()=>
                {
                    firstPack=firstPack+3>=marketList.Count ? 0 : firstPack+3;
                    ShowPage(Page.Market);
                },art.Tool("pill_pink"),16,50);
            afterBuy=InkAt(Leaf,"",16,marketList.Count>3 ? -52 : -90,-104,marketList.Count>3 ? 150 : 210,22);
            pay=Choice("Buy packs","",124,-104,172,()=>
            {
                if (!(buyingForMix ? mixing.Restock(basket) : Store.Buy(basket))) return;
                noticeLeft=0;
                Post(1.36f);
                if (buyingForMix) { buyingForMix=false; ShowPage(Page.Mix); }
                else ShowPage(Page.Floor);
            },null,17,50);
            basketLabel=pay.GetComponentInChildren<Text>();
            UpdateBill();
        }

        // Keep the plan in the sheet until the owner starts service. Closing
        // the paper or returning to the pantry leaves today's paid packs intact.
        readonly Bread[] morningBread=new Bread[2];
        readonly int[] morningQty=new int[2];

        void PlanTrays()
        {
            if (!Store.CanPlanTrays) return;
            bool Ready(Bread id) => Store.Known(id) && Store.Packs(id)>0;
            Bread first=Ready(Store.Pinned.Id) ? Store.Pinned.Id : Store.Featured.Id;
            if (!Ready(first))
                foreach(var r in BakeryMenu.All)
                    if (Ready(r.Id)) { first=r.Id; break; }
            Bread other=Store.Trend;
            if (other==first || !Ready(other))
            {
                other=first;
                foreach(var r in BakeryMenu.All)
                    if (r.Id!=first && Ready(r.Id) && (other==first || Store.Demand(r.Id)>Store.Demand(other)))
                        other=r.Id;
            }
            // Two recipes may share the last bottle of milk after a partial
            // restock. Pick a pair that fits the physical bins, not their labels.
            if (Store.TrayLimit(first,other,1)==0)
            {
                Bread partner=Bread.None;
                foreach(var r in BakeryMenu.All)
                    if (Ready(r.Id) && Store.TrayLimit(first,r.Id,1)>0) { partner=r.Id; break; }
                if (partner==Bread.None)
                {
                    foreach(var r in BakeryMenu.All)
                    {
                        if (!Ready(r.Id)) continue;
                        foreach(var second in BakeryMenu.All)
                            if (Ready(second.Id) && Store.TrayLimit(r.Id,second.Id,1)>0)
                            { first=r.Id; partner=second.Id; break; }
                        if (partner!=Bread.None) break;
                    }
                }
                if (partner==Bread.None) return;
                other=partner;
            }
            morningBread[0]=first;
            morningBread[1]=other;
            morningQty[0]=Math.Min(Store.Portions,Store.TrayLimit(first,other,1));
            morningQty[1]=Math.Min(3,Store.TrayLimit(other,first,morningQty[0]));
            ShowPage(Page.Trays);
        }

        Bread OtherRecipe(int slot)
        {
            var current=morningBread[slot];
            var other=morningBread[1-slot];
            var recipes=BakeryMenu.All;
            int start=recipes.IndexOf(BakeryMenu.Get(current));
            for(int i=1;i<recipes.Count;i++)
            {
                var id=recipes[(start+i)%recipes.Count].Id;
                if (Store.TrayLimit(id,other,morningQty[1-slot])>0) return id;
            }
            return Bread.None;
        }

        void OpeningTrays()
        {
            Title("오븐에 넣을 첫 두 판");
            int cost=0;
            for (int i=0;i<2;i++)
            {
                int slot=i;
                Bread id=morningBread[i],other=morningBread[1-i],next=OtherRecipe(i);
                int limit=Store.TrayLimit(id,other,morningQty[1-i]);
                int n=morningQty[i];
                var r=BakeryMenu.Get(id);
                cost+=Store.Cost(r)*n;
                float y=51-i*62;
                Art(Leaf,art.MenuPicture(id),-184,y,41,38);
                InkAt(Leaf,$"{i+1}번  {r.Name}",17,-92,y+11,126,23,TextAnchor.MiddleLeft);
                InkAt(Leaf,$"{BakeTime(r.Seconds)}초  ·  판매 {Store.Price(id)}G",14,-92,y-10,126,22,TextAnchor.MiddleLeft);
                // With exactly two full orders, swap their positions without
                // taking a pack reserved on the other tray.
                bool swap=next==Bread.None && id!=other;
                var change=Choice("Switch tray "+i,swap ? "맞바꾸기" : "바꾸기",13,y,81,()=>
                {
                    if (swap)
                    {
                        Array.Reverse(morningBread);
                        Array.Reverse(morningQty);
                    }
                    else
                    {
                        morningBread[slot]=next;
                        morningQty[slot]=Math.Min(n,Store.TrayLimit(next,other,morningQty[1-slot]));
                    }
                    ShowPage(Page.Trays);
                },art.mint,15);
                change.interactable=swap || next!=Bread.None;
                Choice("Less tray "+i,"-",85,y,52,()=>
                {
                    morningQty[slot]--;
                    ShowPage(Page.Trays);
                },art.mint,22).interactable=n>1;
                InkAt(Leaf,n+"개",17,133,y,41,27);
                Choice("More tray "+i,"+",181,y,52,()=>
                {
                    morningQty[slot]++;
                    ShowPage(Page.Trays);
                },art.honey,22).interactable=n<limit;
            }
            int difference=Store.Seconds(BakeryMenu.Get(morningBread[0]))-Store.Seconds(BakeryMenu.Get(morningBread[1]));
            Line(difference==0 ? "두 판이 동시에 익어요. 한 판씩 꺼내요." :
                $"{(difference<0 ? 1 : 2)}번이 {BakeTime(Math.Abs(difference))}초 먼저 익어요.",-60,16);
            InkAt(Leaf,$"{morningQty[0]+morningQty[1]}개  ·  원가 {cost}G",17,-94,-107,201,29);
            Choice("Bake both","두 판으로 시작",111,-106,181,()=>
            {
                if (!Store.OpenWithTrays(morningBread[0],morningQty[0],morningBread[1],morningQty[1])) return;
                run.Cancel();
                Post(1.6f);
                ShowPage(Page.Floor);
            });
        }

        void Checklist()
        {
            Title("오늘의 목표");
            for(int i=0;i<3;i++)
            {
                float y=57-36*i;
                bool done=Store.Goal(i);
                Art(Leaf,done ? art.Tool("check") : i==0 ? art.MenuPicture(Bread.Loaf) :
                    i==1 ? art.MenuPicture(Store.Trend) : art.coin,-189,y,33,31);
                InkAt(Leaf,i==0 ? "첫 빵 팔기" : i==1 ? Name(Store.Trend)+" 2개 팔기" :
                    "순이익 "+Store.TargetProfit+"G 남기기",17,-68,y,196,24,TextAnchor.MiddleLeft);
                long have=i==0 ? Store.UnitsSold : i==1 ? Store.Sold(Store.Trend) : Store.Profit, need=i==0 ? 1 : i==1 ? 2 : Store.TargetProfit;
                Meter(Leaf,89,y,110,11,done ? 1 : Part(have,need),BarLeaf);
                InkAt(Leaf,done ? "달성" : i<2 ? have+"/"+need : Count(have)+"G",16,181,y,64,22,TextAnchor.MiddleRight).color=done ? LeafInk : Ink;
            }
            Line(Store.Regulars<4 ? "셋을 다 채우면 내일부터 단골이 한 명 늘어요." :
                "단골 네 명이 매일 찾아와요.",-54,15);
            Choice("Goal ledger","손익 장부",-157,-102,98,()=>ShowPage(Store.Hours==ShopHours.Closed ? Page.Books : Page.Ledger),art.honey,16);
            Choice("Growth","다른 목표",-53,-102,99,OpenProgress,art.mint,16);
            Choice("Manage shop","가게 경영",52,-102,99,OpenDesk,art.mint,16);
            Choice("Goal back","돌아가기",157,-102,99,BackPage,art.mint,16);
        }

        static string Site(int i) => i==0 ? "역 앞점" : "공원점";
        void Network()
        {
            // Keep the skyline clear. The three paper controls sit below the actual
            // sites; locked sites never imitate purchased shops.
            float top=Mathf.Min(Safe.sizeDelta.y*.5f-32,151);
            float baseLine=-top+8;
            InkAt(Art(Leaf,art.ribbon,0,top,224,50,false).transform,
                $"우리 빵집  ·  {Store.Branches+1}곳",20,5,-3,200,27);
            if(Store.Hours!=ShopHours.Closed)
                Choice("Supply","재료 사기",-184,top,110,()=>Market(),art.mint,16);
            var close=Paper(Leaf,"Close page",art.Tool("close"),BackPage,208,top,50,50);
            close.image.preserveAspect=true;
            for(int i=-1;i<2;i++)
            {
                int branch=i;
                float x=i*150;
                bool owned=i<Store.Branches;
                string name=i<0 ? "본점" : Site(i);
                int amount=i<0 ? Store.Sales-Store.BranchIncome : Store.BranchSales(i);
                var panel=Art(Leaf,art.Tool("tray"),x,baseLine+51,148,78,false);
                InkAt(panel.transform,name+(owned ? "  "+Gold(amount)+"G" : "  준비 중"),17,0,15,126,21);
                string order=i<0 ? "진열 "+Store.OnDisplay+"개" : !owned ? "마감 후 확장" :
                    Name(BakeryBusiness.BranchBread(i))+" "+Store.Dispatches(i)+"/"+BakeryBusiness.BranchLimit(i);
                InkAt(panel.transform,order,15,0,-4,127,21);
                if (i<0)
                {
                    Choice("Network home","본점으로",x,baseLine,138,BackPage,art.mint);
                    continue;
                }
                bool full=Store.Dispatches(i)==BakeryBusiness.BranchLimit(i);
                int price=BakeryBusiness.BranchPrice(i);
                if (Store.GoldenStock(BakeryBusiness.BranchBread(i))>0) price=BakeryBusiness.GoldenPrice(price);
                string caption=!owned ? "미개점" : full ? "납품 완료" :
                    Store.Hours==ShopHours.Open ? "보내기 "+price+"G" : "영업 중 납품";
                var send=Choice("Ship "+i,caption,x,baseLine,138,()=>
                {
                    if (!Store.Ship(branch)) return;
                    Post(1.54f);
                    ShowPage(Page.Network);
                });
                send.interactable=Store.CanShip(i);
            }
        }
    }
}
