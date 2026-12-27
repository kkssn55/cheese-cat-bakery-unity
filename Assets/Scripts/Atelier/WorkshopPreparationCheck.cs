#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
using System.Collections.Generic;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        int prepInk;

        IEnumerable<string> InspectPreparation()
        {
            var s=new BakeryBusiness();
            s.StartService();
            owner=new ShopRun(s);
            hud.InspectBusiness(owner);
            TickBakery(0);
            yield return null;
            ShopClick("Recipes");
            foreach (var v in Shot("prep-book")) yield return v;
            ShopClick("Recipe mode");
            yield return null;
            ShopClick("Recipe Croissant");
            Need(hud.Blocked && owner.Pending==0 && s.Pinned.Id==Bread.Cheese,"Browsing dispatched Cheese");
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Recipe mode");
            yield return null;
            ShopClick("Recipe Croissant");
            Need(!hud.Blocked && owner.Pending==3 && s.Materials==0 && s.InBowl==0,"Wrong pickup plan");
            TickBakery(.05f);
            foreach (var v in Shot("prep-pickup")) yield return v;
            ShopClick("Recipes");
            yield return null;
            ShopClick("Recipe Cheese");
            Need(hud.Blocked && owner.Pending==3 && s.Pinned.Id==Bread.Croissant,"Changed order before confirmation");
            foreach (var v in Shot("prep-choice")) yield return v;
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            Need(!hud.Blocked && owner.Pending==3 && owner.Cook.Active,"Cancel lost an active pickup");
            foreach (var v in ShopWait(330,()=>s.InBowl==3)) yield return v;
            Need(s.MixResult.Id==Bread.Croissant && !owner.Choices().Multiple,"Asked for a selected recipe twice");
            RoundTrip();
            foreach (var v in ReachTill()) yield return v;
            yield return null;
            ShopClick("Order");
            yield return null;
            ShopClick("Make order");
            yield return null;
            ShopClick("Choose Cheese");
            Need(!hud.Blocked && s.InBowl==2 && s.Materials==0 && s.MixResult.Id==Bread.Cheese,"Guest recipe");
            foreach (var v in ShopWait(80)) yield return v;
            foreach (var v in Shot("prep-ready")) yield return v;
            ShopClick("Bin Flour");
            foreach (var v in ShopWait(220,()=>s.InBowl==3)) yield return v;
            yield return null;
            ShopClick("Shop door");
            Need(hud.Blocked && s.Materials==0,"An extra scoop did not offer a choice");
            foreach (var v in Shot("prep-board")) yield return v;
            ShopClick("Choose Croissant");
            Need(owner.Current==WorkPlace.Board && s.Materials==0,"Charged before reaching the board");
            foreach (var v in ShopWait(200,()=>s.Step==BakeStep.Kneading)) yield return v;
            Need(s.Batch.Id==Bread.Croissant && s.Materials==7*s.Count,"Wrong bread or double charge");
            RoundTrip();
            yield return null;
            ShopClick("Recipes");
            yield return null;
            ShopClick("Recipe Cheese");
            Need(owner.NextRecipe==Bread.Cheese && owner.Pending==0 && s.Batch.Id==Bread.Croissant,
                "A reservation displaced a paid batch");
            yield return null;
            ShopClick("Batch");
            foreach (var v in Shot("prep-reserved")) yield return v;
            ShopClick("Cancel reservation");
            Need(owner.NextRecipe==Bread.None && s.Materials==7*s.Count,"Reservation did not cancel");

            // With the first extension, two discoveries and all lessons the sheet
            // must fit all nine choices, even on the narrowest safe area.
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.floor=1;
            book.cash=book.opening=1000;
            foreach (var recipe in Recipe.All)
            {
                if (recipe.Hidden) book.known|=1<<(int)recipe.Id;
                else if (recipe.Id>=Bread.Melon) book.unlocked|=1<<(int)recipe.Id;
            }
            Need(BakeryBusiness.TryRestore(book,out s),"Bad preparation fixture");
            owner=new ShopRun(s);
            hud.InspectBusiness(owner);
            TickBakery(0);
            yield return null;
            ShopClick("Recipes");
            foreach (var v in Shot("prep-expanded")) yield return v;
            ShopClick("Recipe Cake");
            Need(owner.Pending==10,"Cake ratio");
            yield return null;
            ShopClick("Recipes");
            yield return null;
            ShopClick("Recipe Cheese");
            foreach (var v in Shot("prep-all")) yield return v;
            ShopClick("Choose Loaf");
            Need(owner.Pending==1 && owner.Current==WorkPlace.Flour && s.Materials==0,"Duplicate loaf pickup");
            foreach (var v in ShopWait(220,()=>s.InBowl==1)) yield return v;
            Need(s.MixResult.Id==Bread.Loaf && s.Cash==1000,"Expansion recipe");
            RoundTrip();
            Debug.Log($"Bakery store {Screen.width} preparation shots={prepInk} pending=10 choices=9");
        }
    }
}
#endif
