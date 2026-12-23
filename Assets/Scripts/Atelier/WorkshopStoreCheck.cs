#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        internal bool ShowsPuddingClue(bool filled)
        {
            string ratio=filled ? "1/1" : "0/1";
            return recipeLabel.text=="숨은 조합" && breadImage.sprite==art.Tool("pin_star") &&
                ratios[0].text=="0" && ratios[1].text==ratio && ratios[2].text==ratio &&
                !guidance.text.Contains(Recipe.Get(Bread.Pudding).Name);
        }

        internal void InspectBusiness(ShopRun fixture)
        {
            run=fixture;
            offset=0;
            MainStore(false);
        }
    }

    // The ordinary -bakery-check starts at the same landing screen as the phone.
    // Run one trading day through real projected taps and UI hit testing, then
    // switch to the original layout checks only inside the isolated fixture.
    public sealed partial class WorkshopEntry
    {
        bool inStoreCheck;
        bool recordStore;
        int storeFrame, storeViews, shopSteps, inkFrames;
        float shopAngle, guestAngle, shopMinTouch, shopMinText;
        int walkingIn, walkingOut;
        double storeContrast = double.PositiveInfinity;
        const int ExpectedShopFrames=165;
        const string BlankFrame = "measure paper";

        void ShopClick(string id)
        {
            Canvas.ForceUpdateCanvases();
            var target=hud.Safe.GetComponentsInChildren<Button>().SingleOrDefault(button=>button.name==id);
            Need(target, "Missing bakery button "+id);
            Click(target);
            if (managing) TickBakery(0);
        }
        void Reach(WorkPlace place,bool opensSheet=false)
        {
            Vector2 pixel = lens.WorldToScreenPoint(BakehouseView.Centre(place));
            Need(Safe.Contains(pixel) && !HitsHud(pixel) && CounterAt(pixel)==place,"Unreachable shop prop "+place);
            int before=owner.Pending;
            bakeryInput.Pointer(pixel,true,false,Safe,HitsHud);
            bakeryInput.Pointer(pixel,false,true,Safe,HitsHud);
            if (opensSheet) Need(hud.Blocked && owner.Pending==before,"Ingredient edit didn't intercept the tap");
            else Need(owner.Pending==before+1,$"Tap on {place} dropped in {owner.Store.Step}");
        }

        void ShopStep()
        {
            var cook=owner.Cook;
            var start=bakery.Baker.position;
            float x=cook.X, z=cook.Z;
            var customer=bakery.Visitor;
            Vector3 before=customer ? customer.position : Vector3.zero;
            TickBakery(Step);
            if (swaying!=null) MeasureSway();
            watched?.Invoke();
            if (customer && customer==bakery.Visitor)
            {
                Vector3 stride=customer.position-before;
                stride.y=0;
                if (stride.sqrMagnitude>0)
                {
                    float angle=Vector3.Angle(stride,customer.forward);
                    Need(Acceptance.HeadingMatches(angle),$"Customer heading off by {angle:F2}");
                    guestAngle=Mathf.Max(guestAngle,angle);
                    if (stride.z>0) walkingIn++; else walkingOut++;
                }
            }
            Vector3 travel=bakery.Baker.position-start;
            travel.y=0;
            Need(cook.Walkable(cook.X,cook.Z) && ShopFloor.Clear(x,z,cook.X,cook.Z),"Walked through island");
            if (travel.sqrMagnitude<=0) return;
            float error=Vector3.Angle(travel,bakery.Baker.forward);
            Need(Acceptance.HeadingMatches(error), $"Cook facing off by {error:F2}");
            shopAngle=Mathf.Max(shopAngle,error);
            shopSteps++;
        }

        IEnumerable<string> ShopWait(int steps,Func<bool> arrive=null)
        {
            for (int i=0; i<steps; i++)
            {
                if (arrive!=null && arrive()) yield break;
                ShopStep();
                if (recordStore) yield return null;
            }
            if (arrive!=null) Need(arrive(), $"Shop stuck at {owner.Store.Step} heading for {owner.Current} on {owner.Store.Customer}");
        }

        IEnumerable<string> Shot(string label)
        {
            yield return label;
            yield return BlankFrame;
        }

        void RoundTrip()
        {
            string raw=Serialize(owner);
            var resumed=ReadShop(raw,out bool future);
            Need(!future && resumed!=null && Serialize(resumed)==raw,"Invalid bakery save on "+owner.Store.Step);
        }

        void VerifyFloorContact()
        {
            // Turning in place changes the starting phase even on the same straight.
            // Sweep both ways, including the straight baseline and the 105° carry regression.
            float worst=0;
            int routes=0;
            foreach (bool laden in new[] { false, true })
            for (int turn=-180; turn<=180; turn+=5)
            {
                worst=Mathf.Max(worst,CheckAisle(turn,laden));
                routes++;
            }
            Debug.Log($"Bakery feet {Screen.width} routes={routes} paws={2*routes} maxSlip={worst:F6}");
            TickBakery(0);
        }

        float CheckAisle(int turn,bool laden)
        {
            var sample = new ShopRun(new BakeryBusiness());
            if (laden) Need(sample.Store.Add(Ingredient.Flour),"Cannot carry flour for gait check");
            var cook = sample.Cook;
            cook.Place(ShopFloor.Right,ShopFloor.Back,-90+turn);
            cook.Walk(ShopFloor.Left,ShopFloor.Back);
            var motion=new ShopMotion(bakery);
            var paws=new[] { bakery.Pose.Bone("Foot_L"), bakery.Pose.Bone("Foot_R") };
            int n=Acceptance.WalkSamplesPerStep;
            var samples=new Vector3[paws.Length,n*3];
            float dt=ShopFloor.Stride / (ShopFloor.Pace*n);
            // Keep the original lead-in for a straight walk. Allow time to pivot for other starts.
            int lead=(turn==0 ? 2 : 3)*n;
            for (int i=-lead; i<n*3; i++)
            {
                sample.Tick(dt);
                motion.Draw(sample,(i+lead)*dt,dt);
                if (i<0) continue;
                Need(cook.PaceRatio>.99f,"Cook failed to reach cruising speed");
                for(int j=0;j<paws.Length;j++) samples[j,i]=paws[j].position;
            }
            float worst=0;
            for(int j=0;j<paws.Length;j++)
            {
                float low=float.MaxValue;
                for(int i=0;i<n*3;i++) low=Mathf.Min(low,samples[j,i].y);
                float slip=0;
                int planted=0, stances=0;
                int from=-1;
                for(int i=0;i<n*3;i++)
                {
                    if (samples[j,i].y>low+Acceptance.StanceLift) { from=-1; continue; }
                    if (from<0) { from=i; stances++; }
                    for(int k=from;k<i;k++)
                    {
                        var shift=samples[j,i]-samples[j,k];
                        shift.y=0;
                        slip=Mathf.Max(slip,shift.magnitude);
                    }
                    planted++;
                }
                if (turn==0 && !laden)
                    Debug.Log($"Bakery store {Screen.width} {paws[j].name} slip={slip:F4} planted={planted}/{3*n} stances={stances}");
                Need(planted>=6 && stances>=3 && slip<=Acceptance.MaxFootSlip,
                    $"Sliding paw {paws[j].name} turn={turn} carry={laden} slip={slip:F6} planted={planted} stances={stances}");
                worst=Mathf.Max(worst,slip);
            }
            return worst;
        }

        void CheckMarketSpacing()
        {
            var buttons=hud.Safe.GetComponentsInChildren<Button>();
            var shortages=buttons.SingleOrDefault(b=>b.name=="Shortages");
            if (!shortages) return;
            var heading=shortages.transform.parent.Find("Market heading");
            Need(heading,"Missing purchase heading");
            var shortcut=BoundsOf(shortages);
            Need(BoundsOf(heading).xMax+1<=shortcut.xMin,"Forecast covered by shortages");
            foreach (var b in buttons)
                if (b.name.StartsWith("Less ") || b.name.StartsWith("More "))
                    Need(BoundsOf(b).yMax+1<=shortcut.yMin,"Missing gap above "+b.name);
        }

        void CheckStations()
        {
            float half = Acceptance.MinTouchPoints*.5f;
            CheckStationEdges(half);
            if (pixelsPerPoint>1) CheckStationEdges(half*pixelsPerPoint);
            if (hud.StationHalfSize>half*pixelsPerPoint) CheckStationEdges(hud.StationHalfSize);
        }

        // Test the centre, sides and corners with a visitor standing at the till.
        void CheckStationEdges(float half)
        {
            var last=owner.Store.FloorLevel==2 ? WorkPlace.Dispatch :
                owner.Store.FloorLevel==1 ? WorkPlace.Stockroom : WorkPlace.Display;
            for (var place=WorkPlace.Flour;place<WorkPlace.Window+owner.Store.Tables;place++)
            {
                if (place>last && !ShopRun.TableStop(place)) continue;
                Vector2 centre=lens.WorldToScreenPoint(BakehouseView.Centre(place));
                for(int x=-1;x<=1;x++)
                for(int y=-1;y<=1;y++)
                {
                    Vector2 test=centre+new Vector2(x,y)*half;
                    Need(Safe.Contains(test) && !HitsHud(test) && !GuestAt(test) && CounterAt(test)==place,
                        $"Station {place} misses {2*half}px target at {test}, guest={GuestAt(test)}");
                }
            }
        }

        IEnumerable<string> TradingDay()
        {
            inStoreCheck=true;
            recordStore=Environment.GetEnvironmentVariable("BAKERY_STORE_FILM")=="1";
            Directory.CreateDirectory(Path.Combine(captures,"bakery"));
            Directory.CreateDirectory(Path.Combine(captures,"review"));
            if (recordStore) Directory.CreateDirectory(Path.Combine(captures,"service"));
            var s=owner.Store;
            Need(managing && !inside && !hud.Blocked && s.Hours==ShopHours.Preparing,"Wrong landing screen");
            VerifyFloorContact();
            CheckStations();
            foreach (var v in ShopWait(35)) yield return v;
            foreach (var v in Shot("01-kitchen")) yield return v;
            Need(s.Cash==500 && s.Elapsed==0 && s.Day==1 && s.TotalPacks==0,"Fresh till");
            ShopClick("Goals");
            foreach(var v in Shot("43-goals")) yield return v;
            ShopClick("Goal ledger");
            foreach(var v in Shot("02-forecast")) yield return v;
            ShopClick("Ledger recipes");
            foreach(var v in Shot("03-recipes")) yield return v;
            ShopClick("Recipe Croissant");
            yield return null;
            ShopClick("Price 1"); // Ask for a premium; the fourth buyer needs a revised quote.
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Recipe Cheese");
            yield return null;
            ShopClick("Promote");
            yield return null;
            var sign=hud.Safe.GetComponentsInChildren<Button>().Single(b=>b.name=="Promote");
            Need(!sign.interactable && sign.colors.fadeDuration==0,"Today's loaf must appear in its final state");
            foreach (var v in Shot("04-mix")) yield return v;
            ShopClick("Price 1");
            yield return null;
            Need(s.Price(Bread.Cheese)==144 && s.Demand(Bread.Cheese,true)==4,"Forecast ignored selling price");
            foreach (var v in Shot("21-markup")) yield return v;
            ShopClick("Price 0");
            yield return null;
            ShopClick("Pin recipe");
            foreach (var v in Shot("44-market")) yield return v;
            ShopClick("More Loaf");
            yield return null;
            ShopClick("Less Loaf");
            yield return null;
            ShopClick("Buy packs");
            foreach (var v in ShopWait(24)) yield return v;
            Need(s.Cash==230 && s.Ordered==270 && s.TotalPacks==6 && s.Elapsed==0,"Paid for the wrong packs");
            RoundTrip();
            foreach(var v in Shot("45-stocked")) yield return v;
            ShopClick("Shop door");
            foreach (var v in ShopWait(69)) yield return v;
            Need(s.Hours==ShopHours.Open && s.Wanted==Bread.Cheese,"First order");
            foreach (var v in Shot("11-buyer")) yield return v;
            Reach(WorkPlace.Flour);
            foreach (var v in ShopWait(12)) yield return v;
            ShopClick("Bin Milk");
            foreach (var v in ShopWait(24)) yield return v;
            foreach (var v in Shot("05-pantry")) yield return v;
            NeedLine(1,2);
            foreach (var v in ShopWait(180,()=>s.InBowl==2)) yield return v;
            var beforeExtra=Serialize(owner);
            Reach(WorkPlace.Egg,true);
            foreach (var v in ShopWait(30)) yield return v;
            Need(beforeExtra==Serialize(owner) && s.MixResult.Id==Bread.Cheese && s.Materials==0,"Draft changed live recipe or time");
            foreach (var v in Shot("22-fix-bowl")) yield return v;
            ShopClick("Remove Egg");
            yield return null;
            ShopClick("Add Egg");
            yield return null;
            ShopClick("Fit recipe");
            Need(s.InBowl==2 && s.MixResult.Id==Bread.Cheese && s.Materials==0,"Remove single ingredient");
            foreach (var v in Shot("23-portions")) yield return v;
            ShopClick("Close page");
            yield return null;
            Need(beforeExtra==Serialize(owner),"Cancel changed a recipe");
            Reach(WorkPlace.Board);
            foreach (var v in ShopWait(180,()=>s.Step==BakeStep.Kneading)) yield return v;
            foreach (var v in ShopWait(16)) yield return v;
            RoundTrip();
            foreach (var v in Shot("06-knead")) yield return v;
            Reach(WorkPlace.Oven);
            foreach (var v in ShopWait(180,()=>s.Step==BakeStep.Dough)) yield return v;
            foreach (var v in ShopWait(25)) yield return v;
            foreach (var v in Shot("07-carry")) yield return v;
            foreach (var v in ShopWait(180,()=>s.Step==BakeStep.InOven)) yield return v;
            foreach (var v in ShopWait(67)) yield return v;
            RoundTrip();
            foreach (var v in Shot("08-oven")) yield return v;
            Reach(WorkPlace.Flour);
            foreach (var v in ShopWait(140,()=>s.InBowl==1)) yield return v;
            Need(s.Step==BakeStep.InOven && s.Batch.Id==Bread.Cheese && s.Materials==150,"Start next bowl during bake");
            RoundTrip();
            foreach (var v in Shot("38-next-bowl")) yield return v;
            foreach (var v in ShopWait(310,()=>s.Step==BakeStep.Ready)) yield return v;
            foreach (var v in Shot("09-ready")) yield return v;
            Reach(WorkPlace.Oven);
            foreach (var v in ShopWait(22)) yield return v;
            Reach(WorkPlace.Display);
            foreach (var v in ShopWait(180,()=>s.Stock(Bread.Cheese)==3)) yield return v;
            Need(s.Materials==150 && s.GoldenStock(Bread.Cheese)==3 && s.Portions==3,"First golden tray");
            foreach (var v in Shot("10-display")) yield return v;
            ShopClick("Recipes"); yield return null;
            ShopClick("Recipe Croissant"); yield return null;
            ShopClick("Pin recipe"); yield return null;
            Need(s.Pinned.Id==Bread.Croissant && s.Bowl.flour==1,"Manual recipe change lost the bowl");
            Reach(WorkPlace.Flour);
            foreach (var v in ShopWait(22)) yield return v;
            RoundTrip();
            Need(s.Completed==1 && s.Sales==150 && s.Premium==30,"Wrong first sale");
            foreach (var v in Shot("12-sale")) yield return v;
            Reach(WorkPlace.Milk);
            foreach (var v in ShopWait(240,()=>s.InBowl==3)) yield return v;
            foreach (var v in ShopWait(500,()=>s.Customer==BuyerStep.Waiting)) yield return v;
            Need(s.Wanted==Bread.Croissant && s.Completed==3 && s.Missed==0 && s.Sales==450,
                "Customer must wait without loss");
            foreach (var v in Shot("24-ready-to-mix")) yield return v;
            ShopClick("Order");
            foreach (var v in Shot("25-recommend")) yield return v;
            ShopClick("Close page");
            yield return null;
            ShopClick("Shop door");
            Need(owner.Current==WorkPlace.Board,"Waiter hid the kneading shortcut");
            foreach (var v in ShopWait(180,()=>s.Step==BakeStep.Kneading)) yield return v;
            Reach(WorkPlace.Oven);
            foreach (var v in ShopWait(180,()=>s.Step==BakeStep.InOven)) yield return v;
            Reach(WorkPlace.Oven);
            Reach(WorkPlace.Display);
            foreach (var v in ShopWait(450,()=>s.Stock(Bread.Croissant)==3)) yield return v;
            foreach (var v in Shot("13-restock")) yield return v;
            foreach (var v in ShopWait(400,()=>s.Customer==BuyerStep.Waiting)) yield return v;
            Need(s.Completed==3 && s.Limit==90 && s.Stock(s.Wanted)==3,"Budget overrun");
            ShopClick("Shop door");
            foreach (var v in Shot("14-budget")) yield return v;
            ShopClick("Match budget");
            yield return null;
            RoundTrip();
            foreach (var v in ShopWait(460,()=>s.Served==6 && s.Customer==BuyerStep.Looking)) yield return v;
            Need(s.Goals==3 && s.Premium==90 && s.Profit==450 && s.Sales==720,"Checklist and premium");
            ShopClick("Goals");
            foreach (var v in Shot("46-all-goals")) yield return v;
            ShopClick("Close page");
            yield return null;
            // Deliberately overproduce cheese while the queue wants plain loaves.
            ShopClick("Recipes"); yield return null;
            ShopClick("Recipe Cheese"); yield return null;
            ShopClick("Pin recipe"); yield return null;
            ShopClick("Buy packs"); yield return null;
            ShopClick("Shop door");
            foreach (var v in ShopWait(500,()=>s.Step==BakeStep.InOven)) yield return v;
            Reach(WorkPlace.Oven);
            Reach(WorkPlace.Display);
            foreach (var v in ShopWait(500,()=>s.Stock(Bread.Cheese)==3)) yield return v;
            foreach (var v in Shot("47-unsold")) yield return v;
            bool filming=recordStore;
            recordStore=false; // Skip recording idle frames, still tick and verify the full 150 seconds.
            foreach(var v in ShopWait(4500,()=>s.TimeLeft<=1000)) yield return v;
            recordStore=filming;
            foreach (var v in Shot("48-last-second")) yield return v;
            foreach(var v in ShopWait(31,()=>s.Hours==ShopHours.Closed)) yield return v;
            Need(s.Elapsed==150000 && s.Sales==720 && s.Profit==300 && s.Cash==800 &&
                s.OnDisplay==0 && s.TodaySnacks==3 && s.Snacks==3,"Incorrect profit or treats");
            RoundTrip();
            foreach (var v in Shot("15-receipt")) yield return v;
            int served=s.Served,sales=s.Sales,profit=s.Profit;
            ShopClick("Results");
            Need(s.Revenue(Bread.Croissant)==270 && s.Spent(Bread.Croissant)==120,"Repriced a prior sale");
            foreach (var v in Shot("31-margin")) yield return v;
            ShopClick("Back to receipt"); yield return null;
            ShopClick("Expand");
            foreach (var v in Shot("49-invest")) yield return v;
            ShopClick("Swap upgrades");
            foreach (var v in Shot("16-equipment")) yield return v;
            ShopClick("Improve Oven");
            foreach (var v in Shot("17-confirm")) yield return v;
            ShopClick("Cancel"); yield return null;
            ShopClick("Swap upgrades"); yield return null;
            ShopClick("Improve Floor");
            foreach (var v in Shot("50-build")) yield return v;
            float west=bakery.WestEdge;
            ShopClick("Buy equipment"); yield return null;
            Need(s.FloorLevel==1 && s.Cash==400 && !s.CanImprove(FitOut.Staff),"Two closing purchases");
            RoundTrip();
            foreach (var v in CheckWing(west,1)) yield return v;
            foreach (var v in Shot("51-new-wing")) yield return v;
            ShopClick("Shop door"); yield return null;
            Need(s.Day==2 && s.Regulars==1 && s.Cash==400 && s.Guests==18,"Day two");
            CheckStations();
            // Drag from a work station to the floor. Neither endpoint is an order.
            var from=(Vector2)lens.WorldToScreenPoint(BakehouseView.Centre(WorkPlace.Display));
            var to=(Vector2)bakery.WindowPoint(.11f,0,2.64f);
            Need(!HitsHud(from) && !HitsHud(to) && Safe.Contains(to),"Floor access covered by UI");
            bakeryInput.Pointer(from,true,false,Safe,HitsHud);
            bakeryInput.Pointer(to,false,false,Safe,HitsHud);
            bakeryInput.Pointer(to,false,true,Safe,HitsHud);
            foreach (var v in ShopWait(150,()=>!owner.Cook.Active)) yield return v;
            Need(owner.Pending==0 && s.InBowl==0 && Mathf.Abs(owner.Cook.Z-2.64f)<.01f &&
                Mathf.Abs(owner.Cook.X-.11f)<.01f,"Dragged onto a station");
            foreach (var v in Shot("26-expanded")) yield return v;
            ShopClick("Recipes");
            yield return null;
            ShopClick("Recipe Pudding");
            foreach (var v in Shot("27-secret")) yield return v;
            ShopClick("Try recipe");
            yield return null;
            foreach (var v in Shot("52-secret-order")) yield return v;
            ShopClick("Buy packs"); yield return null;
            ShopClick("Shop door"); yield return null;
            foreach (var v in Shot("41-clue")) yield return v;
            Need(s.Trial?.Id==Bread.Pudding && !s.Known(Bread.Pudding) &&
                owner.Suggest()==WorkPlace.Milk && hud.ShowsPuddingClue(false),"Lost recipe hint on return");
            RoundTrip();
            ShopClick("Batch");
            yield return null;
            ShopClick("Mix portions");
            foreach (var v in Shot("18-quantity")) yield return v;
            ShopClick("Quantity 1");
            yield return null;
            ShopClick("Close page");
            yield return null;
            Reach(WorkPlace.Milk);
            Reach(WorkPlace.Egg);
            foreach (var v in ShopWait(250,()=>s.InBowl==2)) yield return v;
            foreach (var v in Shot("42-clue-bowl")) yield return v;
            Need(hud.ShowsPuddingClue(true) && owner.Suggest()==WorkPlace.Board &&
                !s.Known(Bread.Pudding),"Revealed hidden menu before kneading");
            Reach(WorkPlace.Board);
            foreach (var v in ShopWait(150,()=>s.Step==BakeStep.Kneading)) yield return v;
            Need(s.Batch.Id==Bread.Pudding && s.Known(Bread.Pudding),"Discovery missing");
            RoundTrip();
            ShopClick("Recipes");
            foreach (var v in Shot("19-discovery")) yield return v;
            ShopClick("Close page");
            yield return null;
            ShopClick("Options");
            foreach (var v in Shot("20-options")) yield return v;
            ShopClick("Help");
            foreach (var v in Shot("28-how-to")) yield return v;
            ShopClick("Close page");
            yield return null;
            var prior=Serialize(owner);
            Need(!hud.Safe.GetComponentsInChildren<Button>().Any(b=>b.name=="Rush"),"Retired mode exposed");
            ShopClick("Resume");
            yield return null;
            Need(managing && !hud.Blocked && prior==Serialize(owner),"Lost the shop on returning");
            foreach (var v in Shot("29-back")) yield return v;
            foreach (var v in ShopWait(70,()=>s.Step==BakeStep.Dough)) yield return v;
            ShopClick("Shop door");
            foreach (var v in ShopWait(150,()=>s.Step==BakeStep.InOven)) yield return v;
            Reach(WorkPlace.Flour);
            foreach (var v in ShopWait(200,()=>s.InBowl==1)) yield return v;
            Need(s.Step==BakeStep.InOven && s.Batch.Id==Bread.Pudding,"Next scoop displaced the baking tray");
            RoundTrip();
            foreach (var v in Shot("30-multitask")) yield return v;
            foreach (var v in FirstSale()) yield return v;
            foreach (var v in InspectChain()) yield return v;
            foreach (var v in InspectExpansion()) yield return v;
            foreach (var v in InspectCafe()) yield return v;
            foreach (var v in InspectManagement()) yield return v;
            foreach (var v in InspectContinuity()) yield return v;
            foreach (var v in InspectJoy()) yield return v;
            foreach (var v in InspectSway()) yield return v;
            foreach (var v in InspectSeason()) yield return v;
            foreach (var v in InspectWait()) yield return v;
            ShopClick("Options");
            yield return null;
            Need(!hud.Safe.GetComponentsInChildren<Button>().Any(b=>b.name=="Rush"),"Retired mode returned");
            ShopClick("Close page");
            yield return null;
            Need(managing && !hud.Blocked && !inside,"Lost management session");
            Need(walkingIn>0 && walkingOut>0,"Missing customer movement");
            Debug.Log($"Bakery traffic {Screen.width} arrival={walkingIn} departure={walkingOut} error={guestAngle:F2}");
            Need(storeViews==ExpectedShopFrames && inkFrames==storeViews && shopSteps>0 && Acceptance.Readable(storeContrast),
                "Incomplete bakery review");
            Debug.Log($"Bakery store {Screen.width} complete shots={storeViews} visits={served} sales={sales} profit={profit} " +
                $"angles={shopAngle:F2} moving={shopSteps} minTouch={shopMinTouch:F2} minText={shopMinText:F2} contrast={storeContrast:F2}");
            inStoreCheck=false;
        }

        IEnumerable<string> FirstSale()
        {
            // Follow only the primary purchase and baking prompts from a blank save.
            // Real taps, transit and shop clock; no fixture funding or instant dough.
            InspectShop(new ShopBook());
            yield return null;
            var s=owner.Store;
            foreach (var v in ShopWait(150,()=>InLine(0,1))) yield return v;
            // The renderer has to have seen them once.
            yield return null; yield return null;
            NeedLine(0,1);
            ShopClick("Shop door");
            foreach (var v in Shot("73-first-basket")) yield return v;
            ShopClick("Buy packs"); yield return null;
            Need(s.Cash==305 && s.Packs(Bread.Loaf)==3 && s.Packs(Bread.Croissant)==3 &&
                s.Elapsed==0 && s.Materials==0,"Morning suggestion");
            ShopClick("Shop door"); yield return null;
            ShopClick("Shop door");
            Need(owner.Pending==3 && s.InBowl==0 && s.Materials==0,"No instant production");
            foreach (var v in ShopWait(480,()=>s.Step==BakeStep.InOven)) yield return v;
            Need(s.Materials==75 && s.Oven(0).duration==6000,"First tray cost or timing");
            foreach (var v in ShopWait(84)) yield return v;
            foreach (var v in Shot("74-next-tray")) yield return v;
            NeedLine(1,2);
            ShopClick("Shop door");
            Need(owner.Pending==3 && owner.Plan.Matches(BakeryMenu.Get(Bread.Croissant).Ingredients),
                "Second tray was not staged");
            foreach(var v in ShopWait(110,()=>s.Step==BakeStep.Ready)) yield return v;
            foreach(var v in Shot("75-fresh")) yield return v;
            ShopClick("Shop door");
            foreach(var v in ShopWait(220,()=>s.Served==1)) yield return v;
            foreach(var v in ShopWait(8)) yield return v;
            Need(s.Elapsed<30000 && s.Sales==69 && s.Premium==14 && s.Materials==75 &&
                s.Cash==374 && s.InBowl==3 && s.MixResult.Id==Bread.Croissant,"First receipt");
            RoundTrip();
            foreach(var v in Shot("76-first-sale")) yield return v;
            Debug.Log($"Bakery opening sale {Screen.width} taps=6 ms={s.Elapsed} amount={s.LastPrice} cash={s.Cash}");
        }

        // Purchases happen on the same receipt screen the owner sees, including the
        // locked prerequisites and the exact next-day kitchen. No change to player prefs.
        void InspectShop(ShopBook book)
        {
            Need(isolated,"Inspection requires a temporary player");
            Need(BakeryBusiness.TryRestore(book,out var store),"Invalid inspection save");
            owner=new ShopRun(store);
            hud.InspectBusiness(owner);
            TickBakery(0);
            RoundTrip();
        }

        IEnumerable<string> CheckWing(float start,int level)
        {
            float width=ShopFloor.WingWidth;
            float last=bakery.WestEdge;
            foreach(var v in ShopWait(13)) yield return v;
            float middle=bakery.WestEdge;
            foreach(var v in ShopWait(19)) yield return v;
            float end=bakery.WestEdge;
            Need(start<=last && last<=middle && middle<=end && Mathf.Abs(end-start-width)<.001f &&
                Mathf.Abs(bakery.AddedWidth-width*level)<.001f &&
                Mathf.Abs(owner.Cook.WestWall-ShopFloor.Left+width*level)<.001f &&
                owner.Store.Elapsed==BakeryBusiness.ServiceMs,"Floor and walking bounds disagree");
            Debug.Log($"Bakery extension {Screen.width} level={level} wall={start:F2}/{middle:F2}/{end:F2} walk={ShopFloor.Right-owner.Cook.WestWall:F2}");
        }

        IEnumerable<string> InspectChain()
        {
            // Six separate closing opportunities. Money and ownership persist between them.
            var book=new ShopBook { day=8, floor=1, cash=6400, opening=6400,
                hours=ShopHours.Closed, elapsed=BakeryBusiness.ServiceMs };
            InspectShop(book);
            yield return null;
            var s=owner.Store;
            foreach (var item in new[] { FitOut.Staff,FitOut.Branch,FitOut.Floor,FitOut.Staff,FitOut.Branch,FitOut.Oven })
            {
                int level=s.Level(item),cost=s.UpgradePrice(item),cash=s.Cash;
                ShopClick("Expand"); yield return null;
                if (item==FitOut.Oven) { ShopClick("Swap upgrades"); yield return null; }
                ShopClick("Improve "+item); yield return null;
                if (item==FitOut.Staff && level==0) foreach(var v in Shot("53-hire")) yield return v;
                if (item==FitOut.Branch && level==0) foreach(var v in Shot("54-kiosk")) yield return v;
                float west=bakery.WestEdge;
                ShopClick("Buy equipment"); yield return null;
                if (item==FitOut.Floor) foreach(var v in CheckWing(west,2)) yield return v;
                Need(s.Level(item)==level+1 && s.Cash==cash-cost && s.Expanded,"Refit not charged once "+item);
                RoundTrip();
                if (item==FitOut.Branch)
                {
                    Need(hud.OnStreet,"New address not visible");
                    foreach(var v in Shot(level==0 ? "55-two-sites" : "56-three-sites")) yield return v;
                    ShopClick("Network home"); yield return null;
                }
                if (item==FitOut.Floor) foreach(var v in Shot("57-depot")) yield return v;
                if (item==FitOut.Staff)
                    foreach(var v in Shot(level==0 ? "58-clerk" : "59-team")) yield return v;
                if (item==FitOut.Oven) foreach(var v in Shot("60-ovens")) yield return v;
                ShopClick("Shop door"); yield return null;
                CheckStations();
                Need(s.Hours==ShopHours.Preparing && s.Elapsed==0,"Missing next day");
                if (item==FitOut.Oven) break;
                // Isolate a day's refit delta without changing the live countdown.
                int[] order=new int[BakeryMenu.Slots];
                order[(int)Bread.Loaf]=1;
                if (!s.CanOpen) Need(s.Buy(order),"Need morning supplies");
                Need(s.Open(),"Cannot start next day");
                s.Advance(BakeryBusiness.ServiceMs-1);
                ShopStep(); yield return null;
                Need(s.Hours==ShopHours.Closed,"No investment window");
            }
            Need(s.FloorLevel==2 && s.Staff==2 && s.Branches==2 && s.OvenCount==2,"Growth missing");
            Reach(WorkPlace.Dispatch);
            foreach(var v in ShopWait(400,()=>hud.Blocked)) yield return v;
            Need(owner.Cook.X<ShopFloor.Left-ShopFloor.WingWidth && hud.OnStreet,"Cannot use the new aisle");
            foreach(var v in Shot("61-dispatch")) yield return v;
            ShopClick("Close page"); yield return null;
            foreach(var v in ShopWait(15)) yield return v;
            foreach(var v in Shot("62-walk-west")) yield return v;
            Reach(WorkPlace.Stockroom);
            foreach(var v in ShopWait(180,()=>hud.Blocked)) yield return v;
            foreach(var v in Shot("63-supplies")) yield return v;
            ShopClick("Close page"); yield return null;
            // Exercise the owner's actual morning controls. No injected hot oven.
            var basket=new int[BakeryMenu.Slots];
            // The only loaf kit was bought five trading days ago. Its flour
            // and starter have expired. Buy three fresh portions for the same
            // 6-loaf / 225G allocation and check the preview spends nothing.
            Need(s.TotalPacks==0 && s.PantryValue==0,"Fifth close failed to retire the loaf kit");
            basket[(int)Bread.Loaf]=3;
            basket[(int)Bread.Cheese]=3;
            Need(s.Promote(Bread.Loaf) && s.Buy(basket) && s.CanPlanTrays,"Twin oven ingredients");
            foreach(var v in ShopWait(15)) yield return v;
            foreach(var v in Shot("77-morning-ovens")) yield return v;
            int till=s.Cash;
            ShopClick("Plan trays"); yield return null;
            ShopClick("Less tray 0"); yield return null;
            ShopClick("Switch tray 1"); yield return null;
            foreach(var v in Shot("78-split-order")) yield return v;
            ShopClick("Close page"); yield return null;
            Need(s.Elapsed==0 && s.Cash==till && s.TotalPacks==6 && s.Materials==0 &&
                s.InProgress==0,"Preview consumed the order");
            ShopClick("Plan trays"); yield return null;
            ShopClick("Switch tray 0"); yield return null;
            ShopClick("Switch tray 1"); yield return null;
            foreach(var v in Shot("79-plan-ovens")) yield return v;
            ShopClick("Less tray 1"); yield return null;
            ShopClick("More tray 1"); yield return null;
            ShopClick("Bake both"); yield return null;
            Need(s.Hours==ShopHours.Open && s.Elapsed==0 && s.Cash==till && s.TotalPacks==0 &&
                s.Materials==225 && s.Oven(0).bread==Bread.Loaf && s.Oven(0).left==6000 &&
                s.Oven(1).bread==Bread.Cheese && s.Oven(1).left==10000,"Wrong opening allocation");
            foreach(var v in Shot("80-first-trays")) yield return v;
            RoundTrip();
            // Restore the real twin bake just as after a phone interruption.
            InspectShop(s.Snapshot());
            s=owner.Store;
            foreach(var v in ShopWait(75)) yield return v;
            foreach(var v in Shot("64-twin-bake")) yield return v;
            foreach(var v in ShopWait(110,()=>s.Oven(0).Golden)) yield return v;
            Need(s.Elapsed==6000 && s.Oven(1).left==4000,"Ovens did not bake concurrently");
            Debug.Log($"Bakery twin {Screen.width} overlap={s.Elapsed} next={s.Oven(1).left} bill={s.Materials}");
            foreach(var v in Shot("65-first-bell")) yield return v;
            foreach(var v in ShopWait(100)) yield return v;
            Need(!s.Delivery.Empty && s.Oven(0).Empty && !s.Oven(1).Empty,"No assistant");
            RoundTrip();
            foreach(var v in Shot("66-helper")) yield return v;
            foreach(var v in ShopWait(72,()=>s.ClerkSales==1)) yield return v;
            Need(s.AssistantBatches==1 && s.Stock(Bread.Loaf)==2,"Clerk did not sell physical bread");
            foreach(var v in Shot("67-crew-sale")) yield return v;
            foreach(var v in ShopWait(80,()=>s.Oven(1).Golden)) yield return v;
            foreach(var v in Shot("68-second-bell")) yield return v;
            ShopClick("Oven 1");
            foreach(var v in ShopWait(200,()=>s.GoldenStock(Bread.Cheese)==3)) yield return v;
            ShopClick("Stockroom");
            foreach(var v in Shot("69-route")) yield return v;
            int before=s.Cash;
            ShopClick("Ship 0"); yield return null;
            ShopClick("Ship 1"); yield return null;
            Need(s.Shipped==2 && s.Cash==before+246 && s.BranchIncome==246 &&
                s.Stock(Bread.Loaf)==1 && s.GoldenStock(Bread.Cheese)==2,"Incorrect branch settlement");
            RoundTrip();
            foreach(var v in Shot("70-branches")) yield return v;
            ShopClick("Close page"); yield return null;
            Debug.Log($"Bakery growth {Screen.width} floor={s.FloorLevel} staff={s.Staff} branches={s.Branches} ovens={s.OvenCount} shipped={s.Shipped} revenue={s.BranchIncome}");
        }

        // Exercise all nine recipes and the longest labels. Bake the promoted
        // cake last so that the waiting buyer cannot empty the case before capture.
        IEnumerable<string> InspectExpansion()
        {
            InspectShop(new ShopBook { day=107, cash=26000, opening=26000, regulars=4,
                equipment=7, floor=2, staff=2, branches=2 });
            var s=owner.Store;
            foreach(var r in BakeryMenu.All)
            {
                if (!s.Available(r.Id)) Need(s.Learn(r.Id),"Training blocked "+r.Id);
                if (r.Hidden) Need(s.FollowHint(r.Id),"Trial blocked "+r.Id);
                int[] packs=new int[BakeryMenu.Slots];
                packs[(int)r.Id]=r.Id==Bread.Cheese || r.Id==Bread.Cake ? 2 : 1;
                Need(s.Buy(packs),"Late supply blocked "+r.Id);
            }
            Need(s.Promote(Bread.Cake) && s.Request(0)==Bread.Cake && s.Open(),"Set the bakery sign");
            foreach(var r in BakeryMenu.All.OrderBy(item=>item.Id==Bread.Cake))
            {
                if (r.Hidden) Need(s.FollowHint(r.Id),"Missing clue "+r.Id);
                for(int i=0;i<3;i++)
                {
                    var type=(Ingredient)i;
                    for(int n=ShopRun.Measure(r.Ingredients,type);n>0;n--) Need(s.Add(type),"Missing late ingredient");
                }
                Need(s.SetPortions(r.Id==Bread.Cheese ? 2 : 1) && s.Knead(),"Late order blocked "+r.Id);
                s.Advance(BakeryBusiness.KneadTime);
                Need(s.UseOven(),"Late oven blocked");
                s.Advance(s.BatchTime);
                Need(s.UseOven() && s.Display(),"Late display blocked "+r.Id);
            }
            Need(s.OnDisplay==10 && s.Mark(Bread.Cake),"Unusable showcase");
            owner=new ShopRun(s);
            hud.InspectBusiness(owner);
            TickBakery(0);
            RoundTrip();
            foreach(var v in ShopWait(9)) yield return v;
            foreach (var v in Shot("32-full-case")) yield return v;
            ShopClick("Ledger");
            foreach (var v in Shot("33-first-page")) yield return v;
            ShopClick("More loaves");
            foreach (var v in Shot("34-second-page")) yield return v;
            ShopClick("More loaves");
            foreach(var v in Shot("71-last-page")) yield return v;
            ShopClick("More loaves"); yield return null;
            ShopClick("More loaves"); yield return null;
            ShopClick("Details Cake");
            foreach (var v in Shot("35-cake")) yield return v;
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Batch");
            foreach (var v in Shot("36-capacity")) yield return v;
            ShopClick("Close page");
            yield return null;
            ShopClick("Recipes");
            foreach (var v in Shot("37-full-book")) yield return v;
            ShopClick("Close page");
            yield return null;

            foreach (var v in ShopWait(145,()=>s.Served==1)) yield return v;
            Need(s.OnDisplay==9 && s.Pinned.Id==Bread.Cake,"Cake did not free a space");
            int paid=s.Materials;
            foreach (var v in Shot("39-measure")) yield return v;
            foreach (var v in HoldBin(WorkPlace.Flour,true)) yield return v;
            Need(owner.Pending==4,"Flour did not measure four");
            foreach (var v in HoldBin(WorkPlace.Milk,false)) yield return v;
            foreach (var v in HoldBin(WorkPlace.Egg,true)) yield return v;
            Need(owner.Pending==10 && s.InBowl==0 && owner.Plan.Matches(s.Pinned.Ingredients),
                "A long press must only plan that ingredient");
            foreach (var v in ShopWait(400,()=>s.InBowl==10)) yield return v;
            Need(s.MixResult.Id==Bread.Cake && paid==s.Materials,"Wrong cake amount or charged before kneading");
            RoundTrip();
            foreach (var v in Shot("40-measured")) yield return v;
            ShopClick("Stockroom");
            foreach(var v in Shot("72-full-network")) yield return v;
            ShopClick("Close page"); yield return null;
        }

        // Drive a real pointer down and up on both the tray and the 3D counter.
        // Leave the shop clock stopped so late-game sales cannot race this input check.
        IEnumerable<string> HoldBin(WorkPlace place,bool tray)
        {
            var button=tray ? hud.Safe.GetComponentsInChildren<PantryButton>().Single(b=>b.name=="Bin "+place) : null;
            Vector2 point=tray ? BoundsOf(button).center : (Vector2)lens.WorldToScreenPoint(BakehouseView.Centre(place));
            var press=new PointerEventData(EventSystem.current) { position=point };
            if (tray)
            {
                var hits=new List<RaycastResult>();
                EventSystem.current.RaycastAll(press,hits);
                Need(hits.Count>0 && hits[0].gameObject==button.gameObject,"Covered ingredient "+place);
                ExecuteEvents.Execute(button.gameObject,press,ExecuteEvents.pointerDownHandler);
            }
            else bakeryInput.Pointer(point,true,false,Safe,HitsHud);
            float began=Time.unscaledTime;
            while (Time.unscaledTime-began<PantryButton.HoldSeconds+.04f) yield return null;
            if (tray)
            {
                ExecuteEvents.Execute(button.gameObject,press,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(button.gameObject,press,ExecuteEvents.pointerClickHandler);
            }
            else bakeryInput.Pointer(point,false,true,Safe,HitsHud);
        }

        Color32[] printed;
        Text[] letters;
        string inkPage;
        static double Relative(Color32 c)
        {
            double Linear(byte n)
            {
                double v=n/255.0;
                return v<=.04045 ? v/12.92 : Math.Pow((v+.055)/1.055,2.4);
            }
            return .2126*Linear(c.r)+.7152*Linear(c.g)+.0722*Linear(c.b);
        }

        // Read the actual paper behind each glyph on a second frame with the same
        // time and camera. The anti-aliased edge is not the intended foreground colour.
        void CheckInk(Color32[] desk)
        {
            double lowest=double.PositiveInfinity;
            string at="";
            foreach (var label in letters)
            {
                label.enabled=true;
                if (label.text.Length==0) continue;
                var box=BoundsOf(label);
                double front=Relative(label.color);
                int changed=0;
                for (int y=Mathf.FloorToInt(box.yMin);y<Mathf.CeilToInt(box.yMax);y++)
                for (int x=Mathf.FloorToInt(box.xMin);x<Mathf.CeilToInt(box.xMax);x++)
                {
                    int i=y*Screen.width+x;
                    var p=printed[i];
                    var b=desk[i];
                    if (Math.Abs(p.r-b.r)+Math.Abs(p.g-b.g)+Math.Abs(p.b-b.b)<32) continue;
                    changed++;
                    double back=Relative(b);
                    double ratio=(Math.Max(front,back)+.05)/(Math.Min(front,back)+.05);
                    if (ratio<lowest) { lowest=ratio; at=label.text+" at "+x+","+y; }
                }
                Need(changed>0,"Invisible text "+label.text+" on "+inkPage);
            }
            printed=null;
            inkFrames++;
            storeContrast=Math.Min(storeContrast,lowest);
            Debug.Log($"Bakery store {Screen.width} {inkPage} contrast={lowest:F2} glyph={at.Replace('\n',' ')}");
            Need(!double.IsInfinity(lowest) && Acceptance.Readable(lowest),$"Text contrast {inkPage} {at} {lowest:F3}");
        }

        void StoreShot(string label)
        {
            if (!recordStore && label==null) return;
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            if (label==BlankFrame) { CheckInk(frame.GetPixels32()); return; }
            if (recordStore)
                File.WriteAllBytes(Path.Combine(captures,"service",$"f{storeFrame++:D5}.jpg"),frame.EncodeToJPG(94));
            if (label==null) return;
            if (recordStore) Debug.Log($"Bakery clip {label} {storeFrame-1}");
            File.WriteAllBytes(Path.Combine(captures,"bakery",label+".png"),frame.EncodeToPNG());
            // Small enough to be printed into the build log (Tools/CI/check_player.sh).
            File.WriteAllBytes(Path.Combine(captures,"review",label+".jpg"),frame.EncodeToJPG(88));
            printed=frame.GetPixels32();
            Need(printed.Count(c=>c.r>248 && c.b>248 && c.g<10)<=Acceptance.MaxMissingShaderPixels,"Missing shop shader "+label);
            Need(printed.Where((c,i)=>i%149==0).Select(c=>c.r).Distinct().Count()>=Acceptance.MinRedLevels,"Blank shop "+label);
            CheckLayout();
            CheckMarketSpacing();
            if (!hud.Blocked)
            {
                CheckStations();
                var feet=lens.WorldToScreenPoint(bakery.Baker.position);
                var chest=lens.WorldToScreenPoint(bakery.Baker.position+Vector3.up*.54f);
                Need(Safe.Contains(feet) && Safe.Contains(chest) && !HitsHud(feet) && !HitsHud(chest),
                    "Cook hidden by controls on "+label);
            }
            shopMinTouch=minTouch;
            shopMinText=minText1080;
            inkPage=label;
            letters=hud.Safe.GetComponentsInChildren<Text>();
            foreach (var t in letters) t.enabled=false;
            storeViews++;
        }
    }
}
#endif
