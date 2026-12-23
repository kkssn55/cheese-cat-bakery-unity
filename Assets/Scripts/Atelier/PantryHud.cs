using System;
using System.Collections.Generic;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        int supplyOffset,lot,quantity;
        readonly List<int> supplySlots=new List<int>();

        static string SupplyName(int slot)
        {
            if (slot<IngredientStock.BaseCount) return IngredientName((Ingredient)slot);
            switch(IngredientStock.For(slot))
            {
                case Bread.Loaf: return "꿀";
                case Bread.Croissant: return "버터";
                case Bread.Cheese: return "치즈";
                case Bread.Melon: return "멜론 크림";
                case Bread.Baguette: return "소금";
                case Bread.Donut: return "초콜릿";
                case Bread.Cake: return "딸기";
                case Bread.Pudding: return "바닐라";
                default: return "견과";
            }
        }

        Sprite SupplyIcon(int slot)
        {
            if (slot<IngredientStock.BaseCount) return supplies[slot].sprite;
            switch(IngredientStock.For(slot))
            {
                case Bread.Loaf: return art.Tool("honey");
                case Bread.Croissant: return art.Tool("butter");
                case Bread.Cheese: return art.Tool("cheese");
                case Bread.Melon: return art.Tool("cream");
                case Bread.Baguette: return art.Tool("sugar");
                case Bread.Donut: return art.Tool("chocolate");
                case Bread.Cake: return art.Tool("strawberry");
                case Bread.Pudding: return art.Tool("vanilla");
                default: return art.Tool("nuts");
            }
        }

        void OpenSupplies()
        {
            supplySlots.Clear();
            for (int i=0;i<IngredientStock.BaseCount;i++) supplySlots.Add(i);
            foreach (var r in BakeryMenu.All)
            {
                int slot=IngredientStock.Special(r.Id);
                if (Store.Known(r.Id) || Store.Trial==r || Store.Inventory(slot)>0 || Store.Discarded(slot)>0)
                    supplySlots.Add(slot);
            }
            supplyOffset=0;
            ShowPage(Page.Supplies);
        }

        string LifeLabel(int slot)
        {
            int n=Store.Inventory(slot);
            if (n==0) return "소진";
            int days=Store.ExpiresIn(slot);
            // Closing has already aged the bins. The next expiry belongs to
            // tomorrow's service, even while the receipt is still on screen.
            bool closed=Store.Hours==ShopHours.Closed;
            if (days==1) return (closed ? "내일까지 " : "오늘까지 ")+Store.UseToday(slot)+"개";
            if (closed) return "내일부터 "+days+"일";
            return days+"일 남음";
        }

        // What the visitors still to come would use of one ingredient, less what is on the shelf, in the ovens and on the board.
        int NeedOfToday(int slot)
        {
            int need=0;
            foreach (var r in BakeryMenu.All)
                if (Store.Known(r.Id))
                    need+=Math.Max(0,Store.Demand(r.Id)-Store.Reserved(r.Id))*IngredientStock.Need(r.Id,slot);
            return need;
        }

        void SuppliesPage()
        {
            bool closed=Store.Hours==ShopHours.Closed;
            Title(closed ? "마감 재고" : "재료 창고, "+Count(Store.PantryValue)+"G어치");
            for(int i=0;i<6 && i+supplyOffset<supplySlots.Count;i++)
            {
                int slot=supplySlots[i+supplyOffset];
                float x=i%2==0 ? -105 : 105, y=55-53*(i/2);
                int lost=closed ? Store.Discarded(slot) : 0, have=Store.Inventory(slot), need=closed ? 0 : NeedOfToday(slot);
                bool urgent=Store.UseToday(slot)>0, low=!closed && have<need;
                var button=Paper(Leaf,"Inspect bin "+slot,urgent || lost>0 || low ? art.honey : art.mint,()=>
                {
                    lot=slot;
                    quantity=1;
                    ShowPage(Page.StockLot);
                },x,y,203,50);
                Art(button.transform,SupplyIcon(slot),-76,1,38,34);
                InkAt(button.transform,SupplyName(slot),16,-13,10,76,21,TextAnchor.MiddleLeft);
                InkAt(button.transform,have+"개",17,66,10,52,22,TextAnchor.MiddleRight).color=have==0 && need>0 ? RoseInk : Ink;
                if (lost>0)
                {
                    InkAt(button.transform,$"폐기 {lost}개, {lost*IngredientStock.Unit(slot)}G 손해",14,20,-11,142,18,TextAnchor.MiddleLeft).color=RoseInk;
                    continue;
                }
                bool idle=!closed && have==0 && need==0;
                InkAt(button.transform,idle ? "오늘은 안 써요" : LifeLabel(slot),14,-5,-11,92,18,TextAnchor.MiddleLeft).color=
                    urgent || have==0 && !idle && !closed ? RoseInk : LeafInk;
                if (!closed && !idle) Meter(button.transform,68,-11,46,9,Part(have,need),low ? BarRose : BarLeaf);
            }
            bool flip=supplySlots.Count>6;
            if (flip)
                Choice("More bins",supplyOffset==0 ? "다음" : "처음",-171,-104,72,()=>
                {
                    supplyOffset=supplyOffset==0 ? 6 : 0;
                    ShowPage(Page.Supplies);
                },art.Tool("pill_pink"),16,50);
            if (closed)
            {
                InkAt(Leaf,$"폐기 {Store.WasteCount}개, 냉장 {Store.Preserved}개",15,105,-104,203,21).color=Store.WasteCount>0 ? RoseInk : Ink;
                return;
            }
            InkAt(Leaf,Store.Expiring>0 ? $"오늘까지 {Store.Expiring}개, 버리면 {Store.DisposalRisk}G 손해" : "막대가 차면 계산대 주문은 충분해요",
                14,flip ? -30 : -70,-104,flip ? 200 : 270,20).color=Store.Expiring>0 ? RoseInk : Ink;
            Choice("Go market","빵으로 사기",143,-104,132,()=>Market(NeedPack()),null,17,50);
        }

        void LotPage()
        {
            int cost=Store.UnitPrice(lot), loss=IngredientStock.Unit(lot);
            bool closed=Store.Hours==ShopHours.Closed, sale=!closed && lot==Store.MarketSlot;
            Title(SupplyName(lot)+", 한 개 "+(closed ? loss : cost)+"G");
            Art(Leaf,SupplyIcon(lot),-146,closed ? 16 : 24,96,88);
            int line=0, have=Store.Inventory(lot), risk=Store.UseToday(lot)*loss, lost=Store.Discarded(lot);
            void Fact(string label,string value,Color tint) => Row(label,value,-77,209,(closed ? 56 : 62)-25*line++,17,tint,14);
            Fact("재고",have+"개",have==0 ? RoseInk : Ink);
            Fact("남은 날",LifeLabel(lot),have==0 || Store.UseToday(lot)>0 ? RoseInk : LeafInk);
            Fact("보관","구입일부터 "+IngredientStock.Life(lot)+"일",LeafInk);
            if (closed)
            {
                InkAt(Leaf,lost>0 ? $"오늘 폐기 {lost}개  ·  {lost*loss}G" : "오늘 폐기 없음",17,66,-24,286,23,TextAnchor.MiddleLeft)
                    .color=lost>0 ? RoseInk : LeafInk;
                Line("내일 영업을 준비할 때 살 수 있어요.",-57,15);
                Choice("Bin back","창고로",0,-101,203,BackPage,art.mint,17,50);
                return;
            }
            if (sale)
                Fact("오늘 시세",Store.MarketDelta>0 ? Store.MarketDelta+"G 비싸요" :
                    Store.MarketLeft==0 ? "할인 물량 끝" : -Store.MarketDelta+"G 싸요, "+Store.MarketLeft+"개까지",Store.MarketDelta>0 ? RoseInk : LeafInk);
            else if (risk>0) Fact("오늘 안 쓰면",risk+"G 손해",RoseInk);
            else Fact("계산대 주문",NeedOfToday(lot)+"개 필요",have<NeedOfToday(lot) ? RoseInk : LeafInk);
            Line(lot==IngredientStock.Milk && Store.Event==LocalEvent.Dairy ?
                $"목장 직송! 마감 때 한 개에 3G 돌려받아요. {Store.MilkOrdered}/10" :
                lot<IngredientStock.BaseCount ? "여러 빵이 함께 쓰는 재료예요." :
                BowlName(BakeryMenu.Get(IngredientStock.For(lot)))+" 한 개에 하나씩 들어가요.",-50,15);
            Choice("Fewer ingredients","-",-181,-101,55,()=>{ quantity--; ShowPage(Page.StockLot); },art.mint,22)
                .interactable=quantity>1;
            InkAt(Leaf,quantity+"개",19,-120,-101,58,27);
            Choice("More ingredients","+",-59,-101,55,()=>{ quantity++; ShowPage(Page.StockLot); },art.mint,22)
                .interactable=Store.CanBuySupply(lot,quantity+1);
            var buy=Choice("Buy ingredient",Store.SupplyCost(lot,quantity)+"G 구입",98,-101,216,()=>
            {
                if (!Store.BuySupply(lot,quantity)) return;
                Post();
                ShowPage(Page.Supplies);
            });
            buy.interactable=Store.CanBuySupply(lot,quantity);
        }

        // The shortfall quote is separate from a mixed basket. A purchase
        // spends only the difference. Cancelling returns to the intact basket.
        void OpenRefill()
        {
            quantity=buyingForMix ? mixing.Count : Math.Max(1,basket[(int)refillBread]);
            ShowPage(Page.Replenish);
        }

        void ReplenishPage()
        {
            var id=refillBread;
            var recipe=BakeryMenu.Get(id);
            Title(BowlName(recipe)+", 부족한 재료만");
            int bill=Store.TopUpCost(id,quantity);
            int last=IngredientStock.Special(id);
            for(int i=0;i<4;i++)
            {
                int slot=i==3 ? last : i;
                int need=quantity*IngredientStock.Need(id,slot);
                int missing=Store.Missing(slot,id,quantity);
                int x=-156+i*104;
                Art(Leaf,SupplyIcon(slot),x,59,49,41);
                InkAt(Leaf,SupplyName(slot),16,x,27,98,21);
                InkAt(Leaf,$"{Store.Inventory(slot)}/{need}개",15,x,6,99,20);
                Meter(Leaf,x,-11,78,10,Part(Store.Inventory(slot),need),missing>0 ? BarRose : BarLeaf);
                InkAt(Leaf,missing>0 ? "+"+missing+"개" : need==0 ? "안 써요" : "충분",16,x,-29,98,22)
                    .color=missing>0 ? RoseInk : LeafInk;
            }
            Line("모자란 만큼만 사요. 있는 재료는 다시 사지 않아요.",-60,15);
            if (!buyingForMix)
            {
                Choice("Other recipe","빵 변경",-164,-103,91,()=>
                {
                    refillBread=marketList[(marketList.IndexOf(refillBread)+1)%marketList.Count];
                    ShowPage(Page.Replenish);
                },art.mint,16);
                Choice("Fewer loaves","-",-84,-103,52,()=>{quantity--; ShowPage(Page.Replenish);},art.mint,22)
                    .interactable=quantity>1;
                Choice("Extra loaf","+",32,-103,52,()=>{quantity++; ShowPage(Page.Replenish);},art.mint,22)
                    .interactable=quantity<BakeryBusiness.MaxPacks;
            }
            InkAt(Leaf,quantity+"개분",16,buyingForMix ? -81 : -26,-103,buyingForMix ? 128 : 62,25);
            var buy=Choice("Top up",bill<=0 ? "재료 충분" : (bill>Store.Cash ? (bill-Store.Cash)+"G 부족" : "구입 "+bill+"G"),138,-103,139,()=>
            {
                if (!Store.Refill(id,quantity)) return;
                bool restore=buyingForMix;
                if (!restore && Store.Known(id) && Store.InBowl==0) Store.SetPlan(id);
                Post();
                buyingForMix=false;
                ShowPage(restore ? Page.Mix : Page.Floor);
            });
            buy.interactable=bill>0 && bill<=Store.Cash;
        }
    }
}
