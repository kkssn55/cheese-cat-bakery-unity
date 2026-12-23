#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        // Measure the moving joints against the source geometry in the shop,
        // including a model whose file stores height along local Z.
        static void CheckStandingVisitor(Transform guest,CustomerKind kind)
        {
            var coat=guest.GetComponentInChildren<SkinnedMeshRenderer>();
            var part=guest.GetComponentInChildren<MeshFilter>();
            float bottom=float.PositiveInfinity,top=float.NegativeInfinity;
            foreach(var vertex in part.sharedMesh.vertices)
            {
                float y=part.transform.TransformPoint(vertex).y;
                bottom=Mathf.Min(bottom,y);
                top=Mathf.Max(top,y);
            }
            var bones=coat.bones;
            float Level(string joint)
            {
                var bone=System.Array.Find(bones,b=>b.name==joint);
                Need(bone!=null,"Missing customer joint "+joint);
                return (bone.position.y-bottom)/(top-bottom);
            }
            float head=Level("Look"),left=Level("Step L"),right=Level("Step R");
            Need(head>.60f && head<.66f && Mathf.Abs(left-.08f)<.01f && Mathf.Abs(right-.08f)<.01f,
                $"Customer joints off axis {kind} face={head:F3} paws={left:F3}/{right:F3}");
            Debug.Log($"Bakery guest {Screen.width} {kind} face={head:F3} paws={left:F3}/{right:F3}");
        }

        // Run against an isolated PlayerPrefs-free store. Use regular buttons,
        // the same passage of UTC on reload and the live menu and 3D camera.
        IEnumerable<string> InspectManagement()
        {
            InspectShop(new ShopBook {day=3,cash=2000,opening=2000,floor=2,staff=2});
            yield return null;
            var s=owner.Store;
            ShopClick("Management"); yield return null;
            foreach(var v in Shot("90-desk")) yield return v;
            ShopClick("Visitors"); yield return null;
            ShopClick("Guest 2"); yield return null;
            foreach(var v in Shot("91-reader")) yield return v;
            ShopClick("Close page"); yield return null;
            ShopClick("Supplies"); yield return null;
            ShopClick("Inspect bin 1"); yield return null;
            ShopClick("More ingredients"); yield return null;
            foreach(var v in Shot("92-milk")) yield return v;
            ShopClick("Buy ingredient"); yield return null;
            Need(s.Inventory(IngredientStock.Milk)==2 && s.Cash==1982 && s.FarmCredit==6,"Raw milk missing");
            foreach(var v in Shot("93-pantry")) yield return v;
            ShopClick("Close page"); yield return null;
            ShopClick("Owners menu"); yield return null;
            ShopClick("Details Croissant"); yield return null;
            ShopClick("Price 1"); yield return null;
            ShopClick("Promote"); yield return null;
            foreach(var v in Shot("94-buyers")) yield return v;
            Need(s.Price(Bread.Croissant)==108 && s.Chance(Bread.Croissant,1)<100,"Price or budget ignored");
            ShopClick("Pin recipe"); yield return null;
            ShopClick("Shortages"); yield return null;
            foreach(var v in Shot("95-refill")) yield return v;
            ShopClick("Top up"); yield return null;
            Need(s.Ordered==120 && s.TotalPacks==3 && s.Cash==1880 && s.FarmCredit==9,"Did not reuse milk");
            ShopClick("Management"); yield return null;
            ShopClick("Furnish"); yield return null;
            for(int i=0;i<3;i++)
            {
                var piece=Furniture.Bench+i;
                if (i>0) { ShopClick("Next table"); yield return null; }
                ShopClick("Setting "+piece); yield return null;
                if (i==0) foreach(var v in Shot("96-bench")) yield return v;
                ShopClick("Place furniture"); yield return null;
                Need(s.HasFurniture(piece) && s.At(i)==Furniture.Plain,"Stored furniture was applied");
                ShopClick("Place furniture"); yield return null;
                Need(s.At(i)==piece,"Unplaced furniture");
                if (i==1) foreach(var v in Shot("97-flowers")) yield return v;
            }
            RoundTrip();
            Need(s.Cash==1300 && s.Seats==4 && s.SeatLimit==10,"Seat capacity or debit");
            ShopClick("Close page"); yield return null;
            ShopClick("Team"); yield return null;
            ShopClick("Role Baking"); yield return null;
            ShopClick("Worker 1"); yield return null;
            ShopClick("Role Pantry"); yield return null;
            foreach(var v in Shot("98-team")) yield return v;
            Need(s.Baker==0 && s.Employee(Duty.Pantry)==1 && s.MixingTime==1000,"Duty selection");
            ShopClick("Role Serving"); yield return null;
            ShopClick("Close page"); yield return null;
            ShopClick("Close page"); yield return null;
            ShopClick("Shop door"); yield return null;
            foreach(var v in ShopWait(36)) yield return v;
            foreach(var v in Shot("99-counter")) yield return v;
            Need(s.Hours==ShopHours.Open,"Failed to start shift");

            const long leave=1700000000;
            Need(s.Stamp(leave,true),"Away checkpoint missing");
            string snapshot=Serialize(owner);
            var back=ReadShop(snapshot,out bool future);
            Need(back!=null && !future && back.Store.ReturnAt(leave+3600),"Cold return");
            InspectShop(back.Store.Snapshot());
            yield return null;
            s=owner.Store;
            Need(hud.Blocked && s.ReturnNote.Pending && s.AwaySold==2 && s.AwayIncome==144 &&
                 s.Materials==80 && s.TotalPacks==1 && s.Elapsed==1200,"Away bill, stock or clock changed");
            foreach(var v in Shot("100-welcome")) yield return v;
            ShopClick("Acknowledge"); yield return null;
            Need(!hud.Blocked && !s.ReturnAt(leave+3600) && s.AwayIncome==144 && !s.ReturnNote.Pending,
                "Return replay");
            RoundTrip();

            var faces=new HashSet<Transform>();
            for(int i=0;i<5;i++)
            {
                foreach(var v in ShopWait(630,()=>s.Customer==BuyerStep.Waiting)) yield return v;
                Need(bakery.Visitor && faces.Add(bakery.Visitor),"Customer model repeated");
                CheckStandingVisitor(bakery.Visitor,s.Profile(i).kind);
                foreach(var v in Shot((101+i)+"-guest-"+s.Profile(i).kind)) yield return v;
                ShopClick("Order"); yield return null;
                if (i==0)
                {
                    Need(s.Overpriced,"Expected an over-budget order");
                    foreach(var v in Shot("106-budget")) yield return v;
                }
                ShopClick("Goodbye"); yield return null;
            }
            ShopClick("Management"); yield return null;
            ShopClick("Team"); yield return null;
            ShopClick("Role Rest"); yield return null;
            foreach(var v in Shot("107-break")) yield return v;
            Need(s.Role(0)==Duty.Rest,"Break ignored");
            ShopClick("Close page"); yield return null;
            ShopClick("Close page"); yield return null;
            RoundTrip();
            s.Advance(s.TimeLeft-1);
            ShopStep(); yield return null;
            Need(s.Hours==ShopHours.Closed && s.Wages>30 && s.Wages<60 && s.Fatigue(0)==0 &&
                s.Profit==144+9-80-s.Wages && s.ReputationChange<0 && s.BestSeller==Bread.Croissant,
                "Wrong signed income or guest history");
            foreach(var v in Shot("108-receipt")) yield return v;
            ShopClick("Audit"); yield return null;
            foreach(var v in Shot("109-profit")) yield return v;
            ShopClick("Payroll"); yield return null;
            foreach(var v in Shot("110-payroll")) yield return v;
            ShopClick("Close page"); yield return null;
            ShopClick("Purse"); yield return null;
            foreach(var v in Shot("111-goals")) yield return v;
            ShopClick("Other goals"); yield return null;
            foreach(var v in Shot("112-career")) yield return v;
            int before=s.Cash,earned=s.Rewards;
            ShopClick("Receive"); yield return null;
            Need(earned>0 && s.Cash==before+earned && !s.CollectRewards() && s.Rewards==0,"Double goal credit");
            RoundTrip();
            ShopClick("Close page"); yield return null;
            ShopClick("Close page"); yield return null;
            ShopClick("Tomorrow"); yield return null;
            Need(s.Day==4 && s.Hours==ShopHours.Preparing && s.Expiring==1 && s.DisposalRisk==9 &&
                s.Seats==4 && s.Role(0)==Duty.Rest && s.Price(Bread.Croissant)==108,"Carry-over mismatch");
            foreach(var v in Shot("113-expiry")) yield return v;
            ShopClick("Management"); yield return null;
            foreach(var v in Shot("114-use-milk")) yield return v;
            ShopClick("Close page"); yield return null;
            foreach(var v in Shot("115-fair")) yield return v;
            ShopClick("Close page"); yield return null;
            ShopClick("Shop door"); yield return null;
            s.Advance(s.TimeLeft-1);
            ShopStep(); yield return null;
            Need(s.WasteCost==9 && s.WasteCount==1 && s.Discarded(IngredientStock.Milk)==1 &&
                s.Profit==-s.Wages-9 && s.Packs(Bread.Croissant)==0,"Milk loss not booked");
            RoundTrip();
            foreach(var v in Shot("116-write-off")) yield return v;
            ShopClick("Audit"); yield return null;
            ShopClick("Waste log"); yield return null;
            int butter=IngredientStock.Special(Bread.Croissant);
            Need(s.UseToday(butter)==1 && s.Discarded(butter)==0 &&
                hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text=="내일까지 1개"),
                "Closing inventory confused a future expiry with today's write-off");
            foreach(var v in Shot("117-losses")) yield return v;
            ShopClick("Inspect bin "+IngredientStock.Milk); yield return null;
            Need(hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text=="오늘 폐기 1개  ·  9G"),
                "Discarded milk missing from today's losses");
            foreach(var v in Shot("130-milk-loss")) yield return v;
            ShopClick("Bin back"); yield return null;
            ShopClick("Inspect bin "+butter); yield return null;
            Need(hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("내일까지 1개")) &&
                hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text=="오늘 폐기 없음"),
                "Butter incorrectly written off at close");
            foreach(var v in Shot("131-keep-butter")) yield return v;
            ShopClick("Bin back"); yield return null;
            ShopClick("Close page"); yield return null;
            ShopClick("Close page"); yield return null;
            ShopClick("Tomorrow"); yield return null;
            Need(s.WeeklySales==2 && s.AwaySold==0 && s.Preserved==0 && s.WasteCost==0 && s.FarmCredit==0,
                "Yesterday leaked into today's books");
            ShopClick("Management"); yield return null;
            Need(s.UseToday(butter)==1 && s.DisposalRisk==IngredientStock.Unit(butter) &&
                hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text=="오늘까지 1개"),
                "The carried butter must now expire today");
            foreach(var v in Shot("132-use-butter")) yield return v;
            ShopClick("Close page"); yield return null;
            ShopClick("Close page"); yield return null;
            RoundTrip();
            Debug.Log($"Bakery ownership {Screen.width} looks={faces.Count} seats={s.Seats} orders={s.SeatLimit} weekly={s.WeeklySales} rewards={earned}");
        }

        // A pre-ledger v2 day with six paid loaves in the case, three paid
        // cheese kits and no owner fields. Read the actual Unity JSON path.
        IEnumerable<string> InspectContinuity()
        {
            var before=new ShopBook {version=2, ledger=null, day=2, openingPantry=375, materials=225, pinned=Bread.Cheese};
            before.packs[(int)Bread.Cheese]=3;
            before.stock[(int)Bread.Loaf]=before.made[(int)Bread.Loaf]=3;
            before.stock[(int)Bread.Cheese]=before.made[(int)Bread.Cheese]=3;
            var raw=JsonUtility.ToJson(new ShopSave {book=before});
            var imported=ReadShop(raw,out bool future);
            Need(imported!=null && !future,"Cannot read the old till");
            InspectShop(imported.Store.Snapshot());
            yield return null;
            var s=owner.Store;
            Need(s.Cash==500 && s.Packs(Bread.Cheese)==3 && s.OnDisplay==6 &&
                s.Inventory(IngredientStock.Milk)==3 && s.Opening==500,"Rebilled the old store");
            ShopClick("Goals"); yield return null;
            ShopClick("Manage shop"); yield return null;
            foreach(var v in Shot("118-picnic")) yield return v;
            ShopClick("Team"); yield return null;
            foreach(var v in Shot("119-hiring")) yield return v;
            ShopClick("Close page"); yield return null;
            ShopClick("Close page"); yield return null;
            ShopClick("Options"); yield return null;
            ShopClick("Consign"); yield return null;
            Need(!s.AcceptConsignment,"Cannot turn off consignment");
            RoundTrip();
            foreach(var v in Shot("120-consignment")) yield return v;
            ShopClick("Consign"); yield return null;
            ShopClick("Resume"); yield return null;
            ShopClick("Shop door"); yield return null;
            foreach(var v in ShopWait(500,()=>s.Served==3)) yield return v;
            Need(s.Sales==165 && s.Space==3,"First group after upgrade");
            ShopClick("Shop door"); yield return null;
            foreach(var v in ShopWait(900,()=>s.Oven(0).Golden)) yield return v;
            ShopClick("Shop door"); yield return null;
            foreach(var v in ShopWait(580,()=>s.EventGuests==1)) yield return v;
            foreach(var v in Shot("121-outing")) yield return v;
            foreach(var v in ShopWait(360,()=>s.EventGuests==3)) yield return v;
            RoundTrip();
            s.Advance(s.TimeLeft-1);
            ShopStep(); yield return null;
            Need(s.Event==LocalEvent.Picnic && s.EventSales==450 && s.Sales==975 && s.Materials==375 &&
                s.Profit==600 && s.Goals==3 && s.ReputationChange>0 && s.Rewards==50 && s.UnitsSold==9,
                $"Unbalanced outing {s.EventSales}G sales={s.Sales} ratings={s.Satisfaction} goals={s.Goals}");
            RoundTrip();
            var beforeReward=s.Snapshot();
            foreach(var v in Shot("122-outing-receipt")) yield return v;
            ShopClick("Tomorrow"); yield return null;
            Need(s.Day==3 && s.Regulars==1 && s.Rewards==50 && s.WeeklySales==9 && s.Cash==1475 &&
                s.Sales==0 && s.Materials==0,"New day lost or reissued credits");
            RoundTrip();
            foreach(var v in Shot("123-morning")) yield return v;

            // Play the same receipt a second way. Claim directly, send the
            // original click again, then reopen it and carry cash into day 3.
            InspectShop(beforeReward);
            yield return null;
            s=owner.Store;
            var pay=hud.Safe.GetComponentsInChildren<Button>().Single(b=>b.name=="Closing reward");
            var retry=pay.onClick;
            ShopClick("Closing reward");
            retry.Invoke();
            yield return null;
            Need(s.Cash==1525 && s.Profit==600 && s.Rewards==0 && s.Collected==50 && s.Day==2 &&
                s.Hours==ShopHours.Closed && !hud.Safe.GetComponentsInChildren<Button>().Any(b=>b.name=="Closing reward"),
                "Receipt collected twice, changed income or left the closing screen");
            RoundTrip();
            InspectShop(s.Snapshot());
            yield return null;
            s=owner.Store;
            foreach(var v in Shot("128-collected")) yield return v;
            ShopClick("Tomorrow"); yield return null;
            Need(s.Day==3 && s.Cash==1525 && s.Rewards==0 && s.WeeklySales==9 &&
                !s.CollectRewards() && s.Profit==0,"Closing reward lost or repeated after reopen");
            RoundTrip();

            // A solo owner needs the remaining stock and golden sale rule,
            // without an empty staff report or a second payment on resume.
            var shelf=new ShopBook {openingPantry=100,materials=100,hours=ShopHours.Open};
            shelf.stock[(int)Bread.Cheese]=shelf.made[(int)Bread.Cheese]=shelf.golden[(int)Bread.Cheese]=2;
            InspectShop(shelf);
            yield return null;
            s=owner.Store;
            const long clockOut=1700000000;
            Need(s.Stamp(clockOut,true) && s.ReturnAt(clockOut+1800),"Shelf return");
            InspectShop(s.Snapshot());
            yield return null;
            s=owner.Store;
            var welcome=hud.Safe.GetComponentsInChildren<Text>();
            Need(hud.Blocked && s.Cash==620 && s.OnDisplay==1 && s.AwaySold==1 && s.AwayIncome==120 &&
                s.ReturnNote.baked==0 && welcome.Any(t=>t.text.Contains("진열 2개 중 1개 남음")) &&
                welcome.Any(t=>t.text.Contains("황금빵") && t.text.Contains("+25%")) &&
                !welcome.Any(t=>t.text.Contains("직원 피로")),"Solo shelf sale or breakdown changed");
            foreach(var v in Shot("129-away-shelf")) yield return v;
            ShopClick("Acknowledge"); yield return null;
            Need(!s.ReturnNote.Pending && !s.ReturnAt(clockOut+1800) && s.Cash==620,"Repeated shelf sale");
            RoundTrip();

            // Returning after the daily quota should not say the shelf is empty.
            // The two unsold loaves remain available for local customers.
            var fullCase=new ShopBook {openingPantry=250,materials=250,hours=ShopHours.Open,
                equipment=1<<(int)FitOut.Showcase};
            fullCase.stock[(int)Bread.Loaf]=fullCase.made[(int)Bread.Loaf]=10;
            InspectShop(fullCase);
            yield return null;
            s=owner.Store;
            long limitTime=clockOut+BakeryBusiness.AwaySeconds;
            Need(s.Stamp(clockOut,true) && s.ReturnAt(limitTime) && s.AwaySold==8 && s.OnDisplay==2 &&
                s.Cash==852 && s.AwayIncome==352,"Full display did not respect the first eight sales");
            s.DismissReturn();
            Need(s.Stamp(limitTime,true) && s.ReturnAt(limitTime+1800),"Second shelf return");
            InspectShop(s.Snapshot());
            yield return null;
            s=owner.Store;
            welcome=hud.Safe.GetComponentsInChildren<Text>();
            Need(hud.Blocked && s.ReturnNote.capped && s.ReturnNote.sold==0 && s.Cash==852 &&
                s.AwaySold==8 && s.OnDisplay==2 && welcome.Any(t=>t.text.Contains("진열한 빵 2개 그대로")) &&
                welcome.Any(t=>t.text.Contains("위탁 판매 8개를 채웠어요")) &&
                !welcome.Any(t=>t.text.Contains("없었어요")),"Daily cap reported an empty display");
            foreach(var v in Shot("133-away-limit")) yield return v;
            ShopClick("Acknowledge"); yield return null;
            foreach(var v in ShopWait(155,()=>s.Served==1)) yield return v;
            Need(s.OnDisplay==1 && s.AwaySold==8 && s.Cash==907 && s.Sales==407,
                "Daily quota blocked the next counter sale");
            RoundTrip();

            // A particularly expensive loaf. The decision clock is frozen in
            // a menu and survives a reload. The second guest buys it in full.
            var marked=new ShopBook {openingPantry=25,materials=25,hours=ShopHours.Open};
            marked.stock[(int)Bread.Loaf]=marked.made[(int)Bread.Loaf]=1;
            marked.price[(int)Bread.Loaf]=1;
            InspectShop(marked);
            yield return null;
            s=owner.Store;
            foreach(var v in ShopWait(91,()=>s.Negotiating)) yield return v;
            foreach(var v in Shot("124-sticker")) yield return v;
            ShopClick("Order"); yield return null;
            int left=s.NegotiationLeft;
            foreach(var v in ShopWait(60)) yield return v;
            Need(left==10000 && s.NegotiationLeft==left,"Budget clock ran while paused");
            ShopClick("Close page"); yield return null;
            foreach(var v in ShopWait(240)) yield return v;
            RoundTrip();
            InspectShop(s.Snapshot()); yield return null;
            s=owner.Store;
            foreach(var v in ShopWait(63,()=>s.PriceLosses==1)) yield return v;
            foreach(var v in ShopWait(160,()=>s.Served==1)) yield return v;
            Need(s.Sales==66 && s.Missed==1 && s.Completed==2 && s.OnDisplay==0,"Lost or resold the same loaf");
            foreach(var v in Shot("125-next-buyer")) yield return v;
            RoundTrip();

            // An excess scoop, a different recipe, a shortage-only purchase
            // and a return to the exact same bowl before kneading.
            InspectShop(new ShopBook());
            yield return null;
            s=owner.Store;
            Need(s.Refill(Bread.Loaf,1) && s.SetPlan(Bread.Loaf) && s.Open(),"First loaf kit");
            TickBakery(0);
            yield return null;
            Reach(WorkPlace.Milk,true); yield return null;
            ShopClick("Mix recipe"); yield return null;
            ShopClick("Choose mix Cheese"); yield return null;
            ShopClick("Fit recipe"); yield return null;
            ShopClick("Start mix"); yield return null;
            ShopClick("Shortages"); yield return null;
            foreach(var v in Shot("126-shared-flour")) yield return v;
            ShopClick("Top up"); yield return null;
            Need(s.Cash==433 && s.PantryValue==67 && s.Ordered==67 && s.Elapsed==0 && owner.Pending==0,
                "A single scoop was charged twice");
            foreach(var v in Shot("127-resume-mix")) yield return v;
            ShopClick("Start mix"); yield return null;
            foreach(var v in ShopWait(430,()=>s.Step==BakeStep.Kneading)) yield return v;
            Need(s.Batch.Id==Bread.Cheese && s.Materials==50 && s.PantryValue==17 && s.Packs(Bread.Loaf)==0,
                "Shared scoop consumed twice");
            RoundTrip();
            Debug.Log($"Bakery continuity {Screen.width} old=2 event=450 repriced=66 held={s.PantryValue}");
        }
    }
}
#endif
