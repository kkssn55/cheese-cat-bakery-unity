#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        int growthInk;

        // Run through actual pointer targets in the exported player. No development
        // buttons, fabricated return amounts, wall-clock changes or user prefs.
        IEnumerable<string> InspectGrowth()
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.day=12;
            book.cash=book.opening=2000;
            book.equipment=7;
            book.floor=book.staff=book.branches=1;
            Need(BakeryBusiness.TryRestore(book,out var s),"Bad expansion fixture");
            owner=new ShopRun(s);
            hud.InspectBusiness(owner);
            TickBakery(0);
            yield return null;

            foreach (var item in new[] {FitOut.Floor,FitOut.Staff,FitOut.Branch})
            {
                ShopClick("Ledger");
                yield return null;
                ShopClick("Growth");
                if (item==FitOut.Floor)
                    foreach (var v in Shot("growth-plan")) yield return v;
                else yield return null;
                int cash=s.Cash, cost=s.ExpansionPrice(item), guests=s.Guests;
                ShopClick("Grow "+item);
                if (item==FitOut.Staff)
                    foreach (var v in Shot("growth-confirm")) yield return v;
                else yield return null;
                ShopClick("Confirm growth");
                Need(s.Expanded && s.Cash==cash-cost && s.Guests==guests && s.Level(item)==2,"Failed to expand "+item);
                RoundTrip();
                yield return null;
                if (item==FitOut.Branch) break;
                ShopClick("Close page");
                int dayBefore=s.Day;
                for(int t=0;t<600 && dayBefore==s.Day;t++) s.Advance(1000);
                Need(s.Day==dayBefore+1 && !s.Expanded,"No rollover after "+item);
                TickBakery(0);
                yield return null;
            }
            Need(bakery.AddedWidth==2*ShopFloor.WingWidth && owner.Cook.WestWall<ShopFloor.Left,
                "Expansion did not widen the shop");
            ShopClick("Team");
            foreach (var v in Shot("growth-team")) yield return v;
            ShopClick("Worker 1");
            yield return null;
            ShopClick("Duty Pantry");
            Need(s.Role(1)==Duty.Pantry,"Could not assign pantry");
            foreach (var v in Shot("growth-duty")) yield return v;
            ShopClick("Duty Serving");
            yield return null;
            ShopClick("Roster");
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            Need(!hud.Blocked && s.Runner==1,"No runner after reassignment");

            Need(s.SetPortions(3) && s.Add(Ingredient.Flour) && s.Knead(),"Could not prepare loaves");
            s.Advance(s.Remaining);
            Need(s.UseOven(),"Could not bake loaves");
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow+900);
            Need(!s.Delivery.Empty && s.Reserved(Bread.Loaf)==3 && s.Stock(Bread.Loaf)==0,"Tray duplication");
            TickBakery(0);
            RoundTrip();
            foreach (var v in Shot("growth-delivery")) yield return v;
            s.Advance(s.Delivery.left);
            TickBakery(0);
            Need(s.Stock(Bread.Loaf)==3 && s.AssistantBatches==1,"Delivery missed shelf");
            foreach (var v in Shot("growth-floor")) yield return v;
            ShopClick("Day");
            yield return null;
            ShopClick("Growth");
            yield return null;
            ShopClick("Dispatch");
            yield return null;
            ShopClick("Ship 0");
            Need(s.Stock(Bread.Loaf)==2 && s.Dispatches(0)==1 && s.Served==0,"Bad station shipment");
            yield return null;
            ShopClick("Auto ship 0");
            yield return null;
            ShopClick("Auto ship 1");
            yield return null;
            ShopClick("Loaf goal");
            yield return null;
            ShopClick("Goal");
            yield return null;
            ShopClick("Goal");
            Need(s.Goal(Bread.Loaf)==2 && s.AutoShip(0) && s.AutoShip(1),"Lost branch policy");
            foreach (var v in Shot("growth-loaf")) yield return v;
            ShopClick("Close page");
            foreach (var v in Shot("growth-dispatch")) yield return v;
            ShopClick("Street");
            foreach (var v in Shot("growth-street")) yield return v;
            ShopClick("Head office");
            yield return null;
            ShopClick("Ledger");
            yield return null;
            ShopClick("Automation");
            yield return null;
            ShopClick("Close page");
            RoundTrip();
            int before=s.Cash;
            ReopenShop(3600);
            var receipt=owner.Store.ReturnSlip;
            Need(receipt.wages>0 && receipt.shipped>0 && owner.Store.Cash==before+receipt.Net,
                "Missing branch payroll or wrong return total");
            foreach (var v in Shot("growth-return")) yield return v;
            ShopClick("Continue service");
            yield return null;

            string path=Environment.GetEnvironmentVariable("BAKERY_BOOKS") ?? "Tools/CoreTests/Fixtures";
            ShopRun Load(string name) => ReadShop(File.ReadAllText(Path.Combine(path,name+".json")),out _);
            owner=Load("V1Posted");
            Need(owner!=null && !owner.ResumeShop(2200001800L) && owner.Store.Cash==61,"V1 return replayed");
            RoundTrip();
            owner=Load("V5Posted");
            Need(owner!=null && !owner.ResumeShop(2200086400L) && owner.Store.Cash==5145,"V5 consignment replayed");
            hud.InspectBusiness(owner);
            TickBakery(0);
            foreach (var v in Shot("growth-transfer")) yield return v;
            ShopClick("Transfer claim");
            yield return null;
            ShopClick("Transfer done");
            RoundTrip();
            owner=ReadShop(Serialize(owner),out _);
            Need(owner!=null && !owner.Store.ClaimTransfer() && !owner.ResumeShop(2200086400L) &&
                owner.Store.Cash==5225 && !owner.Store.Transfer.notice,"V5 reward duplicated");
            Debug.Log($"Bakery store {Screen.width} growth shots={growthInk} v1=61 v5=5225 " +
                $"shipped={receipt.shipped} branch={receipt.branchRevenue} wages={receipt.wages} net={receipt.Net}");
            yield return null;
        }
    }
}
#endif
