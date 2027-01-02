#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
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
        internal bool ClearTrayLabels()
        {
            // Each ingredient and its number use the same button and centre
            // anchor. Check the full glyph box, including the top of the ones.
            for (int i=0;i<ratios.Length;i++)
                if (supplies[i].rectTransform.offsetMin.y<=ratios[i].rectTransform.offsetMax.y) return false;
            return true;
        }

        internal bool ShowsPuddingClue(bool filled)
        {
            string ratio=filled ? "1/1" : "0/1";
            return recipeLabel.text=="숨은 조합" && breadImage.sprite==art.Tool("star") &&
                ratios[0].text=="0" && ratios[1].text==ratio && ratios[2].text==ratio &&
                !guidance.text.Contains(Recipe.Get(Bread.Pudding).Name);
        }
    }

    // Check live service first, then replay the legacy film and challenge fixtures.
    public sealed partial class WorkshopEntry
    {
        bool inStoreCheck;
        bool recordStore;
        int storeFrame, storeViews, shopSteps, inkFrames, returnInk;
        float shopAngle, guestAngle, shopMinTouch, shopMinText;
        int walkingIn, walkingOut, movingUp;
        ShopRun tracedShop;
        double storeContrast = double.PositiveInfinity;
        const string BlankFrame = "measure paper";

        void Reach(WorkPlace place)
        {
            Vector2 pixel = lens.WorldToScreenPoint(BakehouseView.Centre(place));
            Need(Safe.Contains(pixel) && !HitsHud(pixel) && CounterAt(pixel)==place,"Unreachable shop prop "+place);
            int before=owner.Pending;
            bakeryInput.Pointer(pixel,true,false,Safe,HitsHud);
            bakeryInput.Pointer(pixel,false,true,Safe,HitsHud);
            Need(owner.Pending==before+1,$"Tap on {place} dropped in {owner.Store.Step}");
        }

        void ShopStep()
        {
            var cook=owner.Cook;
            var start=bakery.Baker.position;
            float x=cook.X, z=cook.Z;
            // Everyone on the shop floor, not only the guest at the till.
            var stood=new Vector3?[bakery.Looks];
            for (int i=0; i<stood.Length; i++)
                if (bakery.Shopper(i).gameObject.activeSelf) stood[i]=bakery.Shopper(i).position;
            bool sameShop=tracedShop==owner; // A new fixture puts its guests elsewhere.
            tracedShop=owner;
            TickBakery(Step);
            for (int i=0; sameShop && i<stood.Length; i++)
            {
                var guest=bakery.Shopper(i);
                if (stood[i]==null || !guest.gameObject.activeSelf) continue;
                Vector3 stride=guest.position-stood[i].Value;
                stride.y=0;
                if (stride.sqrMagnitude<=0) continue;
                float angle=Vector3.Angle(stride,guest.forward);
                Need(Acceptance.HeadingMatches(angle),$"Customer heading off by {angle:F2}");
                guestAngle=Mathf.Max(guestAngle,angle);
                if (guest==bakery.Visitor && owner.Store.Customer==BuyerStep.Leaving) walkingOut++;
                else if (stride.z>0) walkingIn++;
                else movingUp++;
            }
            Vector3 travel=bakery.Baker.position-start;
            travel.y=0;
            Need(ShopFloor.Inside(cook.X,cook.Z) && ShopFloor.Clear(x,z,cook.X,cook.Z),"Walked through island");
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

        // The actionable price and the loaf must live on the same
        // moving face, including the smaller, secondary offer.
        void CheckSaleRead(string id,string expected,bool different)
        {
            var key=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name==id);
            var talk=hud.Safe.GetComponentInChildren<CounterDialogue>();
            var art=talk.GetComponentsInChildren<Image>().Single(i=>i.name=="Order picture");
            var before=art.sprite;
            var ticket=owner.Store.Choices;
            var e=new PointerEventData(EventSystem.current) {
                position=BoundsOf(key).center,eligibleForClick=true,pointerId=92
            };
            key.OnPointerDown(e);
            key.Release(e,PantryButton.HoldSeconds);
            key.OnPointerClick(e);
            Need(talk.Reading && !e.eligibleForClick &&
                talk.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith(expected)) &&
                (art.sprite!=before)==different && owner.Store.StillWaiting(ticket),
                "Hold changed order or failed to show the selected loaf "+id);
            CheckOrderInk();
            RevealOrder();
            Need(!talk.Reading && art.sprite==before && Says("꾹 누르면 판매 후 재고가 보여요") &&
                owner.Store.StillWaiting(ticket),"Did not recover from reading "+id);
        }

        void CheckSaleOption(string id,string title,string action)
        {
            var key=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name==id);
            var face=key.GetComponent<PaperSurface>().Face;
            var picture=face.GetComponentsInChildren<Image>().Single(v=>v.name=="Sale picture");
            var lines=face.GetComponentsInChildren<Text>();
            var first=lines.Single(t=>t.text==title);
            var second=lines.Single(t=>t.text==action);
            Canvas.ForceUpdateCanvases();
            var icon=BoundsOf(picture);
            var top=BoundsOf(first);
            var bottom=BoundsOf(second);
            Need(key.interactable && picture.sprite && icon.width>=BakeryTheme.KeyArtPoints*hud.PixelDensity &&
                icon.xMax<top.xMin && Mathf.Abs(top.xMin-bottom.xMin)<1 && top.yMin>=bottom.yMax-1 &&
                lines.Length==2,"Sale outside key "+id);
        }

        void RevealOrder()
        {
            var talk=hud.Safe.GetComponentInChildren<CounterDialogue>();
            if (talk)
            {
                // First tap reveals both lines without accepting the offer.
                var customer=owner.Store.Customer;
                var tap=new PointerEventData(EventSystem.current) { position=BoundsOf(talk).center, eligibleForClick=true };
                ExecuteEvents.Execute(talk.gameObject,tap,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(talk.gameObject,tap,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(talk.gameObject,tap,ExecuteEvents.pointerClickHandler);
                Need(hud.Blocked && talk.gameObject.activeInHierarchy && owner.Store.Customer==customer &&
                    talk.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("예산") && t.text.Contains("판매가")),
                    "First tap did not reveal the order");
            }
        }

        IEnumerable<string> Shot(string label)
        {
            RevealOrder();
            yield return label;
            yield return BlankFrame;
        }

        void RoundTrip()
        {
            string raw=Serialize(owner);
            var resumed=ReadShop(raw,out bool future);
            Need(!future && resumed!=null,"Rejected bakery save on "+owner.Store.Step);
            // Keep the byte-for-byte check. Report which part changed without including save data.
            Need(JsonUtility.ToJson(resumed.Store.Snapshot())==JsonUtility.ToJson(owner.Store.Snapshot()),
                "Ledger changed on "+owner.Store.Step);
            Need(Serialize(resumed)==raw,"Baker pose changed on "+owner.Store.Step+
                $" ({owner.Cook.X:R},{owner.Cook.Z:R},{owner.Cook.Yaw:R})"+
                $" to ({resumed.Cook.X:R},{resumed.Cook.Z:R},{resumed.Cook.Yaw:R})");
        }

        // Real player JSON, clock injected only at the checkpoint and return boundary.
        void ReopenShop(int seconds)
        {
            const long utc=1700000000;
            long start=Math.Max(utc,owner.Store.SavedUtc);
            owner.Checkpoint(start);
            owner=ReadShop(Serialize(owner),out _);
            Need(owner!=null && owner.ResumeShop(start+seconds),"Missing return receipt");
            owner.Checkpoint(start+seconds);
            int cash=owner.Store.Cash;
            owner=ReadShop(Serialize(owner),out _);
            Need(owner!=null && !owner.ResumeShop(start+seconds) && owner.Store.Cash==cash &&
                owner.Store.ReturnSlip.Pending,"Replayed or lost a posted sale");
            hud.InspectBusiness(owner);
            TickBakery(0);
        }

        IEnumerable<string> InspectMissions()
        {
            int before=owner.Store.Cash, progress=owner.Store.Mission.Progress;
            ReopenShop(1800);
            var s=owner.Store;
            var receipt=s.ReturnSlip;
            Need(receipt.Automatic && receipt.sold>0 && receipt.Net==s.Cash-before &&
                s.Mission.Progress==progress && hud.Blocked,"Incorrect offline sales");
            foreach (var v in Shot("return-summary")) yield return v;
            ShopClick("Continue service");
            Need(!s.ReturnSlip.Pending && !hud.Blocked,"Return receipt did not dismiss");
            foreach (var v in Shot("return-floor")) yield return v;
            ShopClick("Mission");
            foreach (var v in Shot("return-mission")) yield return v;
            ShopClick("Close page");
            for (int i=0;i<6000 && !s.Mission.Ready;i++) TickBakery(.05f);
            var task=s.Mission;
            Need(task.Ready,"First live mission never completed");
            yield return null;
            ShopClick("Mission");
            foreach (var v in Shot("return-ready")) yield return v;
            before=s.Cash;
            ShopClick("Claim mission");
            Need(s.Cash==before+task.Reward && !s.ClaimMission(task.Id) &&
                s.Mission.Id==task.Id+1 && s.Mission.Progress==0,"Goal reward applied incorrectly");
            RoundTrip();
            foreach (var v in Shot("return-next")) yield return v;
            ShopClick("Back to shop");
            Need(!hud.Blocked,"New goal blocked the shop");
            yield return null;

            // After a long absence, the advice should open the exact bread that
            // lost a sale. The price page must return to service, never the receipt.
            ReopenShop(12*3600);
            var longStay=owner.Store.ReturnSlip;
            Need(longStay.Capped && longStay.overBudget!=Bread.None,"Missing price advice");
            foreach (var v in Shot("return-capped")) yield return v;
            ShopClick("Return action");
            yield return null;
            ShopClick("Price -1");
            Need(owner.Store.PriceLevel(longStay.overBudget)==-1,"Changed another loaf's price");
            yield return uiReview ? "ui-discount" : null;
            ShopClick("Close page");
            Need(!hud.Blocked && !owner.Store.ReturnSlip.Pending,"Price edit reopened the receipt");
            yield return null;
        }

        IEnumerable<string> InspectEmptyWallet()
        {
            // Long menu names at the ten-slot limit, with no cash for even one batch.
            var fixture=new ShopBook { day=12, equipment=7, cash=0, opening=0,
                unlocked=(1<<(int)Bread.Donut)|(1<<(int)Bread.Cake) };
            Need(BakeryBusiness.TryRestore(fixture,out var s),"Invalid upgraded store");
            s.StartService();
            s.SetGoal(Bread.Cheese,0);
            s.SetGoal(Bread.Croissant,0);
            s.SetGoal(Bread.Donut,10);
            s.SetGoal(Bread.Cake,10);
            owner=new ShopRun(s);
            owner.Automate(true);
            ReopenShop(300);
            Need(owner.Store.Sample && owner.Store.ReturnSlip.costs==0,"Spent an offline sample");
            Need(hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("초코 도넛 10개") &&
                t.text.Contains("딸기 케이크 10개")),"Missing itemized shortages");
            foreach (var v in Shot("return-funds")) yield return v;
            ShopClick("Continue service");
            yield return null;
            ShopClick("Ledger");
            yield return null;
            ShopClick("Small goals");
            Need(owner.Store.Mission.Target==10 && owner.Store.Mission.Reward==9,"Wrong equipped goal");
            foreach (var v in Shot("return-equipped")) yield return v;
            ShopClick("Back to shop");
            yield return null;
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

        void CheckStations()
        {
            for (var place=WorkPlace.Flour;place<=WorkPlace.Display;place++) CheckStation(place);
        }

        void CheckStation(WorkPlace place)
        {
            // Include the centre, all four corners and the edge midpoints.
            float half=art.theme.touch*hud.PixelDensity*.5f;
            Vector2 centre=lens.WorldToScreenPoint(BakehouseView.Centre(place));
            for(int x=-1;x<=1;x++)
            for(int y=-1;y<=1;y++)
            {
                Vector2 test=centre+new Vector2(x,y)*half;
                Need(Safe.Contains(test) && !HitsHud(test) && CounterAt(test)==place,
                    $"Station {place} has no {2*half}px hit area at {test} by "+
                    (touchHits.Count==0 ? CounterAt(test).ToString() : touchHits[0].gameObject.name));
            }
        }

        IEnumerable<string> TradingDay()
        {
            inStoreCheck=true;
            Need(owner.Store.Continuous && owner.Store.Customer==BuyerStep.Entering,"Expected live service");
            if (uiReview)
            {
                hud.MainStore(true);
                yield return "ui-read-only";
                ShopClick("Play temporarily");
                yield return "ui-guest";
                hud.MainStore(false);
                TickBakery(0);
                yield return "ui-start";

                ShopClick("Ledger");
                yield return null;
                ShopClick("Ledger today");
                yield return "ui-live-ledger";
                ShopClick("Close page");
                yield return null;
                ShopClick("Ledger");
                yield return null;
                ShopClick("Profit today");
                yield return "ui-live-profit";
                ShopClick("Close page");
                yield return null;
                ShopClick("Growth");
                Need(Says("120 · 80 부족") && hud.Safe.GetComponentsInChildren<Button>().Any(b=>b.name=="Grow Floor" && b.interactable),
                    "Expansion quote must show what is missing and still open");
                yield return "ui-growth-locked";
                ShopClick("Grow Branch");
                yield return null;
                Need(Says("먼저 매장을 넓혀요."),"A new shop must see the first reachable project");
                ShopClick("Required estimate");
                yield return null;
                const string income="오늘 4개 팔면 예상 이익 +26골드";
                Need(Says("달력에 표시") && Says(income),"Expected the reachable quote and the opening board margin");
                foreach (var ignored in InspectPress("Confirm growth",null,false))
                {
                    Need(Says("80골드 더 모아 주세요.") && !Says(income) &&
                        hud.Safe.GetComponentsInChildren<Text>().Count(t=>t.text=="매장 증축")==2,
                        "A blocked payment must explain the gap without hiding the project title");
                    yield return null;
                }
                Need(Says(income) && owner.Store.Cash==40,"Cancelling the touch must restore the same estimate");
                ShopClick("Track expansion");
                yield return null;
                Need(owner.Store.TrackedProject==FitOut.Floor && Says("목표 해제") &&
                    owner.Store.Cash==40 && !owner.Store.Expanded,"Tracking an estimate spent or built something");
                RoundTrip();
                ShopClick("Track expansion");
                yield return null;
                Need(!owner.Store.TrackedProject.HasValue && owner.Store.Cash==40,"Could not remove the goal");
                ShopClick("Keep shop");
                yield return null;
                Need(Says("먼저 매장을 넓혀요."),"A prerequisite lost the outlet estimate");
                ShopClick("Close page");
                yield return null;
                Need(hud.ActivePage=="Growth","An outlet estimate lost the growth page");
                ShopClick("Close page");
                yield return null;
            }
            // Each page creates fresh graphics. Let the canvas render before the next raycast.
            ShopClick("Ledger");
            yield return "live-policy";
            ShopClick("Automation");
            yield return uiReview ? "ui-automatic" : null;
            ShopClick("Targets");
            yield return uiReview ? "ui-live-menu" : null;
            ShopClick("Recipe Cheese");
            yield return null;
            ShopClick("Goal");
            yield return null;
            ShopClick("More loaves");
            yield return null;
            ShopClick("Set target");
            Need(Says("보충 목표 3→4개") && Says("보충 목표 4개") && Says("치즈빵"),
                "Missing change in stock while returning to the recipe");
            yield return "live-target";
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            Need(!hud.Blocked && owner.Store.Automatic && owner.Store.Goal(Bread.Cheese)==4,"Policy controls failed");
            TickBakery(.05f);
            yield return "live-refill";
            Need(GateSays("자동 설정"),"A service key could disable the shop");
            ShopClick("Shop door");
            yield return null;
            Need(hud.ActivePage=="Policy" && owner.Store.Automatic && owner.Current==WorkPlace.Board &&
                owner.Store.Materials==0,"Opening the policy broke a live trip");
            ShopClick("Automation");
            yield return null;
            ShopClick("Close page");
            yield return null;
            for (int i=0;i<40;i++) TickBakery(.05f);
            Need(!owner.Store.Automatic && owner.Pending==0 && owner.Store.Materials==0,
                "Stopping an automatic trip must keep the board idle");
            RoundTrip();
            ReopenShop(300);
            Need(!owner.Store.ReturnSlip.Automatic && owner.Store.Cash==40,"Offline work while disabled");
            foreach (var v in Shot("return-off")) yield return v;
            ShopClick("Close page");
            Need(!hud.Blocked && !owner.Store.ReturnSlip.Pending,"Return close failed");
            yield return null;
            ReopenShop(30);
            yield return null;
            ShopClick("Return action");
            Need(!owner.Store.ReturnSlip.Pending,"Auto settings left the receipt unread");
            yield return null;
            ShopClick("Automation");
            yield return null;
            ShopClick("Close page");
            yield return null;
            for (int i=0;i<600 && owner.Store.Sales==0;i++) TickBakery(.05f);
            Need(owner.Store.Sales==10,"No automatic cheese sale");
            RoundTrip();
            yield return "live-sale";
            foreach (var v in InspectLine()) yield return v;
            foreach (var v in InspectMissions()) yield return v;
            foreach (var v in InspectEmptyWallet()) yield return v;
            foreach (var v in InspectVillage()) yield return v;
            foreach (var v in InspectGrowth()) yield return v;
            foreach (var v in InspectPreparation()) yield return v;
            if (uiReview) foreach (var v in InspectTrading()) yield return v;

            // Keep the original manual day and all its reference shots reproducible.
            owner=new ShopRun(new BakeryBusiness());
            hud.InspectBusiness(owner);
            shopTime=shopPartial=0;
            TickBakery(0);
            recordStore=Environment.GetEnvironmentVariable("BAKERY_STORE_FILM")=="1";
            Directory.CreateDirectory(Path.Combine(captures,"bakery"));
            if (recordStore) Directory.CreateDirectory(Path.Combine(captures,"service"));
            var s=owner.Store;
            Need(managing && !inside && !hud.Blocked && s.Hours==ShopHours.Preparing,"Wrong landing screen");
            VerifyFloorContact();
            CheckStations();
            foreach (var v in ShopWait(35)) yield return v;
            Need(CalendarSays("영업 준비") && Says("설비") && Says("장부") && !Says("가게 장부"),
                "The manual counter must show the shop status, one ledger and a direct equipment key");
            foreach (var v in Shot("01-kitchen")) yield return v;
            ShopClick("Day");
            foreach (var v in Shot("02-forecast")) yield return v;
            ShopClick("Ledger recipes");
            foreach (var v in Shot("03-recipes")) yield return v;
            if (uiReview)
            {
                ShopClick("Recipe Melon");
                yield return "ui-study";
                foreach (var v in InspectPress("Learn","ui-shortfall",false)) yield return v;
                ShopClick("Close page");
                yield return null;
            }
            ShopClick("Recipe Cheese");
            var sign=hud.Safe.GetComponentsInChildren<Button>().Single(b=>b.name=="Promote");
            Need(!sign.interactable && sign.colors.fadeDuration==0,"Today's loaf must appear in its final state");
            foreach (var v in Shot("04-mix")) yield return v;
            ShopClick("Price 1");
            yield return null;
            Need(s.Price(Bread.Cheese)==12 && s.Demand(Bread.Cheese,true)==1,"Forecast ignored selling price");
            foreach (var v in Shot("21-markup")) yield return v;
            ShopClick("Price 0");
            yield return null;
            ShopClick("Pin recipe");
            Need(owner.Pending==2 && owner.Plan.Matches(s.Pinned.Ingredients) && s.Materials==0,
                "Recipe detail did not plan both pickups");
            yield return null;
            // Clear the plan through the same controls as a player, then do the
            // original manual day from scratch, including the deliberate wrong egg.
            HoldTray();
            yield return null;
            ShopClick("Clear bowl");
            Need(owner.Pending==0 && s.InBowl==0 && s.Materials==0,"Cannot resume manual play");
            yield return null;
            Reach(WorkPlace.Flour);
            foreach (var v in ShopWait(12)) yield return v;
            ShopClick("Bin Milk");
            foreach (var v in ShopWait(24)) yield return v;
            foreach (var v in Shot("05-pantry")) yield return v;
            foreach (var v in ShopWait(180,()=>s.InBowl==2)) yield return v;
            Reach(WorkPlace.Egg);
            foreach (var v in ShopWait(140,()=>s.InBowl==3)) yield return v;
            foreach (var v in ShopWait(9)) yield return v;
            HoldTray();
            Need(s.MixResult==null && s.Materials==0 && Says("달걀 하나를 빼면 치즈빵 반죽이 돼요."),
                "Wrong recipe, correction or early ingredient cost");
            foreach (var v in Shot("22-fix-bowl")) yield return v;
            var removeEgg=BoundsOf(hud.Safe.GetComponentsInChildren<Button>().Single(t=>t.name=="Remove Egg"));
            ShopClick("Remove Egg");
            Need(s.InBowl==2 && s.MixResult.Id==Bread.Cheese && s.Materials==0,"Remove single ingredient");
            foreach (var v in Shot("23-portions")) yield return v;
            Need(removeEgg==BoundsOf(hud.Safe.GetComponentsInChildren<Button>().Single(t=>t.name=="Remove Egg")),
                "Ingredient keys moved when a price appeared");
            ShopClick("Close page");
            yield return null;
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
            Need(s.Step==BakeStep.InOven && s.Batch.Id==Bread.Cheese && s.Materials==15,"Start next bowl during bake");
            RoundTrip();
            foreach (var v in Shot("38-next-bowl")) yield return v;
            foreach (var v in ShopWait(150,()=>s.Step==BakeStep.Ready)) yield return v;
            foreach (var v in Shot("09-ready")) yield return v;
            Reach(WorkPlace.Oven);
            foreach (var v in ShopWait(22)) yield return v;
            Reach(WorkPlace.Display);
            foreach (var v in ShopWait(180,()=>s.CanOpen)) yield return v;
            foreach (var v in ShopWait(18)) yield return v;
            Need(s.Stock(Bread.Cheese)==3 && s.Materials==15 && s.Portions==2,"First tray");
            foreach (var v in Shot("10-display")) yield return v;
            ShopClick("Shop door");
            foreach (var v in ShopWait(69)) yield return v;
            foreach (var v in Shot("11-buyer")) yield return v;
            Reach(WorkPlace.Flour);
            foreach (var v in ShopWait(28)) yield return v;
            RoundTrip();
            Need(s.Completed==1 && s.Sales==10,"Wrong first sale");
            foreach (var v in Shot("12-sale")) yield return v;
            Reach(WorkPlace.Milk);
            foreach (var v in ShopWait(240,()=>s.InBowl==3)) yield return v;
            // Quick taps can finish the next bowl before the next guest reaches the register.
            foreach (var v in ShopWait((BakeryBusiness.Exit+BakeryBusiness.Visit)/33,()=>s.Customer==BuyerStep.Waiting)) yield return v;
            Need(s.Customer==BuyerStep.Waiting && s.Wanted==Bread.Croissant && s.Completed==1 && s.Missed==0,
                "Customer must wait without loss");
            foreach (var v in Shot("24-ready-to-mix")) yield return v;
            ShopClick("Order");
            foreach (var v in Shot("25-recommend")) yield return v;
            ShopClick("Close page");
            yield return null;
            ShopClick("Shop door");
            Need(owner.Current==WorkPlace.Board,"Waiter hid the kneading shortcut");
            foreach (var v in ShopWait(180,()=>s.Step==BakeStep.Kneading)) yield return v;
            CheckStation(WorkPlace.Oven);
            CheckStation(WorkPlace.Display);
            Reach(WorkPlace.Oven);
            foreach (var v in ShopWait(180,()=>s.Step==BakeStep.InOven)) yield return v;
            Reach(WorkPlace.Oven);
            Reach(WorkPlace.Display);
            foreach (var v in ShopWait(450,()=>s.Sold(Bread.Croissant)==1)) yield return v;
            foreach (var v in Shot("13-restock")) yield return v;
            foreach (var v in ShopWait(400,()=>s.Customer==BuyerStep.Waiting)) yield return v;
            Need(s.Completed==3 && s.Limit==14 && s.Stock(s.Wanted)>0,"Budget overrun");
            ShopClick("Shop door");
            foreach (var v in Shot("14-budget")) yield return v;
            CheckSaleOption("Match budget","크루아상 14골드","가격표 바꿔 팔기");
            CheckSaleOption("Offer","치즈빵 10골드","대신 팔기");
            Need(Says("손님 · 4골드 초과"),"Missing price difference");
            CheckSaleRead("Match budget","크루아상 판매 후",false);
            CheckSaleRead("Offer","치즈빵 판매 후",true);
            ShopClick("Match budget");
            yield return null;
            RoundTrip();
            foreach (var v in ShopWait(300,()=>s.CanClose)) yield return v;
            ShopClick("Shop door");
            Need(s.Hours==ShopHours.Closed && s.Sales==62 && s.Profit==33 && s.OnDisplay==0,"Incorrect profit");
            RoundTrip();
            foreach (var v in Shot("15-receipt")) yield return v;
            ShopClick("Results");
            Need(s.Revenue(Bread.Croissant)==32 && s.Spent(Bread.Croissant)==14,"Repriced a prior sale");
            foreach (var v in Shot("31-margin")) yield return v;
            ShopClick("Back to receipt");
            yield return null;
            ShopClick("Tomorrow");
            yield return null;
            ShopClick("Ledger");
            Need(hud.ActivePage=="Equipment","Manual oven did not open equipment directly");
            foreach (var v in Shot("16-equipment")) yield return v;
            ShopClick("Improve Showcase");
            foreach (var v in Shot("17-confirm")) yield return v;
            ShopClick("Buy equipment");
            yield return uiReview ? "ui-installed" : null;
            Need(s.Owns(FitOut.Showcase) && s.Regulars==1 && s.Cash==28,"Day two");
            ShopClick("Close page");
            yield return null;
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
            foreach (var v in Shot("41-clue")) yield return v;
            Need(s.Trial?.Id==Bread.Pudding && !s.Known(Bread.Pudding) &&
                owner.Suggest()==WorkPlace.Milk && hud.ShowsPuddingClue(false),"Lost recipe hint on return");
            RoundTrip();
            HoldTray();
            foreach (var v in Shot("18-quantity")) yield return v;
            ShopClick("Quantity 1");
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
            string beforeMusic=Serialize(owner);
            if (uiReview)
                foreach (var v in InspectOptions()) yield return v;
            ShopClick("Music up");
            ShopClick("Mute music");
            yield return uiReview ? "ui-muted" : null;
            CheckVisibleHud(1);
            Need(music.Mix.Muted && music.Mix.Percent==40 && !music.Voice.isPlaying,"Incorrect muted music setting");
            ShopClick("Music down");
            ShopClick("Mute music");
            Need(!music.Mix.Muted && music.Mix.Percent==VillageMix.DefaultPercent &&
                beforeMusic==Serialize(owner),"Settings changed the shop");
            ShopClick("Help");
            foreach (var v in Shot("28-how-to")) yield return v;
            ShopClick("Close page");
            yield return null;
            var prior=Serialize(owner);
            ShopClick("Rush");
            yield return null;
            Need(!managing && !inside && hud.Open.isActiveAndEnabled,"Challenge inaccessible");
            ShopClick("Return to bakery");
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
            foreach (var v in InspectExpansion()) yield return v;
            ShopClick("Options");
            yield return null;
            ShopClick("Rush");
            yield return null;
            Need(!managing && !inside && hud.Open.isActiveAndEnabled,"Challenge inaccessible after playing");
            Need(walkingIn>0 && walkingOut>0 && movingUp>0,"Missing customer movement");
            Debug.Log($"Bakery traffic {Screen.width} arrival={walkingIn} forward={movingUp} departure={walkingOut} error={guestAngle:F2}");
            Need(storeViews>=42 && inkFrames==storeViews && returnInk==11 && growthInk==13 && prepInk==8 && villageInk==8 &&
                shopSteps>0 && Acceptance.Readable(storeContrast),
                "Incomplete bakery review");
            Debug.Log($"Bakery store {Screen.width} complete shots={storeViews} visits=5 sales=62 profit=33 " +
                $"angles={shopAngle:F2} moving={shopSteps} minTouch={shopMinTouch:F2} minText={shopMinText:F2} contrast={storeContrast:F2}");
            inStoreCheck=false;
        }

        // A separate late-game save exercises the longest labels and a full shelf.
        // Buy every improvement, then make each recipe through its normal transitions.
        IEnumerable<string> InspectExpansion()
        {
            var snapshot=new ShopBook { day=107, cash=26000, opening=26000, regulars=4 };
            Need(isolated && !hud.Blocked,"Expansion check requires an isolated player");
            Need(BakeryBusiness.TryRestore(snapshot,out var s),"Expansion fixture invalid");
            foreach (var option in new[]{FitOut.Showcase,FitOut.Mixer,FitOut.Oven})
                Need(s.Improve(option),"Expansion blocked "+option);
            foreach (var r in Recipe.All)
            {
                if (!s.Available(r.Id)) Need(s.Learn(r.Id),"Training blocked "+r.Id);
                for(int i=0;i<3;i++)
                {
                    var type=(Ingredient)i;
                    for(int n=ShopRun.Measure(r.Ingredients,type);n>0;n--) Need(s.Add(type),"Missing late ingredient");
                }
                Need(s.SetPortions(r.Id==Bread.Croissant || r.Id==Bread.Cheese ? 2 : 1) && s.Knead(),"Late order blocked");
                s.Advance(BakeryBusiness.KneadTime);
                Need(s.UseOven(),"Late oven blocked");
                s.Advance(s.BatchTime);
                Need(s.UseOven() && s.Display(),"Late display blocked");
            }
            Need(s.OnDisplay==10 && s.Promote(Bread.Cake) && s.Request(0)==Bread.Cake,"Unusable showcase");
            owner=new ShopRun(s);
            hud.InspectBusiness(owner);
            TickBakery(0);
            RoundTrip();
            foreach (var v in Shot("32-full-case")) yield return v;
            ShopClick("Day");
            foreach (var v in Shot("33-first-page")) yield return v;
            ShopClick("More loaves");
            foreach (var v in Shot("34-second-page")) yield return v;
            ShopClick("Details Cake");
            foreach (var v in Shot("35-cake")) yield return v;
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            yield return null;
            HoldTray();
            Need(Says("문을 열고 빵을 팔면 자리가 생겨요."),"No route out of a full display");
            foreach (var v in Shot("36-capacity")) yield return v;
            ShopClick("Close page");
            yield return null;
            ShopClick("Recipes");
            Need(Says("진열대가 꽉 찼어요. 문을 열고 빵을 팔아요.") &&
                Says("진열 중 2개") && Says("진열 중 1개"),"Full-shelf recovery is missing");
            foreach (var v in Shot("37-full-book")) yield return v;
            ShopClick("Close page");
            yield return null;

            ShopClick("Shop door");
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
        (Text label,Rect[] glyphs)[] letters;
        string inkPage;
        void CheckInk(Color32[] desk)
        {
            double lowest=TextContrast(letters,printed,desk,inkPage,out var at);
            if (uiReview) FinishMeasurement(lowest,at);
            printed=null;
            if (inkPage.StartsWith("return-",StringComparison.Ordinal)) returnInk++;
            else if (inkPage.StartsWith("growth-",StringComparison.Ordinal)) growthInk++;
            else if (inkPage.StartsWith("prep-",StringComparison.Ordinal)) prepInk++;
            else if (inkPage.StartsWith("village-",StringComparison.Ordinal)) villageInk++;
            else inkFrames++;
            storeContrast=Math.Min(storeContrast,lowest);
            Debug.Log($"Bakery store {Screen.width} {inkPage} contrast={lowest:F2} glyph={at.Replace('\n',' ')}");
        }

        void StoreShot(string label)
        {
            if (!recordStore && label==null) return;
            if (label==RestingKey || label==DepressedKey) { MeasureTap(label); return; }
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            if (label==WalkFrame) { WriteWalkFrame(); return; }
            if (label==LiveMenu || label==CachedMenu || label==LiveFloor || label==SecondFloor)
            {
                CompareMenu(label);
                return;
            }
            if (label!=null && (label.StartsWith("live-",StringComparison.Ordinal) || label.StartsWith("ui-",StringComparison.Ordinal)))
            {
                var folder=Directory.CreateDirectory(Path.Combine(captures,label.StartsWith("ui-",StringComparison.Ordinal) ? "interface" : "continuous"));
                SaveFrame(folder.FullName,label);
                CheckLayout();
                return;
            }
            if (label==BlankFrame) { CheckInk(frame.GetPixels32()); return; }
            if (recordStore)
                File.WriteAllBytes(Path.Combine(captures,"service",$"f{storeFrame++:D5}.jpg"),frame.EncodeToJPG(94));
            if (label==null) return;
            if (recordStore) Debug.Log($"Bakery clip {label} {storeFrame-1}");
            bool returning=label.StartsWith("return-",StringComparison.Ordinal) || label.StartsWith("growth-",StringComparison.Ordinal)
                || label.StartsWith("prep-",StringComparison.Ordinal) || label.StartsWith("village-",StringComparison.Ordinal);
            string folderName=returning ? "continuous" : "bakery";
            SaveFrame(Path.Combine(captures,folderName),label,true);
            File.WriteAllBytes(Path.Combine(captures,folderName,label+".jpg"),frame.EncodeToJPG(85));
            printed=frame.GetPixels32();
            Need(printed.Count(c=>c.r>248 && c.b>248 && c.g<10)<=Acceptance.MaxMissingShaderPixels,"Missing shop shader "+label);
            Need(printed.Where((c,i)=>i%149==0).Select(c=>c.r).Distinct().Count()>=Acceptance.MinRedLevels,"Blank shop "+label);
            CheckLayout();
            if (!hud.Blocked)
            {
                Need(hud.ClearTrayLabels(),"Ingredient over its number on "+label);
                CheckCards();
                var feet=lens.WorldToScreenPoint(bakery.Baker.position);
                var chest=lens.WorldToScreenPoint(bakery.Baker.position+Vector3.up*.54f);
                Need(Safe.Contains(feet) && Safe.Contains(chest) && !HitsHud(feet) && !HitsHud(chest),
                    "Cook hidden by controls on "+label);
            }
            shopMinTouch=minTouch;
            shopMinText=minText1080;
            inkPage=label;
            letters=LiftInk(hud.Safe);
            if (!returning) storeViews++;
        }
    }
}
#endif
