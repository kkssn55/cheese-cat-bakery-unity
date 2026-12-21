using System;

namespace CheeseCat
{
    // A local, pausable worksheet. One mix describes the ratio for a batch. Paid
    // packs are per loaf. Never put draft scoops into a save or consume a pack here.
    public sealed class MixingSheet
    {
        readonly ShopRun run;
        BakeryBusiness Shop => run.Store;
        public Recipe Recipe { get; private set; }
        public Mix Draft { get; private set; }
        public int Count { get; private set; }
        public bool Exact => Draft.Matches(Recipe.Ingredients);
        public bool Supplied => Shop.Supplied(Recipe.Id,Count);
        public int Shortage => Supplied ? 0 : Math.Max(0,Count-Shop.Packs(Recipe.Id));
        public bool FitsCase => Count<=Shop.Space;
        public bool CanBake => Shop.FreeOven>=0;
        public bool Ready => Editable(run) && Exact && Supplied && FitsCase;
        public bool Excess => Difference(Ingredient.Flour)>0 || Difference(Ingredient.Milk)>0 || Difference(Ingredient.Egg)>0;
        public Recipe Alternative
        {
            get
            {
                Recipe match=BakeryMenu.Match(Draft);
                return match!=null && match!=Recipe && Selectable(match) ? match : null;
            }
        }

        // A walk to prepare an unspent batch may be edited even after a quick-start.
        // Never replace an oven pickup, serving run or another counter's interaction.
        public static bool Editable(ShopRun run) => run.Store.Serving && run.Store.HandsFree &&
            (run.Pending==0 || ShopRun.Pantry(run.Current) || run.Current==WorkPlace.Board) &&
            run.OnlyMixStops;

        public static bool WouldExceed(ShopRun run,WorkPlace bin)
        {
            if (!ShopRun.Pantry(bin) || !Editable(run)) return false;
            var which=ShopRun.Type(bin);
            return ShopRun.Measure(run.Plan,which)>=ShopRun.Measure(run.Store.Target.Ingredients,which);
        }

        public MixingSheet(ShopRun owner,WorkPlace extra=WorkPlace.Floor)
        {
            run=owner;
            Recipe=Shop.Target;
            Draft=run.Plan;
            Count=Shop.Portions;
            if (ShopRun.Pantry(extra)) Adjust(ShopRun.Type(extra),1);
        }

        public int Amount(Ingredient item) => ShopRun.Measure(Draft,item);
        public int Need(Ingredient item) => ShopRun.Measure(Recipe.Ingredients,item);
        public int Difference(Ingredient item) => Amount(item)-Need(item);

        public bool Adjust(Ingredient item,int change)
        {
            Mix next=Draft;
            if (!next.Change(item,change)) return false;
            Draft=next;
            return true;
        }

        public void Fit() => Draft=Recipe.Ingredients;
        bool Selectable(Recipe item) => Shop.Known(item.Id) || item==Shop.Trial;

        public bool Choose(Recipe item)
        {
            if (item==null || !Selectable(item)) return false;
            Recipe=item;
            return true;
        }

        public bool Portions(int count)
        {
            if (count<1 || count>Shop.BatchLimit) return false;
            Count=count;
            return true;
        }

        // This is a separately confirmed stock purchase, not a side effect of editing.
        public bool Restock(int[] order) => Editable(run) && Shop.Buy(order,false);

        public bool Apply()
        {
            if (!Ready || !Selectable(Recipe)) return false;
            // Everything below is bounded by the recipe (at most 10 scoops plus
            // board and oven). Preserve held ingredients that are still needed.
            run.Cancel();
            if (Shop.Known(Recipe.Id)) Shop.Mark(Recipe.Id);
            Shop.SetPortions(Count);
            for (var item=Ingredient.Flour; item<=Ingredient.Egg; item++)
                while (ShopRun.Measure(Shop.Bowl,item)>Need(item)) Shop.ReturnOne(item);
            // Use the normal route, animations and payment at the board. If the
            // ovens are full, picking up the remaining ingredients is still useful.
            if (CanBake) return run.PrepareBatch();
            if (Shop.Bowl.Matches(Draft)) { run.Suggest(); return true; }
            return run.Gather();
        }
    }
}
