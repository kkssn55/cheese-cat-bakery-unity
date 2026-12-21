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
            return (n<=2 ? "부족  ·  " : "")+days+"일 남음";
        }

        void SuppliesPage()
        {
            bool closed=Store.Hours==ShopHours.Closed;
            Title(closed ? "마감 재고  ·  폐기 "+Store.WasteCost+"G" : "재료 창고  ·  "+Store.PantryValue+"G");
            for(int i=0;i<6 && i+supplyOffset<supplySlots.Count;i++)
            {
                int slot=supplySlots[i+supplyOffset];
                float x=i%2==0 ? -105 : 105, y=53-55*(i/2);
                bool urgent=Store.UseToday(slot)>0;
                int lost=Store.Discarded(slot);
                var button=Paper(Leaf,"Inspect bin "+slot,urgent || lost>0 ? art.honey : art.mint,()=>
                {
                    lot=slot;
                    quantity=1;
                    ShowPage(Page.StockLot);
                },x,y,203,52);
                Art(button.transform,SupplyIcon(slot),-67,0,40,35);
                InkAt(button.transform,SupplyName(slot)+"   "+Store.Inventory(slot)+"개",16,21,10,136,20);
                string sub=closed && lost>0 ? $"폐기 {lost}개  ·  {lost*IngredientStock.Unit(slot)}G" : LifeLabel(slot);
                InkAt(button.transform,sub,14,21,-10,136,19).color=urgent || lost>0 || Store.Inventory(slot)==0 ? RoseInk : LeafInk;
            }
            bool flip=supplySlots.Count>6;
            if (flip)
                Choice("More bins",supplyOffset==0 ? "다음" : "처음",-162,-111,90,()=>
                {
                    supplyOffset=supplyOffset==0 ? 6 : 0;
                    ShowPage(Page.Supplies);
                },art.mint);
            string note=closed ? $"폐기 {Store.WasteCount}개  ·  냉장 {Store.Preserved}개" :
                Store.Expiring>0 ? $"오늘까지 {Store.Expiring}개  ·  폐기 위험 {Store.DisposalRisk}G" :
                "먼저 산 재료부터 써요. 재료를 눌러 구입해요.";
            InkAt(Leaf,note,15,flip ? 46 : 0,-108,flip ? 300 : 405,26).color=!closed && Store.Expiring>0 ? RoseInk : Ink;
        }

        void LotPage()
        {
            int cost=IngredientStock.Unit(lot);
            Title(SupplyName(lot)+"  ·  개당 "+cost+"G");
            Art(Leaf,SupplyIcon(lot),-131,22,102,90);
            InkAt(Leaf,$"재고 {Store.Inventory(lot)}개  ·  {LifeLabel(lot)}",18,67,58,261,28);
            InkAt(Leaf,$"구입일부터 {IngredientStock.Life(lot)}일 보관",16,67,27,255,26);
            int risk=Store.UseToday(lot)*cost;
            bool closed=Store.Hours==ShopHours.Closed;
            int lost=Store.Discarded(lot);
            string report=closed ? (lost>0 ? $"오늘 폐기 {lost}개  ·  {lost*cost}G" : "오늘 폐기 없음") :
                risk>0 ? $"오늘 안 쓰면 {risk}G 손실" : $"가진 돈 {Gold(Store.Cash)}G";
            InkAt(Leaf,report,16,67,-1,261,23).color=(closed ? lost>0 : risk>0) ? RoseInk : Ink;
            if (closed)
            {
                Line("내일 영업을 준비할 때 주문할 수 있어요.",-47);
                Choice("Bin back","창고로",0,-100,168,BackPage);
                return;
            }
            Line(lot==IngredientStock.Milk && Store.Event==LocalEvent.Dairy ?
                $"목장 직송  ·  마감 때 한 개당 3G 환급 ({Store.MilkOrdered}/10)" :
                lot<IngredientStock.BaseCount ? "여러 종류의 빵이 함께 쓰는 재료예요." :
                BowlName(BakeryMenu.Get(IngredientStock.For(lot)))+" 한 개에 하나씩 들어가요.",-43,16);
            Choice("Fewer ingredients","-",-173,-99,55,()=>{ quantity--; ShowPage(Page.StockLot); },art.mint,22)
                .interactable=quantity>1;
            InkAt(Leaf,quantity+"개",19,-105,-99,71,27);
            Choice("More ingredients","+",-38,-99,55,()=>{ quantity++; ShowPage(Page.StockLot); },art.mint,22)
                .interactable=Store.CanBuySupply(lot,quantity+1);
            var buy=Choice("Buy ingredient",quantity*cost+"G 구입",105,-99,180,()=>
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
            Title(BowlName(recipe)+"  ·  부족한 재료만");
            int bill=Store.TopUpCost(id,quantity);
            int last=IngredientStock.Special(id);
            for(int i=0;i<4;i++)
            {
                int slot=i==3 ? last : i;
                int need=quantity*IngredientStock.Need(id,slot);
                int missing=Store.Missing(slot,id,quantity);
                int x=-156+i*104;
                Art(Leaf,SupplyIcon(slot),x,57,49,41);
                InkAt(Leaf,SupplyName(slot),16,x,22,98,21);
                InkAt(Leaf,$"{Store.Inventory(slot)} / {need}",16,x,-2,99,22);
                InkAt(Leaf,missing>0 ? "+"+missing+"개" : need==0 ? "생략" : "충분",16,x,-25,98,22)
                    .color=missing>0 ? RoseInk : LeafInk;
            }
            Line("보유 / 필요 수량   ·   묶음 대신 아래 금액만 결제해요.",-55,15);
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
