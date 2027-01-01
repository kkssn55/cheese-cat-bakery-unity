#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        int growthInk;

        void TapWing(int bay)
        {
            var point=(Vector2)bakery.WindowPoint(BakehouseView.WingX(bay),.74f,-1.99f);
            Need(Safe.Contains(point) && !HitsHud(point),"Expansion hidden by controls "+bay+" "+point+" "+
                (touchHits.Count==0 ? "edge" : touchHits[0].gameObject.name));
            bakeryInput.Pointer(point,true,false,Safe,HitsHud);
            bakeryInput.Pointer(point,false,true,Safe,HitsHud);
            Need(hud.Blocked,"Unreachable expansion "+bay);
            TickBakery(0);
        }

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
                else yield return uiReview ? "ui-contract-"+item : null;
                ShopClick("Confirm growth");
                Need(s.Expanded && s.Cash==cash-cost && s.Guests==guests && s.Level(item)==2,"Failed to expand "+item);
                Need(Says("보유 "+ShopHud.Count(s.Cash)+"골드") &&
                    Says(item==FitOut.Branch ? "두 지점 모두 영업 중" : "오늘은 확장을 마쳤어요"),
                    "Wrong opening wallet or expansion limit after "+item);
                RoundTrip();
                yield return uiReview ? "ui-bought-"+item : null;
                if (item==FitOut.Branch)
                {
                    Need(Says("메뉴판 편집") && Says("업무 배치") && Says("역 앞점 계약") &&
                        Says("급여와 피로") && Says("빵 보내기"),"Missing next steps after the second branch");
                    var actions=hud.Safe.GetComponentsInChildren<PaperButton>();
                    foreach (string key in new[]{"Grow Floor","Grow Staff","Grow Branch"})
                    {
                        var card=Array.Find(actions,b=>b.name==key);
                        Need(card && card.IsInteractable() && card.GetComponent<PaperSurface>().Chosen,
                            "Completed card lost its action or check mark: "+key);
                    }
                    break;
                }
                ShopClick("Close page");
                int dayBefore=s.Day;
                for(int t=0;t<600 && dayBefore==s.Day;t++) s.Advance(1000);
                Need(s.Day==dayBefore+1 && !s.Expanded,"No rollover after "+item);
                TickBakery(0);
                yield return null;
            }
            Need(bakery.AddedWidth==2*ShopFloor.WingWidth && owner.Cook.WestWall<ShopFloor.Left,
                "Expansion did not widen the shop");
            ShopClick("Close page");
            yield return null;
            TapWing(0);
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
            Need(s.AutoShip(0) && s.Goal(Bread.Loaf)==0,"Enabled outlet changed the target");
            var toggle=hud.Safe.GetComponentsInChildren<PaperButton>().Single(x=>x.name=="Auto ship 0");
            Click(toggle,BoundsOf(toggle).center,.11);
            Need(s.AutoShip(0) && s.Shipped==1,"A double tap disabled the outlet or shipped bread");
            yield return null;
            ShopClick("Auto ship 1");
            yield return null;
            ShopClick("Loaf goal");
            yield return null;
            Need(hud.ActivePage=="Target" && Says("식빵 보충 목표"),"Dispatch goal opened a price card");
            string beforeTarget=Serialize(owner);
            ShopClick("More loaves");
            yield return null;
            ShopClick("Keep target");
            yield return null;
            Need(hud.ActivePage=="Dispatch" && Serialize(owner)==beforeTarget,"Cancel lost the order or changed stock");
            ShopClick("Loaf goal");
            yield return null;
            ShopClick("More loaves");
            yield return null;
            ShopClick("More loaves");
            yield return null;
            foreach (var v in Shot("growth-loaf")) yield return v;
            Need(s.Goal(Bread.Loaf)==0 && s.Stock(Bread.Loaf)==2,"Preview changed the station order");
            ShopClick("Set target");
            Need(hud.ActivePage=="Dispatch" && s.Goal(Bread.Loaf)==2 && s.AutoShip(0) && s.AutoShip(1),
                "Lost branch policy");
            RoundTrip();
            foreach (var v in Shot("growth-wait")) yield return v;
            ShopClick("Street");
            foreach (var v in Shot("growth-street")) yield return v;
            foreach (var v in InspectWalk()) yield return v;
            ShopClick("Visit 0");
            yield return null;
            ShopClick("Street");
            yield return null;
            ShopClick("Head office");
            yield return null;
            ShopClick("Ledger");
            yield return null;
            ShopClick("Automation");
            yield return null;
            ShopClick("Close page");
            yield return null;
            TapWing(1);
            foreach (var v in Shot("growth-dispatch")) yield return v;
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            Need(!hud.Blocked && s.Automatic && s.Shipped==1,"A menu changed dispatch stock");
            RoundTrip();
            int before=s.Cash;
            ReopenShop(3600);
            var receipt=owner.Store.ReturnSlip;
            Need(receipt.wages>0 && receipt.shipped>0 && owner.Store.Cash==before+receipt.Net,
                "Missing branch payroll or wrong return total");
            foreach (var v in Shot("growth-return")) yield return v;
            ShopClick("Continue service");
            yield return null;
            // The pre-hire card was locked at nine sales. Only the card issued
            // after a live claim should use the new staff and outlet targets.
            var active=owner.Store;
            Need(active.Mission.Target==9 && active.Mission.Progress==1,"Offline progress changed an issued card");
            for (int i=0;i<3600 && !active.Mission.Ready;i++) TickBakery(.05f);
            Need(active.Mission.Ready,"First card stalled after hiring");
            yield return null;
            ShopClick("Mission");
            yield return null;
            int award=active.Mission.Reward, id=active.Mission.Id, wallet=active.Cash;
            ShopClick("Claim mission");
            Need(active.Mission.Kind==MissionKind.Display && active.Mission.Target==13 &&
                active.Cash==wallet+award && !active.ClaimMission(id),"Invalid staffed mission or duplicate payout");
            foreach (var v in Shot("growth-goal")) yield return v;
            ShopClick("Back to shop");
            yield return null;

#if UNITY_IOS
            string path=captures;
#else
            string path=Environment.GetEnvironmentVariable("BAKERY_BOOKS") ?? "Tools/CoreTests/Fixtures";
#endif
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
            yield return null;
            ShopClick("Day");
            yield return null;
            Need(Says("이전 매출 545 포함   ·   빵별 기록은 이관 후부터예요.") && Says("판매 0개"),
                "Attributed the posted v5 receipt to today's loaves");
            ShopClick("Close page");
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
