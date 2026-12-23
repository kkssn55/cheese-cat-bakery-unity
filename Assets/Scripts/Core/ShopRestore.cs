using System;

namespace CheeseCat
{
    public sealed partial class BakeryBusiness
    {
        static bool LedgerShape(ShopBook b,int slots) =>
            b.stock?.Length==slots && b.price?.Length==slots && b.made?.Length==slots &&
            b.sold?.Length==slots && b.takings?.Length==slots;

        // Preserve a 1.x shop in place, including the cost of an unfinished tray
        // and the actual prices already received. No opening gift on upgrades.
        static ShopBook Migrate(ShopBook old)
        {
            const int legacySlots=9;
            if (!LedgerShape(old,legacySlots) || old.known>=512 || old.featured==Bread.Loaf ||
                old.pinned==Bread.Loaf || old.lastSale==Bread.Loaf || old.hint==Bread.Loaf) return null;
            int guests=(old.day==1 ? 5 : 7)+old.regulars;
            if (old.completed>guests || old.hours==ShopHours.Closed && old.completed!=guests ||
                old.completed==guests && old.visitTime>0 || old.step==BakeStep.Empty &&
                (old.count!=0 || old.batch!=Bread.None || old.remaining!=0 || old.batchTime!=0)) return null;
            var b=new ShopBook
            {
                version=3, day=old.day, cash=old.cash, opening=old.opening, equipment=old.equipment,
                unlocked=old.unlocked, known=old.known, regulars=old.regulars, materials=old.materials,
                ordered=old.materials, sales=old.sales, purchases=old.purchases, completed=old.completed,
                missed=old.missed, substituted=old.substituted, priceLosses=old.priceLosses,
                hours=old.hours, step=old.step, bowl=old.bowl, featured=old.featured, pinned=old.pinned,
                batch=old.batch, lastSale=old.lastSale, hint=old.hint, portions=old.portions,
                count=old.count, remaining=old.remaining, visitTime=old.visitTime, lastPrice=old.lastPrice
            };
            Array.Copy(old.stock,b.stock,legacySlots);
            Array.Copy(old.price,b.price,legacySlots);
            Array.Copy(old.made,b.made,legacySlots);
            Array.Copy(old.sold,b.sold,legacySlots);
            Array.Copy(old.takings,b.takings,legacySlots);
            if (old.step!=BakeStep.Empty)
            {
                var recipe=Recipe.Get(old.batch);
                if (recipe==null || (uint)(old.count-1)>=5) return null;
                int seconds=(old.equipment&4)==0 ? recipe.Seconds : (recipe.Seconds*3+3)/4;
                bool inOven=old.step==BakeStep.InOven || old.step==BakeStep.Ready;
                if (old.batchTime!=(inOven || old.step==BakeStep.OnTray ? seconds*1000 : 0)) return null;
                if (inOven)
                {
                    if (old.remaining<0 || old.remaining>old.batchTime || (old.remaining==0)!=(old.step==BakeStep.Ready))
                        return null;
                    int ms=BakeryMenu.Get(old.batch).Seconds*1000;
                    b.ovens[0]=new OvenLoad { bread=old.batch, count=old.count, duration=ms,
                        left=Math.Min(ms,old.remaining) };
                    b.batch=Bread.None;
                    b.remaining=b.count=0;
                    b.step=BakeStep.Empty;
                }
            }
            for(int i=1;i<legacySlots;i++)
            {
                if ((uint)old.stock[i]>10 || (uint)old.sold[i]>guests ||
                    old.made[i]!=old.stock[i]+old.sold[i]) return null;
                var id=(Bread)i;
                var m=Recipe.Get(id).Ingredients;
                int cost=2*m.flour+3*m.milk+4*m.egg;
                if (old.day>1) cost-=ShopRun.Measure(m,(Ingredient)((old.day-2)%3));
                int n=old.made[i]+(id==old.batch ? old.count : 0);
                int free=old.assisted && id==Bread.Cheese ? 1 : 0;
                if (free>n) return null;
                b.carriedCost[i]=n*BakeryMenu.Cost(id)-(n-free)*cost;
                b.carriedRevenue[i]=b.takings[i];
                b.carriedSales[i]=b.sold[i];
            }
            if (old.hours==ShopHours.Closed)
            {
                if (old.step!=BakeStep.Empty || Sum(b.stock)>(new BakeryBusiness(b)).Capacity) return null;
                b.elapsed=ServiceMs;
                b.snacks=Sum(b.stock);
                Array.Clear(b.stock,0,b.stock.Length);
            }
            return b;
        }

        public static bool TryRestore(ShopBook record, out BakeryBusiness restored)
        {
            restored=null;
            if (record==null || record.day<1 || record.day>10000000 ||
                (uint)record.regulars>4 || (uint)record.equipment>7 ||
                (record.unlocked & ~(Bit(Bread.Melon)|Bit(Bread.Baguette)|Bit(Bread.Donut)|Bit(Bread.Cake)))!=0 ||
                (record.known & ~1022)!=0 || !record.bowl.Valid ||
                (uint)record.hours>(uint)ShopHours.Closed || (uint)record.step>(uint)BakeStep.OnTray)
                return false;
            if (record.version==1) record=Migrate(record);
            if (record==null || (uint)(record.version-2)>ShopBook.Version-2 ||
                !LedgerShape(record,BakeryMenu.Slots) ||
                record.ovens?.Length!=2 || record.golden?.Length!=BakeryMenu.Slots ||
                record.soldGolden?.Length!=BakeryMenu.Slots || record.packs?.Length!=BakeryMenu.Slots ||
                record.carriedCost?.Length!=BakeryMenu.Slots || record.carriedRevenue?.Length!=BakeryMenu.Slots ||
                record.carriedSales?.Length!=BakeryMenu.Slots || record.batchTime!=0) return false;
            if (record.version==2 && (!record.window.Empty || !record.garden.Empty || !record.corner.Empty ||
                record.tableTrip!=0 || record.collected || record.addSnack)) return false;
            if (record.version>=4 && record.ledger?.HasShape()!=true ||
                record.version>=5 && record.ledger.trail?.Length!=TrailDays) return false;
            var copy=record.Copy();
            var s=new BakeryBusiness(copy);
            if (copy.version<4 && !s.ImportOwnerBook()) return false;
            if (copy.version<5)
            {
                // The older records knew the first four career awards only.
                if ((copy.ledger.goals.career & ~15)!=0) return false;
                s.StartSeasonBook();
            }
            copy.version=ShopBook.Version;
            if (!s.StockChecks() || !s.ValidAway() || !s.ValidFurniture() || !s.Balanced() || !s.ValidRatings() || !s.ValidTeam() ||
                !s.ValidGoals() || !s.ValidLine() || !s.ValidPatrons() || !s.ValidSeason()) return false;
            restored=s;
            return true;
        }

        bool Balanced()
        {
            if (!Known(book.featured) || !Known(book.pinned)) return false;
            if ((uint)FloorLevel>2 || (uint)Staff>FloorLevel || (uint)Branches>Staff ||
                !ValidTables() || (uint)ClerkSales>Served || (Staff==0 && ClerkSales!=0) ||
                (uint)AssistantBatches>Guests+PartyExtra+Capacity+Shipped+TableGuests+AwaySold || Staff==0 && AssistantBatches!=0) return false;
            for (int branch=0;branch<2;branch++)
            {
                int n=Dispatches(branch);
                if ((uint)n>BranchLimit(branch) || branch>=Branches && n>0 || n>Sold(BranchBread(branch)) ||
                    BranchSales(branch)<n*BranchPrice(branch) || BranchSales(branch)>n*GoldenPrice(BranchPrice(branch)))
                    return false;
            }
            if ((uint)HelperReturn>ReturnMs || HelperReturn>0 && (Runner<0 || Hours!=ShopHours.Open ||
                AssistantBatches==0 || !Delivery.Empty)) return false;
            if (Delivery.Empty ? Delivery.count!=0 || Delivery.left!=0 || Delivery.duration!=0 :
                Runner<0 || Hours!=ShopHours.Open || Delivery.age!=0 || !Known(Delivery.bread) || Delivery.count<1 || Delivery.count>BatchLimit ||
                (Delivery.duration!=CarryMs && Delivery.duration!=CarryMs+400 && Delivery.duration!=CarryMs+800) ||
                Delivery.left<=0 || Delivery.left>Delivery.duration) return false;
            if (book.hint!=Bread.None && (Hours==ShopHours.Closed || !Undiscovered(book.hint))) return false;
            if (Portions<1 || Portions>BatchLimit ||
                (uint)Cash>MaxCash || (uint)Opening>MaxCash || (uint)Elapsed>ServiceMs ||
                (Hours==ShopHours.Closed)!=(TimeLeft==0) || Hours==ShopHours.Preparing && Elapsed!=0 ||
                book.expanded && (Hours!=ShopHours.Closed || Purchases<UpgradePrice(FitOut.Showcase)) ||
                book.widened && (!book.expanded || FloorLevel==0) ||
                Materials<0 || Sales<0 || Ordered<0 || Purchases<0 || book.openingPantry<0 ||
                (long)Opening+Sales+Refunded+Collected-Ordered-Purchases-Ledger.wages-MarketGap-RepairPaid-RentPaid!=Cash || (uint)Completed>Guests ||
                (uint)Missed>Completed || (uint)PriceLosses>Missed || (uint)Substituted>Served ||
                VisitTime< -Exit || VisitTime>VisitMs || Completed==Guests && VisitTime>0 ||
                Completed==0 && VisitTime<0 || Hours!=ShopHours.Open && VisitTime!=0 ||
                Hours==ShopHours.Preparing && Completed!=0 || LastSale==Bread.None &&
                (LastPrice!=0 || LastGolden) || LastSale!=Bread.None &&
                (!Known(LastSale) || LastPrice<1 || LastPrice>GoldenPrice(Quote(LastSale,1))*(PartyExtra>0 && VisitBefore(Completed)==PartySlot ? PartySize : 1) || Sold(LastSale)==0 ||
                 LastGolden && book.soldGolden[(int)LastSale]==0))
                return false;
            if (book.step==BakeStep.Ready || book.step==BakeStep.InOven ||
                book.trayGolden && book.step!=BakeStep.OnTray ||
                (book.step==BakeStep.Empty ? book.batch!=Bread.None || book.count!=0 :
                 !Known(book.batch) || book.count<1 || book.count>BatchLimit) ||
                (book.step==BakeStep.Kneading ? book.remaining<1 || book.remaining>KneadTime : book.remaining!=0))
                return false;
            for(int i=0;i<2;i++)
            {
                var load=Oven(i);
                int standard=load.Empty || !Known(load.bread) ? 0 : BakeryMenu.Get(load.bread).Seconds*1000;
                if (load.Empty)
                {
                    if (load.count!=0 || load.left!=0 || load.age!=0 || load.duration!=0) return false;
                    continue;
                }
                if (i>=OvenCount || !Known(load.bread) || load.count<1 || load.count>BatchLimit ||
                    load.duration!=standard && !(AccidentDay && load.duration==SlowBake(standard)) || (uint)load.left>load.duration ||
                    (uint)load.age>Elapsed || load.age!=0 && load.left>0) return false;
            }
            if (Hours==ShopHours.Closed && (InProgress!=0 || InBowl!=0) ||
                (book.step==BakeStep.Dough || book.step==BakeStep.Kneading) && FreeOven<0) return false;

            int revenue=0,costs=0,bonuses=0;
            for(int i=0;i<BakeryMenu.Slots;i++)
            {
                var id=(Bread)i;
                if ((uint)Stock(id)>Capacity || (uint)Sold(id)>Guests+PartyExtra+Shipped+TableGuests+AwaySold ||
                    (uint)Made(id)>Guests+PartyExtra+Shipped+TableGuests+AwaySold+Capacity ||
                    (uint)GoldenStock(id)>Stock(id) || (uint)book.soldGolden[i]>Sold(id) ||
                    (uint)book.packs[i]>MaxPacks || PriceLevel(id)<-1 || PriceLevel(id)>1 ||
                    (Hours==ShopHours.Closed ? Stock(id)!=0 || Made(id)<Sold(id) : Made(id)!=Stock(id)+Sold(id)) ||
                    Made(id)!=0 && !Known(id) || book.packs[i]!=0 && !Available(id)) return false;
                if (i==0)
                {
                    if (PriceLevel(id)!=0 || Revenue(id)!=0 || book.carriedRevenue[i]!=0 ||
                        book.carriedCost[i]!=0 || book.carriedSales[i]!=0) return false;
                    continue;
                }
                if (!SalesCoverOrders(id)) return false;
                int carried=book.carriedSales[i], previous=book.carriedRevenue[i];
                int legacy=Recipe.Get(id)?.Price ?? 0;
                int plain=Sold(id)-carried-book.soldGolden[i];
                if ((uint)carried>Sold(id) || plain<0 || carried>0 && legacy==0 ||
                    previous<carried*((legacy*80+50)/100) || previous>carried*((legacy*120+50)/100) ||
                    book.carriedCost[i]<0 || book.carriedCost[i]>(Made(id)+Reserved(id)-Stock(id))*BakeryMenu.Cost(id))
                    return false;
                int Bound(int tier) => previous+plain*Quote(id,tier)+book.soldGolden[i]*GoldenPrice(Quote(id,tier));
                if (Revenue(id)<Bound(-1) || Revenue(id)>Bound(1) || Spent(id)<0) return false;
                costs+=Spent(id);
                revenue+=Revenue(id);
                bonuses+=book.soldGolden[i];
            }
            return Space>=0 && Served+PartyExtra+Shipped+TableGuests+AwaySold==UnitsSold && revenue+ServiceTips==Sales && costs==Materials &&
                (long)book.openingPantry+Ordered==(long)PantryValue+Materials+WasteCost && Snacks>=TodaySnacks &&
                GoldenSales==bonuses && (uint)Premium<=Sales && (Premium==0)==(GoldenSales==0);
        }
    }
}
