using System;

namespace CheeseCat
{
    // A kit is a purchase shortcut, not a second inventory. All recipes draw
    // scoops from three shared bins + one recipe-specific ingredient. Bin 0
    // is always used first and is the only bin which can expire tonight.
    public static class IngredientStock
    {
        public const int Flour=0, Milk=1, Egg=2, BaseCount=3, Shelf=5;
        public const int Count=BaseCount+BakeryMenu.Slots-1;
        public static int Special(Bread id) => (int)id+BaseCount-1;
        public static Bread For(int slot) => slot<BaseCount ? Bread.None : (Bread)(slot-BaseCount+1);
        public static int Life(int slot)
        {
            if (slot==Flour) return 5;
            if (slot==Milk) return 2;
            if (slot==Egg) return 3;
            switch(For(slot))
            {
                case Bread.Cheese: case Bread.Cake: case Bread.Pudding: return 2;
                case Bread.Melon: case Bread.Croissant: return 3;
                default: return 5;
            }
        }
        public static int Unit(int slot)
        {
            if (slot==Flour) return 8;
            if (slot==Milk) return 9;
            if (slot==Egg) return 10;
            var id=For(slot);
            var m=BakeryMenu.Get(id).Ingredients;
            return BakeryMenu.Cost(id)-8*m.flour-9*m.milk-10*m.egg;
        }

        public static int Need(Bread id,int slot) => slot<BaseCount ?
            ShopRun.Measure(BakeryMenu.Get(id).Ingredients,(Ingredient)slot) : (Special(id)==slot ? 1 : 0);

        public static int Capacity(int slot) => slot<BaseCount ? BakeryBusiness.MaxPacks*BakeUnits(slot) : BakeryBusiness.MaxPacks;
        static int BakeUnits(int slot)
        {
            int count=0;
            foreach(var r in BakeryMenu.All) count+=Need(r.Id,slot);
            return count;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public int Inventory(int slot)
        {
            if ((uint)slot>=IngredientStock.Count) return 0;
            if (slot>=IngredientStock.BaseCount) return book.packs[(int)IngredientStock.For(slot)];
            int count=0;
            for(int i=0;i<IngredientStock.Shelf;i++) count+=Ledger.bins[slot*IngredientStock.Shelf+i];
            return count;
        }

        // Number of pieces of this bread possible with the shared ingredients.
        int AvailablePieces(Bread id,Bread reserved=Bread.None,int quantity=0)
        {
            if (id==Bread.None || (uint)id>=BakeryMenu.Slots) return 0;
            int count=book.packs[(int)id]-(reserved==id ? quantity : 0);
            if (count<=0) return 0;
            for(int slot=0;slot<IngredientStock.BaseCount;slot++)
            {
                int need=IngredientStock.Need(id,slot);
                if (need==0) continue;
                int left=Inventory(slot)-(reserved==Bread.None ? 0 : IngredientStock.Need(reserved,slot)*quantity);
                count=Math.Min(count,left/need);
            }
            return Math.Max(0,count);
        }

        // A running estimate in menu order. Do not count one last bottle of
        // milk in several offers at once.
        int BasketYield()
        {
            int flour=Inventory(IngredientStock.Flour), milk=Inventory(IngredientStock.Milk), egg=Inventory(IngredientStock.Egg);
            int count=0;
            for(int i=0;i<BakeryMenu.All.Count;i++)
            {
                var r=BakeryMenu.All[i];
                int n=book.packs[(int)r.Id];
                if (n==0) continue;
                var m=r.Ingredients;
                if (m.flour>0) n=Math.Min(n,flour/m.flour);
                if (m.milk>0) n=Math.Min(n,milk/m.milk);
                if (m.egg>0) n=Math.Min(n,egg/m.egg);
                count+=n;
                flour-=m.flour*n;
                milk-=m.milk*n;
                egg-=m.egg*n;
            }
            return count;
        }

        public int ExpiresIn(int slot)
        {
            if ((uint)slot<IngredientStock.Count)
                for(int d=0;d<IngredientStock.Shelf;d++)
                    if (Ledger.bins[slot*IngredientStock.Shelf+d]>0) return d+1;
            return 0;
        }
        public int UseToday(int slot) => Ledger.bins[slot*IngredientStock.Shelf];
        public int Expiring => TotalRisk(false);
        public int DisposalRisk => TotalRisk(true);
        // Kept for tomorrow, but only for tomorrow.
        public int ExpiringNext
        {
            get
            {
                // Closing has already moved every bin a day on.
                int sum=0, age=Hours==ShopHours.Closed ? 0 : 1;
                for(int i=0;i<IngredientStock.Count;i++) sum+=Ledger.bins[i*IngredientStock.Shelf+age];
                return sum;
            }
        }
        public int Discarded(int slot) => Ledger.discarded[slot];
        public int WasteCount => SumSlots(Ledger.discarded,false);
        public int WasteCost => SumSlots(Ledger.discarded,true);
        public int Preserved => Ledger.chilled;
        int TotalRisk(bool cost)
        {
            int sum=0;
            for(int i=0;i<IngredientStock.Count;i++)
                if (UseToday(i)>0) sum+=UseToday(i)*(cost ? IngredientStock.Unit(i) : 1);
            return sum;
        }
        static int SumSlots(int[] counts,bool cost)
        {
            int sum=0;
            for(int i=0;i<counts.Length;i++)
                if (counts[i]!=0) sum+=counts[i]*(cost ? IngredientStock.Unit(i) : 1);
            return sum;
        }

        public int Missing(int slot,Bread id,int pieces)
        {
            if (BakeryMenu.Get(id)==null || pieces<1 || (uint)slot>=IngredientStock.Count) return 0;
            return Math.Max(0,IngredientStock.Need(id,slot)*Math.Min(pieces,MaxPacks)-Inventory(slot));
        }
        public int TopUpCost(Bread id,int quantity)
        {
            if (!CanOrder(id) || quantity<=0 || quantity>MaxPacks) return -1;
            int bill=0;
            for(int i=0;i<IngredientStock.Count;i++) bill+=SupplyCost(i,Missing(i,id,quantity));
            return bill;
        }
        public bool Refill(Bread id,int quantity)
        {
            int bill=TopUpCost(id,quantity);
            if (bill<=0 || bill>Cash) return false;
            for(int i=0;i<IngredientStock.Count;i++)
            {
                int missing=Missing(i,id,quantity);
                if (missing==0) continue;
                book.ordered+=IngredientStock.Unit(i)*missing;
                Deposit(i,missing);
            }
            book.cash-=bill;
            return true;
        }

        public bool CanBuySupply(int slot,int count)
        {
            if (Hours==ShopHours.Closed || (uint)slot>=IngredientStock.Count || count<=0 ||
                slot>=IngredientStock.BaseCount && !CanOrder(IngredientStock.For(slot))) return false;
            return count<=IngredientStock.Capacity(slot)-Inventory(slot) && SupplyCost(slot,count)<=Cash;
        }
        public bool BuySupply(int slot,int count)
        {
            if (!CanBuySupply(slot,count)) return false;
            book.cash-=SupplyCost(slot,count);
            book.ordered+=IngredientStock.Unit(slot)*count;
            Deposit(slot,count);
            // A hand-bought ingredient may have completed a different
            // recipe. Do not prompt for another purchase on a full pantry.
            if (HandsFree && InBowl==0 && Trial==null && !Supplied(Pinned.Id,Portions))
            {
                Recipe ready=Packs(Pinned.Id)>0 ? Pinned : NextBake();
                if (ready==null)
                    foreach(var r in BakeryMenu.All)
                        if (Known(r.Id) && Packs(r.Id)>0) { ready=r; break; }
                if (ready!=null) SetPlan(ready.Id);
            }
            return true;
        }
        void Deposit(int slot,int count,bool purchased=true)
        {
            if (purchased && slot==MarketSlot) Ledger.marketUnits+=MarketShare(count);
            if (purchased && slot==IngredientStock.Milk && Event==LocalEvent.Dairy)
                Ledger.localMilk=Math.Min(MilkLimit,MilkOrdered+count);
            if (slot>=IngredientStock.BaseCount) book.packs[(int)IngredientStock.For(slot)]+=count;
            Ledger.bins[slot*IngredientStock.Shelf+IngredientStock.Life(slot)-1]+=count;
        }

        void DepositKit(Bread id,int n,bool purchased=true)
        {
            if (n==0) return;
            for(int i=0;i<IngredientStock.BaseCount;i++)
                Deposit(i,IngredientStock.Need(id,i)*n,purchased);
            Deposit(IngredientStock.Special(id),n);
        }
        bool FitsStorage(int[] basket)
        {
            for(int slot=0;slot<IngredientStock.BaseCount;slot++)
            {
                int n=Inventory(slot);
                for(int i=1;i<basket.Length;i++)
                    if (basket[i]>0) n+=IngredientStock.Need((Bread)i,slot)*basket[i];
                if (n>IngredientStock.Capacity(slot)) return false;
            }
            return true;
        }
        void Consume(Bread id,int n)
        {
            for(int slot=0;slot<IngredientStock.Count;slot++)
            {
                int left=IngredientStock.Need(id,slot)*n;
                for(int d=0;d<IngredientStock.Shelf && left>0;d++)
                {
                    int index=slot*IngredientStock.Shelf+d;
                    int units=Math.Min(left,Ledger.bins[index]);
                    Ledger.bins[index]-=units;
                    left-=units;
                }
            }
            book.packs[(int)id]-=n;
        }

        void AgeStock(int protection)
        {
            // A stockkeeper refrigerates the most valuable expiring items first.
            while (protection>0)
            {
                int slot=-1;
                for(int i=0;i<IngredientStock.Count;i++)
                    if (UseToday(i)>0 && (slot<0 || IngredientStock.Unit(i)>IngredientStock.Unit(slot))) slot=i;
                if (slot<0) break;
                int saved=Math.Min(protection,UseToday(slot));
                Ledger.bins[slot*IngredientStock.Shelf]-=saved;
                Ledger.bins[slot*IngredientStock.Shelf+1]+=saved;
                Ledger.chilled+=saved;
                protection-=saved;
            }
            for(int i=0;i<IngredientStock.Count;i++)
            {
                Ledger.discarded[i]=UseToday(i);
                if (i>=IngredientStock.BaseCount) book.packs[(int)IngredientStock.For(i)]-=UseToday(i);
                int begin=i*IngredientStock.Shelf;
                for(int d=0;d<IngredientStock.Shelf-1;d++)
                    Ledger.bins[begin+d]=Ledger.bins[begin+d+1];
                Ledger.bins[begin+IngredientStock.Shelf-1]=0;
            }
        }

        bool StockChecks()
        {
            if (book.packs[0]!=0 || (uint)Preserved>12 || Hours!=ShopHours.Closed && Preserved!=0) return false;
            for(int i=0;i<IngredientStock.Count;i++)
            {
                int cap=IngredientStock.Capacity(i);
                if ((uint)Discarded(i)>cap || Hours!=ShopHours.Closed && Discarded(i)>0) return false;
                int n=0;
                for(int d=0;d<IngredientStock.Shelf;d++)
                {
                    int v=Ledger.bins[i*IngredientStock.Shelf+d];
                    if ((uint)v>cap || v>0 && d>=IngredientStock.Life(i)) return false;
                    n+=v;
                }
                if (n>cap || i>=IngredientStock.BaseCount && n!=Inventory(i)) return false;
            }
            return true;
        }
    }
}
