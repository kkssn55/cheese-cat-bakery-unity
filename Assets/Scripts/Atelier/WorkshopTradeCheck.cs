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
    public sealed partial class WorkshopEntry
    {
        bool tradeOnly, tradeFilm;
        const int DecisionViews=365;
        int decisionFrame;

        // The optional film uses the same pointer events and 20 Hz shop ticks as the
        // gallery. Never interpolate the stills or hide the HUD to make the recording.
        void StoreDecisionFrame(string name)
        {
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            var folder=Path.Combine(captures,"decisions");
            if (name!=null) File.AppendAllText(Path.Combine(folder,"cues.tsv"),decisionFrame+"\t"+name+"\n");
            File.WriteAllBytes(Path.Combine(folder,$"f{decisionFrame++:D5}.jpg"),frame.EncodeToJPG(95));
        }

        // Check the words and the hold gesture separately. Neither the
        // presence of a hint nor the phone model determines the layout.
        bool SlipSays(string full,string folded,string column=null,string hint=null)
        {
            var key=hud.Safe.Find("Storefront/Order");
            if (!key || !key.gameObject.activeInHierarchy) return false;
            var words=key.GetComponentsInChildren<Text>();
            string label=string.Join("\n",words.Select(t=>t.text));
            if (key.GetComponent<PaperSurface>().Hint!=(hint ?? full.Replace("\n"," · "))) return false;
            float points=BoundsOf(key).width/hud.PixelDensity;
            if (points>=BakeryTheme.Navigation) return label==full;
            if (folded.StartsWith("+"))
            {
                string first=full.Split('\n')[0];
                string rest=folded.Substring(folded.Split('\n')[0].Length);
                if (label==first+rest) return true;
                return points<BakeryTheme.StandaloneLabel && label==folded;
            }
            if (points<BakeryTheme.SectionArt && column!=null) return label==column;
            if (hint!=null || (column==null && !full.Contains("명 대기 · "))) return label==folded;
            // Two rows can give the entire second line to the clock. The
            // shortest format still shows both numbers, never one or neither.
            var expected=full.Split('\n');
            var brief=folded.Split('\n');
            if (words.Length!=2 || expected.Length!=2 || brief.Length!=2) return false;
            bool room=points>=BakeryTheme.StandaloneLabel;
            return (words[0].text==expected[0] || !room && words[0].text==brief[0]) &&
                (words[1].text==expected[1] || !room && (words[1].text==expected[1].Replace(" · "," ") ||
                    words[1].text==brief[1]));
        }

        // This exercises the actual Unity button. Keep the shop clock
        // still during a hold so its purchase cannot be a self-service sale.
        IEnumerable<string> HoldOrder(string hint,bool countDown=false)
        {
            var store=owner.Store;
            var key=hud.Safe.Find("Storefront/Order");
            var surface=key.GetComponent<PaperSurface>();
            var touch=new PointerEventData(EventSystem.current)
                {pointerId=5,position=BoundsOf(key).center,eligibleForClick=true};
            var before=(store.Completed,store.Sales,store.Cash,store.OnDisplay,store.Report.assists);
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerDownHandler);
            float began=Time.unscaledTime;
            while (Time.unscaledTime-began<PantryButton.HoldSeconds+.04f) yield return null;
            yield return null;
            Need(surface.Pressed && Says(hint),"Order hold did not show "+hint);
            CheckOrderInk();
            if (countDown)
            {
                store.Advance(1000);
                TickBakery(0);
                yield return null;
                Need(Says("치즈빵 품절 · 2명 대기 · 29초") && !Says(hint),"Stale queue timer during hold");
            }
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerClickHandler);
            TickBakery(0);
            Need(!surface.Pressed && !touch.eligibleForClick && !Says(surface.Hint) && !hud.Blocked &&
                before==(store.Completed,store.Sales,store.Cash,store.OnDisplay,store.Report.assists),
                "Reading the order triggered a tap");
        }

        // A sale can land during a hold. The quote may change, but lifting
        // the finger must never open the sheet or buy the newly funded table.
        IEnumerable<string> HoldProject(string first,string afterSale=null)
        {
            var store=owner.Store;
            var key=hud.Safe.Find("Storefront/Calendar");
            var face=key.GetComponent<PaperSurface>();
            var touch=new PointerEventData(EventSystem.current)
                {pointerId=5,position=BoundsOf(key).center,eligibleForClick=true};
            int cash=store.Cash,sales=store.Sales;
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerDownHandler);
            float began=Time.unscaledTime;
            while (Time.unscaledTime-began<PantryButton.HoldSeconds+.04f) yield return null;
            yield return null;
            bool ExactWallet() => hud.Safe.Find("Storefront/Balance").GetComponentsInChildren<Text>()
                .Any(t=>t.text==ShopHud.Count(store.Cash));
            Need(face.Pressed && Says(first) && store.Cash==cash && ExactWallet(),"Missing project hold "+first);
            CheckOrderInk();
            if (afterSale!=null)
            {
                store.Advance(BakeryBusiness.Visit-store.VisitTime);
                TickBakery(0);
                yield return null;
                Need(store.Cash==cash+10 && store.Sales==sales+10 && ExactWallet() &&
                    !Says(first) && Says(afterSale) && SlipSays("+10골드","+10"),
                    "Reading an investment froze the shop or kept a stale balance");
                CheckOrderInk();
            }
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerClickHandler);
            TickBakery(0);
            Need(!touch.eligibleForClick && !face.Pressed && !hud.Blocked && !Says(face.Hint) &&
                store.Tables==2 && store.Purchases==0 && store.Cash==cash+(afterSale==null ? 0 : 10),
                "Release spent cash or opened an investment");
        }

        // No intervening Update. Hardware can report up on exactly
        // the frame that separates a tap from a hold.
        void ReleaseKey(float seconds,bool reads,string keyName)
        {
            var key=hud.Safe.Find("Storefront/"+keyName).GetComponent<PaperButton>();
            var touch=new PointerEventData(EventSystem.current)
                {pointerId=8,position=BoundsOf(key).center,eligibleForClick=true};
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerDownHandler);
            key.Release(touch,seconds);
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerClickHandler);
            TickBakery(0);
            Need(touch.eligibleForClick!=reads && !hud.Blocked &&
                (!reads || Says(key.GetComponent<PaperSurface>().Hint)),
                keyName+" release misread at "+seconds);
        }

        bool GateSays(string action,int amount=0)
        {
            var face=hud.Safe.Find("Storefront/Shop door");
            var words=face.GetComponentsInChildren<Text>().Select(t=>t.text);
            return words.SequenceEqual(amount==0 ? new[]{action} : new[]{action,amount+"골드"});
        }

        // If a policy changes under a finger, releasing it must not
        // confirm a different bill, even if the action word is identical.
        void RepriceDuringPress(Action change)
        {
            var s=owner.Store;
            var key=hud.Safe.Find("Storefront/Shop door");
            var tap=new PointerEventData(EventSystem.current)
                {pointerId=4,position=BoundsOf(key).center,eligibleForClick=true};
            var before=(s.Completed,s.Sales,s.Cash,s.OnDisplay,s.Report.cups);
            ExecuteEvents.Execute(key.gameObject,tap,ExecuteEvents.pointerDownHandler);
            Need(key.GetComponent<PaperSurface>().Pressed,"Handoff was not pressed");
            change();
            TickBakery(0);
            ExecuteEvents.Execute(key.gameObject,tap,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(key.gameObject,tap,ExecuteEvents.pointerClickHandler);
            TickBakery(0);
            Need(!tap.eligibleForClick && !hud.Blocked &&
                before==(s.Completed,s.Sales,s.Cash,s.OnDisplay,s.Report.cups),
                "Released a different bill");
        }

        void CheckOrderInk()
        {
            Canvas.ForceUpdateCanvases();
            CheckVisibleHud(hud.PixelDensity);
            CheckPrintSpacing(hud.Safe.GetComponentsInChildren<Text>()
                .Where(t=>t.isActiveAndEnabled && t.text.Length>0).ToArray());
        }

        IEnumerable<string> InspectTrading()
        {
            inStoreCheck=true;
            CameraPlan.Home();
            shopTime=shopPartial=nextPurr=0;
            bool before=audible;
            audible=tradeFilm;
            var seed=new BakeryBusiness();
            seed.StartService();

            BakeryBusiness Load(ShopBook book)
            {
                Need(BakeryBusiness.TryRestore(book,out var shop),"Invalid trade book "+book.day);
                bakeryInput.Release();
                CameraPlan.Home();
                owner=new ShopRun(shop);
                hud.InspectBusiness(owner);
                TickBakery(0);
                return shop;
            }
            void Pointer(Vector2 at,bool down=false,bool up=false)
            {
                Need(Safe.Contains(at) && !HitsHud(at),"Covered floor "+at+" by "+
                    (touchHits.Count==0 ? "edge" : touchHits[0].gameObject.name));
                bakeryInput.Pointer(at,down,up,Safe,HitsHud);
            }
            IEnumerable<string> Live(int ticks)
            {
                for (int i=0;i<ticks;i++)
                {
                    TickBakery(.05f);
                    if (tradeFilm) yield return null;
                }
            }

            var s=Load(seed.Snapshot());
            yield return null;
            if (uiReview)
            {
                // The worktop is fixed, its table copies move. Floors receive
                // moving contacts and fire and hearth change with the bake.
                var room=bakery.Root.GetComponentsInChildren<MeshRenderer>(true);
                bool InBackdrop(MeshRenderer r) => ((1<<r.gameObject.layer)&BakehouseView.GardenMask)!=0;
                Need(new[]{"KneadingTable","Door","Service","BackDresser","Wainscoting"}
                        .All(name=>room.Any(r=>r.name==name && InBackdrop(r))) &&
                    room.Count(r=>r.name=="Linen and oak" && !InBackdrop(r))>=4 &&
                    !room.Any(r=>(r.name=="Hearth" || r.name=="Fire" || r.name=="Floorboards" ||
                        r.name=="Linen and oak" || r.name=="Saffron") && InBackdrop(r)),
                    "Shift confused fixed and moving furnishings");
                ReleaseShift();
                yield return LiveFloor;
                // The first slow frame must match the direct camera exactly.
                // On Metal even a forced slow spell must leave the native
                // camera and the normal input path in control of the floor.
                for (int i=0;i<4;i++) cadence.Present(.08f,true,false);
                yield return null;
                yield return SecondFloor;
                bool metal=SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Metal;
                if (metal)
                    Need(lens.enabled && !livePaper && !lens.targetTexture && !kitchenView && !gardenColour,
                        "Metal changed the live camera target");
                if (kitchenView)
                {
                    Need(livePaper && !livePaper.raycastTarget && lens.targetTexture==kitchenView,
                        "Shift covered the controls");
                    int visible=lens.cullingMask;
                    var clear=lens.clearFlags;
                    // Let the static border fill, then compare the full live shot
                    // and the view with the restored depth before losing GPU data.
                    for (int i=0;i<4;i++) yield return null;
                    if (gardenColour)
                    {
                        Need(GardenValid,"Incomplete garden");
                        gardenDepth.Release();
                        for (int i=0;i<3;i++) yield return null;
                        Need(GardenValid || !gardenColour,"Partial garden after context loss");
                        // Compare after the hearth has gone from idle to hot.
                        // Do not change the clock or customer between the two reads.
                        bakery.Illuminate(.25f,true);
                        pictured=null;
                        yield return LiveFloor;
                        ReleaseShift();
                        yield return SecondFloor;
                        bakery.Illuminate(shopTime,false);
                        Need(!gardenColour && !gardenDepth && !roomDepth,"Garden survived release");
                        for (int i=0;i<4;i++) cadence.Present(.08f,true,false);
                        yield return null;
                    }
                    Need(lens.cullingMask==visible && lens.clearFlags==clear,"Garden changed camera");
                    // A long frame or low-memory callback may already have
                    // switched the player back to the direct camera.
                    if (kitchenView)
                    {
                        lens.targetTexture=null;
                        kitchenView.Release();
                        yield return null;
                    }
                    Need(lens.enabled && !lens.targetTexture && !kitchenView,"Lost floor graphics on resume");
                }
                // Return to the normal automatic selection for the latency measurements.
                cadence.Reset();
                for (int i=0;i<6;i++) yield return null;
                foreach (var mark in ProbeTaps("Options")) yield return mark;
                ShopClick("Options");
                yield return LiveMenu;
                for (int i=0;i<2;i++) yield return null;
                yield return CachedMenu;
                void CheckMenuView()
                {
                    Need(!kitchenView && !livePaper && !lens.targetTexture && hud.Blocked && s.VisitTime==0,
                        "Opening the ledger changed the live shop");
                    if (metal)
                        Need(lens.enabled && !still && !backdrop,"Metal switched camera target under the ledger");
                    else
                    {
                        Need(still && !lens.enabled && backdrop && !backdrop.raycastTarget,
                            "Missing or interactive background on the ledger");
                        var dim=hud.Safe.parent.Find("Receipt shade").GetComponent<Image>();
                        Need(dim.raycastTarget && dim.GetComponent<UnderSheet>() && backdrop.GetComponent<UnderSheet>(),
                            "The settled menu lost its original layers or touch shield");
                    }
                }
                CheckMenuView();
                foreach (var mark in ProbeTaps("Close page")) yield return mark;
                // Metal has no offscreen surface to lose. Its normal background
                // cleanup must also leave the camera working after the pause.
                if (metal) ReleasePaper();
                else still.Release();
                yield return null;
                Need(!still && lens.enabled,"Camera lost on resume");
                for (int i=0;i<3;i++) yield return null;
                CheckMenuView();
                ShopClick("Close page");
                yield return null;
                Need(lens.enabled && !still && !hud.Blocked && s.VisitTime==0,"Menu hid the floor");
                // A tap that takes less than one frame still gets its own visual response.
                var tiny=hud.Safe.GetComponentsInChildren<Button>().Single(b=>b.name=="Arrange");
                var instant=tiny.GetComponent<PaperSurface>();
                ShopClick("Arrange");
                Need(instant.Pressed && hud.Arranging,"No response to a one-frame tap");
                yield return null;
                Need(!instant.Pressed && hud.Arranging,"Lingering tap or duplicate action");
                ShopClick("Arrange");
                yield return null;
            }
            Need(bakery.VisibleTables==2 && s.NextProject==FitOut.Tables,"Missing opening seats");
            if (uiReview)
            {
                var bar=hud.Safe.Find("Storefront");
                var calendarEnd=BoundsOf(bar.Find("Calendar")).xMax;
                var policyStart=BoundsOf(bar.Find("Ledger")).xMin;
                var task=BoundsOf(bar.Find("Task"));
                Need(task.xMin>calendarEnd && task.xMax<policyStart &&
                    Mathf.Abs((task.xMin-calendarEnd)-(policyStart-task.xMax))<1,"Opening task has uneven margins");
            }
            Need(CalendarSays("1일 · 빵 3→2개") && CalendarSays("테이블 30골드") &&
                hud.Safe.Find("Storefront/Calendar").GetComponent<PaperSurface>().fill==Pigment.Cream100,
                "The first table would leave only two loaves");
            if (uiReview)
                foreach (var v in HoldProject("구매 후 10골드 · 첫 판 3개 → 2개")) yield return v;
            yield return "ui-trade-seats";
            Need(!s.Automatic && Says("직접 운영") && Says("자동 켜기") && Says("첫 판 -15") &&
                (Says("치즈빵 3개 · 개당 10골드") || Says("치즈빵 3개\n개당 10골드")) &&
                s.Cash==40 && s.Materials==0,"Missing opening quote or fresh shop opted into auto");
            if (uiReview)
            {
                // The words on the key can stay the same when the amount changes.
                RepriceDuringPress(()=>Need(s.SetGoal(Bread.Cheese,2),"Cannot reduce first batch"));
                Need(!s.Automatic && Says("첫 판 -10") && s.Materials==0 && CalendarSays("1일 · 투자 보기") &&
                    hud.Safe.Find("Storefront/Calendar").GetComponent<PaperSurface>().fill==Pigment.Mint500,
                    "Resizing the tray did not restore the safe table quote");
                RepriceDuringPress(()=>Need(s.SetTag(Bread.Cheese,90),"Cannot lower opening price"));
                Need(!s.Automatic && (Says("치즈빵 2개 · 개당 9골드") || Says("치즈빵 2개\n개당 9골드")),
                    "Started on a new price");
                s=Load(seed.Snapshot());
                yield return null;
            }
            ShopClick("Shop door");
            Need(s.Automatic && !hud.Blocked,"First batch did not start");
            int firstTicks=0;
            while (s.Served==0 && ++firstTicks<=1200)
            {
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            Need(s.Served==1 && s.Sales==10 && s.Materials>0,"No first sale in one minute");
            RoundTrip();
            foreach (var v in Live(3)) yield return v;
            yield return "ui-trade-first";
            Debug.Log($"Bakery first sale {Screen.width} timeMs={firstTicks*50} cash={s.Cash}");
            // Keep this very same book until the first purchase. Follow the
            // five-second check interval of the ladder without a bonus or sign.
            int until=firstTicks+3;
            while (until<1200 && (until%100!=0 || !s.Project(FitOut.Tables).Ready ||
                s.Project(FitOut.Tables).Balance<7))
            {
                TickBakery(.05f);
                until++;
                if (tradeFilm) yield return null;
            }
            Need(until<=1200 && s.Day==1 && s.Cash>=37 && s.MissionGold==0 && s.Purchases==0,
                "Not enough for two seats and the next batch within a minute");
            yield return "ui-trade-first-savings";
            ShopClick("Calendar");
            yield return "ui-trade-open-books";
            Need(s.NextProject==FitOut.Tables,"First investment disappeared");
            ShopClick("Next project");
            yield return "ui-trade-first-budget";
            int purse=s.Cash;
            ShopClick("Invest now");
            Need(s.Automatic && s.Tables==4 && s.Purchases==30 && s.Cash==purse-30 && s.Cash>=7,
                "First purchase charged incorrectly or lost its next batch");
            Debug.Log($"Bakery first purchase {Screen.width} timeMs={until*50} before={purse} after={s.Cash} sold={s.Served}");
            foreach (var v in Live(6)) yield return v;
            Need(bakery.VisibleTables==4 && CameraPlan.Focusing,"No visible first investment");
            if (uiReview) Need(s.Cash==9 && Says("테이블 완성 · 30골드 사용"),
                "The table receipt was missing or showed a future ingredient cost");
            yield return "ui-trade-first-growth";
            foreach (var v in Live(14)) yield return v;
            Need(!CameraPlan.Focusing && s.Tables==4 && s.Mission.Progress>0,"Lost first shift after purchase");
            RoundTrip();
            if (uiReview) Need(s.Cash==4 && s.Purchases==30 && Says("테이블 -30 · 재료 -5골드"),
                "One second after purchase the debit for the refill must be separate from the table");
            yield return "ui-trade-first-floor";
            // The automatic cook may already have paid for another tray while
            // the camera showed the window seats. Compare cash at menu entry.
            int onOpening=s.Cash;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Compare projects");
            yield return null;
            ShopClick("Close page");
            Need(!s.TrackedProject.HasValue && s.Cash==onOpening && KeyNamed("Next project"),
                "Back changed the next investment");
            yield return null;
            ShopClick("Compare projects");
            yield return null;
            ShopClick("Track Floor");
            Need(s.TrackedProject==FitOut.Floor && s.Cash==onOpening,"Did not keep the chosen next room");
            yield return "ui-trade-first-estimate";
            ShopClick("Skip purchase");
            yield return null;
            ShopClick("Close page");
            yield return null;
            Need(CalendarSays("증축 "+(120-s.Cash)+"골드 더"),"Did not show three digits");
            yield return "ui-trade-first-plan";

            // Buying would leave 4, but the next empty slot in the queue
            // is a croissant costing 7. Sell first without accepting a quote.
            var tight=seed.Snapshot();
            tight.opening=39;
            tight.cash=34;
            tight.stock[1]=tight.made[1]=1;
            tight.materials=5;
            s=Load(tight);
            yield return null;
            foreach (var v in Live(44)) yield return v;
            Need(s.CanServe && s.NextPiece().bread==Bread.Croissant,"No ticket for the reserve comparison");
            var date=hud.Safe.Find("Storefront/Calendar").GetComponent<PaperSurface>();
            Need(CalendarSays("1일 · 판매 먼저") && CalendarSays("테이블 30골드") &&
                date.fill==Pigment.Cream100 && date.Hint.Contains("원가 3골드 부족"),
                "Calendar encouraged spending the next croissant's ingredients");
            var cue=hud.Safe.Find("Storefront/Task").GetComponentInChildren<Text>();
            Need(cue && cue.text.StartsWith("지금 사면") && cue.text.EndsWith("원가 3 부족") &&
                !hud.Safe.Find("Storefront/Next stop").gameObject.activeInHierarchy && Says("빵 건네기"),
                "Preparation cue competing with a ready sale");
            ShopClick("Calendar");
            yield return null;
            ShopClick("Next project");
            Need(Says("구매 후 4골드 · 크루아상 1개에 7골드") && Says("3골드 부족 · 지금 팔면 +10골드") &&
                s.Cash==34 && s.OnDisplay==1 && s.Tables==2 && KeyNamed("Invest now").interactable,
                "Cannot see the live cost or cannot choose to buy");
            yield return "ui-trade-reserve";
            ShopClick("Sell first");
            Need(!hud.Blocked && s.Tables==2 && s.Purchases==0 && s.Cash==44 && s.Served==1,
                "Selling a loaf bought a table or charged twice");
            foreach (var v in Live(3)) yield return v;
            Need(CalendarSays("1일 · 투자 보기") && date.fill==Pigment.Mint500 && !date.Hint.Contains("부족"),
                "Calendar failed to lift the reserve warning after a sale");
            yield return "ui-trade-sold-first";
            RoundTrip();
            ShopClick("Calendar");
            yield return null;
            ShopClick("Next project");
            Need(Says("구매 후 14골드 · 크루아상 1개에 7골드"),"Prior sale didn't fund the next bake");
            yield return "ui-trade-funded";
            ShopClick("Invest now");
            Need(!hud.Blocked && s.Tables==4 && s.Cash==14 && s.Purchases==30 && s.Sales==10,
                "Failed to fund tables after selling");
            foreach (var v in Live(14)) yield return v;

            s=Load(tight);
            Need(s.SetTag(Bread.Cheese,130),"No tag for reserve deal");
            yield return null;
            foreach (var v in Live(68)) yield return v;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Next project");
            Need(Says("빵 할인 판매") && Says("치즈빵 · 이번만 10골드") && Says("가격표 13골드 유지") && s.Deal==10,"Could not distinguish discounted sale");
            yield return "ui-trade-fund-deal";
            ShopClick("Sell first");
            Need(!hud.Blocked && s.Sales==10 && s.Price(Bread.Cheese)==13 && s.Tables==2 &&
                s.RecentChange.cheaper==1 && s.Purchases==0 && !s.Haggle(),"One-off from the quote changed a tag");
            yield return "ui-trade-fund-paid";
            RoundTrip();

            var bare=seed.Snapshot();
            bare.opening=bare.cash=30;
            s=Load(bare);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Next project");
            Need(Says("5골드 부족 · 빵부터 구워 둘까요?") && KeyNamed("Skip purchase"),
                "No warning for spending the last coin");
            yield return "ui-trade-last-coin";
            ShopClick("Invest now");
            Need(s.Tables==4 && s.Cash==0 && s.Purchases==30 && s.Sample,"No mill sample after purchase");
            foreach (var v in Live(47)) yield return v;
            yield return null;
            ShopClick("Calendar");
            Need(Says("밀가루 가게에서 치즈빵 한 개를 지원해요.") &&
                Says("지금") && Says("주문 3건 중 3건 부족 · 분당 0골드"),"Unclear orders or way out at zero cash");
            yield return "ui-trade-mill";
            ShopClick("Close page");
            yield return null;
            RoundTrip();

            if (uiReview)
            {
                s=Load(seed.Snapshot());
                yield return null;
                foreach (var v in InspectSizedTray(s)) yield return v;
                var assisted=seed.Snapshot();
                assisted.stock[1]=assisted.made[1]=1;
                assisted.cash=35;
                assisted.materials=5;
                assisted.visitTime=BakeryBusiness.Arrival+100;
                assisted.missionProgress=seed.Mission.Target-1;
                s=Load(assisted);
                yield return null;
                foreach (var v in InspectNextPickup(s)) yield return v;
                foreach (var v in InspectBudgetChoice(seed,Load)) yield return v;
                s=Load(seed.Snapshot());
                yield return null;
                foreach (var v in InspectTrayKey(s)) yield return v;
                s=Load(seed.Snapshot());
                yield return null;
                foreach (var v in InspectWorkingTray(s)) yield return v;
                s=Load(seed.Snapshot());
                yield return null;
                foreach (var v in InspectHeldTray(s)) yield return v;
                var small=seed.Snapshot();
                small.cash=small.opening=7;
                s=Load(small);
                yield return null;
                foreach (var v in InspectSmallOffer(s)) yield return v;
            }

            // Taking flour by hand, even before the first sale, must retire
            // the automatic shortcut without spending the offered gold.
            s=Load(seed.Snapshot());
            yield return null;
            ShopClick("Bin Flour");
            foreach (var v in Live(1)) yield return v;
            Need(!Says("자동 켜기") && owner.Pending==1 && !s.Automatic,"Opening offer stole a manual pickup");
            yield return "ui-trade-hand-pick";
            foreach (var v in Live(74)) yield return v;
            Need(s.InBowl==1 && !s.Automatic && s.Cash==40 && s.Materials==0 && (Says("우유를 더해요") || Says("우유를\n더해요")) && !Says("자동 켜기"),
                "Picking flour charged for the preview");
            yield return "ui-trade-milk-next";
            RoundTrip();

            s=Load(seed.Snapshot());
            yield return null;
            ShopClick("Arrange");
            Need(hud.Arranging && !hud.Blocked,"No live layout");
            yield return "ui-trade-layout";
            Vector2 start=bakery.SeatPoint(0),end=bakery.SeatPoint(3);
            Pointer(start,true);
            for (int i=1;i<=9;i++)
            {
                Pointer(Vector2.Lerp(start,end,Mathf.SmoothStep(0,1,i/9f)));
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            yield return "ui-trade-moving";
            var centre=(Vector2)lens.WorldToScreenPoint(bakery.Baker.position+Vector3.up*.59f);
            Pointer(centre);
            yield return "ui-trade-reject";
            Pointer(centre,false,true);
            Need(s.TableAt(0)==0 && s.TableAt(3)<0,"Invalid table drop changed the room");
            Pointer(start,true);
            Pointer(end);
            Pointer(end,false,true);
            foreach (var v in Live(3)) yield return v;
            Need(s.TableAt(0)<0 && s.TableAt(3)==0 && s.VisitTime==600,"Layout paused arrivals");
            RoundTrip();
            yield return "ui-trade-moved";
            ShopClick("Arrange");
            yield return null;
            var timer=bakeryInput.Seconds;
            bakeryInput.Seconds=()=>shopTime;
            Pointer(centre,true);
            for (int i=0;i<13;i++)
            {
                TickBakery(.05f);
                Pointer(centre);
                if (tradeFilm) yield return null;
            }
            Pointer(centre,false,true);
            bakeryInput.Seconds=timer;
            Need(floor.Pleased && owner.Pending==0 && nextPurr>shopTime+1,"Long pet gave a command");
            yield return "ui-trade-nuzzle";
            foreach (var v in Live(46)) yield return v;
            Need(!floor.Pleased && s.Customer==BuyerStep.Waiting && s.InspectCounter().Missing>0,"No shortage");
            yield return "ui-trade-short";
            ShopClick("Calendar");
            yield return "ui-trade-advice";
            ShopClick("Next project");
            yield return "ui-trade-plan";
            int cost=s.ExpansionPrice(FitOut.Tables);
            ShopClick("Invest now");
            foreach (var v in Live(6)) yield return v;
            Need(bakery.VisibleTables==4 && s.Cash==40-cost && CameraPlan.Focusing && CameraPlan.Zoom>1.18f,"No focus on new seats");
            yield return "ui-trade-focus";
            foreach (var v in Live(12)) yield return v;
            Need(!CameraPlan.Focusing && CameraPlan.Zoom==1,"Camera failed to return");
            yield return "ui-trade-four";
            ShopClick("Calendar");
            yield return null;
            ShopClick("Next project");
            Need(!s.Project(FitOut.Floor).Ready,"Unexpected wings");
            yield return "ui-trade-save";
            ShopClick("Skip purchase");
            yield return null;
            ShopClick("Compare projects");
            Need(!KeyNamed("Track Tables").interactable && !KeyNamed("Track Staff").interactable &&
                KeyNamed("Track Showcase").interactable,"Cannot distinguish saving from locked investments");
            yield return "ui-trade-compare";
            ShopClick("Track Showcase");
            Need(s.TrackedProject==FitOut.Showcase && s.Cash==10 && !s.Owns(FitOut.Showcase) &&
                !KeyNamed("Invest now").interactable && Says("35골드 더 모아요"),"Selecting a plan spent money");
            yield return "ui-trade-saving";
            ShopClick("Skip purchase");
            yield return null;
            ShopClick("Close page");
            yield return null;
            Need(CalendarSays("진열대 35골드 더"),"No amount left on calendar");
            RoundTrip();
            yield return "ui-trade-calendar";
            ShopClick("Calendar");
            yield return "ui-trade-tracked";
            ShopClick("Compare projects");
            yield return "ui-trade-change";
            ShopClick("Follow advice");
            Need(!s.TrackedProject.HasValue && s.InspectCounter().Project==FitOut.Floor &&
                s.Cash==10 && Says("110골드 더 모아요"),"Cannot return to recommended project");
            yield return null;
            ShopClick("Skip purchase");
            yield return null;
            ShopClick("Special");
            Need(s.Special==Bread.None && Says("이 빵") && Says("가게") && Says("추천 시 이익 26→29 (+3)"),
                "Missing whole-shop comparison for the suggested loaf");
            for (int tier=-1;tier<=1;tier++)
            {
                var offer=s.Estimate(Bread.Cheese,100+20*tier);
                var band=KeyNamed("Price "+tier).GetComponentsInChildren<Text>();
                Need(band.Any(t=>t.text==BakeryBusiness.Quote(Bread.Cheese,tier)+"골드") &&
                    band.Any(t=>t.text==$"{offer.Buyers}명 · 이익 +{offer.Margin}"),"Missing quick-price forecast "+tier);
            }
            Need(s.PricePercent(Bread.Cheese)==100 && s.Cash==10 && Says("3명 · 이익 +9") &&
                Says("3명 · 이익 +15") && Says("1명 · 이익 +7"),"Price comparison lost a trade-off or changed the counter");
            yield return "ui-trade-suggested";
            ShopClick("Promote");
            Need(s.Special==Bread.Cheese && Says("추천 · 전체 예상 이익 3골드 증가") && Says("해제 시 이익 29→26 (-3)"),
                "No sign or missing cost of removing it");
            yield return "ui-trade-special";
            ShopClick("Fine price");
            yield return "ui-trade-price";
            for (int i=0;i<3;i++) { ShopClick("Dearer"); if (tradeFilm) yield return null; }
            Need(s.Price(Bread.Cheese)==10 && Says("적정가 10골드   ·   130%   ·   10 → 13골드"),"Preview changed the ledger");
            yield return "ui-trade-higher";
            for (int i=0;i<6;i++) { ShopClick("Cheaper"); if (tradeFilm) yield return null; }
            yield return "ui-trade-cheap";
            for (int i=0;i<6;i++) { ShopClick("Dearer"); if (tradeFilm) yield return null; }
            ShopClick("Apply price");
            Need(s.Price(Bread.Cheese)==13 && Says("10→13골드 · 수요 3→0명") &&
                Says("직접 설정 13골드") && Says("해제 시 이익 11 유지"),
                "Missing custom tag or change in demand after moving the price slider");
            var postedPrice=s.RecentChange;
            yield return null;
            ShopClick("Fine price");
            yield return null;
            Need(Says("직전 가격") && Says("10골드 보기") && Says("12골드 보기"),
                "Previous price and first affordable price not both available");
            ShopClick("Try prior");
            Need(ChosenQuote("Try prior",10) && Says("적정가 10골드   ·   100%   ·   13 → 10골드") &&
                Says("10골드로 바꾸기"),
                "Could not compare the last change against current demand");
            ShopClick("Try demand");
            Need(Says("12골드로 바꾸기") && Says("직전 가격"),"Previous price latched over demand");
            ShopClick("Try prior");
            ShopClick("Try prior");
            Need(Says("변경 없음") && Says("직전 가격"),"Did not return to posted price");
            ShopClick("Undo price");
            Need(s.RecentChange.Equals(postedPrice) && s.Price(Bread.Cheese)==13 && hud.ActivePage=="Price",
                "Comparing the prior price changed the shop");
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            Need(!hud.Blocked,"Incorrect back stack");

            // The longest set on the narrowest counter. The milk is
            // charged separately and only this guest gets the lower price.
            if (uiReview && !tradeFilm)
            {
                var cake=seed.Snapshot();
                cake.day=2;
                cake.floor=2;
                cake.equipment=7;
                cake.unlocked=120;
                cake.ticket=cake.featured=Bread.Cake;
                cake.dining.moreTables=true;
                cake.visitTime=BakeryBusiness.Arrival+100;
                cake.opening=cake.cash=4000;
                Need(BakeryBusiness.TryRestore(cake,out var menu),"Cannot quote the cake");
                cake.materials=menu.Cost(ShopMenu.Get(Bread.Cake));
                cake.stock[(int)Bread.Cake]=cake.made[(int)Bread.Cake]=1;
                cake.cash-=cake.materials;
                s=Load(cake);
                Need(s.SetTag(Bread.Cake,160),"No cake price");
                s.Advance(BakeryBusiness.Inspect);
                TickBakery(0);
                yield return null;
                Need(s.Deal==120 && s.Price(Bread.Cake)==192 && GateSays("할인해 팔기",156),
                    "Missing cake discount or sale total");
                foreach (var v in HoldOrder("딸기 케이크 120골드 · 우유 36골드")) yield return v;
                ShopClick("Shop door");
                yield return null;
                Need(s.Sales==156 && s.Cash==cake.cash+156-s.MilkCost && s.Report.cups==1 &&
                    s.Price(Bread.Cake)==192 && Says("이번만 할인 · 가격표 192골드 유지") &&
                    SlipSays("+156골드\n다음 가격 192골드","+156\n다음 192",hint:"매출 156 · 우유 원가 -3 · 잔액 +153"),
                    "Discount changed the next price or miscounted milk");
                foreach (var v in Live(8)) yield return v;
                foreach (var v in HoldOrder("매출 156 · 우유 원가 -3 · 잔액 +153")) yield return v;
                ShopClick("Shop door");
                Need(s.Completed==1 && s.Sales==156 && !hud.Blocked,"Repeated cake sale");

                cake.dining.post=new NeighbourPost{left=1,issue=1,bread=Bread.Cake,tip=2};
                s=Load(cake);
                Need(s.SetTag(Bread.Cake,160),"No cake price for the last letter");
                s.Advance(BakeryBusiness.Inspect);
                TickBakery(0);
                yield return null;
                Need(GateSays("할인해 팔기",158),"Missing tip in the discount");
                foreach (var v in HoldOrder("딸기 케이크 120 · 우유 36 · 팁 2")) yield return v;
                RepriceDuringPress(()=>Need(s.SetMilk(false),"Milk did not turn off"));
                Need(GateSays("할인해 팔기",122) && s.Letter.left==1,"Stale total or spent the tip");
                ShopClick("Shop door");
                Need(s.Sales==122 && s.Letter.left==0 && s.Report.cups==0,"Wrong price after a new tap");

                cake.dining.post=default;
                cake.opening=999999999;
                cake.cash=cake.opening-cake.materials;
                s=Load(cake);
                Need(s.SetTag(Bread.Cake,160),"Missing full-till price");
                s.Advance(BakeryBusiness.Inspect);
                TickBakery(0);
                yield return null;
                Need(s.Deal>0 && GateSays("손님 응대") && !s.Haggle(),"Advertised an impossible sale");
                ShopClick("Shop door");
                RevealOrder();
                Need(hud.Safe.GetComponentsInChildren<Image>().Any(v=>v.name=="Order picture" && v.sprite),
                    "A three-digit budget displaced the order picture");
                yield return null;
                Need(!KeyNamed("Till full").interactable && KeyNamed("Goodbye").interactable &&
                    Says("금고 가득 참"),"No explanation or alternative at a full till");
                CheckOrderInk();
                ShopClick("Goodbye");
                Need(s.Completed==1 && s.Sales==0 && s.Stock(Bread.Cake)==1,"Charged a departing guest");
            }

            // Two paid loaves from the first batch. The budget cannot cover 130%.
            var order=seed.Snapshot();
            order.stock[1]=order.made[1]=2;
            order.materials=10;
            order.cash=30;
            order.tags=s.Snapshot().tags;
            order.price[1]=1;
            var beforeTag=order.Copy();
            beforeTag.tags=null;
            beforeTag.price[1]=0;
            s=Load(beforeTag);
            Need(s.SetTag(Bread.Cheese,130) && !s.RecentChange.skipTicket,"Missing early price change");
            yield return null;
            foreach (var v in Live(68)) yield return v;
            Need(s.Deal==10 && s.Price(Bread.Cheese)==13,"No reaction at 130%");
            yield return "ui-trade-expensive";
            ShopClick("Calendar");
            yield return "ui-trade-deal";
            ShopClick("Quick help");
            foreach (var v in Live(3)) yield return v;
            Need(s.Sales==10 && s.Cash==40 && s.Price(Bread.Cheese)==13,"One-off offer changed tag");
            yield return "ui-trade-paid";
            ShopClick("Calendar");
            Need(Says("손님 반응") && Says("1/4명") && Says("치즈빵 1건 중 1건 판매 · 할인 1건"),
                "Missing the actual discount after the first guest");
            yield return "ui-trade-reaction";
            ShopClick("Read reaction");
            Need(s.RecentChange.receipts==10 && s.RecentChange.cheaper==1 && s.RecentChange.bought==1 &&
                Says("판매 1건 · 10골드") && Says("할인 1건") && Says("13골드 유지") &&
                Says("10골드로 복구") && Says("놓친 주문 없음"),
                "Expected tag instead of real receipts");
            RoundTrip();
            yield return "ui-trade-sample-price";
            ShopClick("Keep change");
            yield return null;
            ShopClick("Close page");
            for (int i=0;i<120 && !s.RecentChange.Complete;i++) TickBakery(1);
            Need(s.RecentChange.Complete && s.RecentChange.tooDear>0,"No refusals after price rise");
            RoundTrip();
            Need(Says("치즈빵 2건 중 1건 판매 · 날짜 눌러 보기"),"Missing sample completion notice");
            yield return "ui-trade-sample-done";
            ShopClick("Calendar");
            Need(Says("치즈빵 2건 중 1건 판매 · 예산 초과 1건") && Says("4/4명") &&
                Says("치즈빵 10→13골드 · 이 가격을 유지할까요?"),
                "Changed bread orders mixed with unrelated visitors or projections");
            Need(KeyNamed("Review decision").GetComponent<PaperSurface>().role==PaperRole.Primary &&
                Says("가격 비교"),"The decision has no direct action");
            yield return "ui-trade-sample-ready";
            int cashBeforeReview=s.Cash;
            var sampleBefore=s.RecentChange;
            ShopClick("Review decision");
            Need(Says("실제 반응") && Says("13골드 유지") && Says("10골드로 복구"),
                "Comparison and actual receipts must offer the same two prices");
            yield return null;
            ShopClick("Close page");
            Need(Says("가게 한눈에") && s.Cash==cashBeforeReview && sampleBefore.Equals(s.RecentChange),
                "Closing a quick comparison must leave the whole trial in place");
            yield return null;
            ShopClick("Review decision");
            yield return null;
            ShopClick("See reaction");
            Need(Says("놓친 주문 1건") && Says("예산 초과 1건") && !Says("품절 0건"),
                "A price rejection looks like missing stock");
            yield return "ui-trade-result-price";
            int keep=s.Cash;
            ShopClick("Undo change");
            Need(s.Cash==keep && s.Price(Bread.Cheese)==10 && s.RecentChange.guests==0 &&
                s.RecentChange.before==130 && s.RecentChange.after==100 && Says("10골드로 복구"),
                "Reversion rolled back cash, re-used old results or lost the price confirmation");
            yield return "ui-trade-reverted";
            ShopClick("Close page");

            // The counters have no remaining orders, but the last guest
            // has not left yet. Compare tomorrow without closing this day.
            s=Load(seed.Snapshot());
            for (int i=0;i<36*s.Guests && s.Completed<s.Guests;i++) TickBakery(1);
            Need(s.PreviewTomorrow && s.Day==1,"Could not pause at last guest");
            int waitForExit=-s.VisitTime;
            yield return null;
            ShopClick("Calendar");
            Need(Says("내일 치즈빵"),"The expired special is still offered");
            yield return "ui-trade-closing";
            ShopClick("Edit menu");
            yield return null;
            ShopClick("Recipe Cheese");
            var tomorrow=s.EstimateBoard(1<<(int)Bread.Cheese);
            Need(!s.Automatic && tomorrow.Buyers>0 && tomorrow.Uncovered>0 &&
                tomorrow.Buyers==5 && tomorrow.Margin==30 &&
                Says("내일 모두 구우면 5명 유지 · 이익 30 (-14)"),
                "No next-day menu forecast");
            yield return "ui-trade-evening-menu";
            ShopClick("Post menu");
            yield return null;
            ShopClick("Special");
            Need(Says("내일의 빵") && s.Special==Bread.None && Says("내일 원가 4   ·   개당 +6   ·   굽기 6초"),
                "Stale promotion or ingredient prices after the last ticket");
            yield return "ui-trade-evening-bread";
            ShopClick("Fine price");
            Need(Says("내일 치즈빵 가격 비교") && s.Day==1 && s.VisitTime==-waitForExit,
                "Opening the forecast advanced the business");
            yield return "ui-trade-evening-price";
            for (int i=0;i<3;i++)
            {
                ShopClick("Close page");
                yield return null;
            }
            TickBakery(waitForExit/1000f+.16f);
            Need(!hud.Blocked && s.Day==2 && s.Wanted==Bread.Cheese &&
                s.EstimateBoard(s.MenuSelection).Equals(tomorrow),"Forecast differs from next day");
            yield return "ui-trade-fresh-day";

            order.tags=null;
            order.price[1]=0;
            // The visitor can pay while a finger is down. Releasing that finger
            // must not activate the next action, even on an unchanged UI object.
            foreach (var id in new[] { "Shop door", "Order" })
            {
                s=Load(order);
                for (int i=0;i<41;i++) TickBakery(.05f);
                yield return null;
                Need(s.CanServe,"Cannot start tap on "+id);
                var key=hud.Safe.GetComponentsInChildren<Button>().Single(b=>b.name==id);
                var touch=new PointerEventData(EventSystem.current) {pointerId=3, eligibleForClick=true};
                ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerDownHandler);
                for (int i=0;i<21;i++) TickBakery(.05f);
                ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerClickHandler);
                Need(!hud.Blocked && s.Completed==1 && s.Sales==10 && s.Report.assists==0,
                    "Release followed a different order on "+id);
            }
            s=Load(order);
            yield return null;
            foreach (var v in Live(41)) yield return v;
            const string cheeseQuote="치즈빵 10골드 · 짧게 눌러 건네기";
            Need(s.CanServe && GateSays("빵 건네기",10) && SlipSays("치즈빵\n눌러서 건네기","치즈빵\n건네기","빵\n건네기",cheeseQuote),
                "No early service");
            yield return "ui-trade-serve";
            if (uiReview && !tradeFilm)
            {
                foreach (var v in HoldOrder(cheeseQuote)) yield return v;
                ReleaseKey(PantryButton.HoldSeconds,true,"Order");
                Need(s.Sales==0 && s.OnDisplay==2,"Sold on release before Update");
                ReleaseKey(PantryButton.HoldSeconds-.001f,false,"Order");
                Need(s.Sales==10 && s.Completed==1 && s.Report.assists==1 && s.Stock(Bread.Cheese)==1,
                    "The first tap after a hold did not hand over exactly one loaf");
                s=Load(order);
                foreach (var v in Live(41)) yield return v;
                yield return null;
            }
            var cat=(Vector2)lens.WorldToScreenPoint(bakery.Visitor.position+Vector3.up*.45f);
            Pointer(cat,true);
            for (int i=0;i<21;i++) TickBakery(.05f);
            // A guest walking away must not expose a till or a walk target to the release.
            bakeryInput.Pointer(cat,false,true,Safe,HitsHud);
            Need(!hud.Blocked && owner.Pending==0 && !owner.ManualRoute && s.Completed==1 &&
                s.Sales==10 && s.Report.assists==0,"Release passed through a departing guest");
            s=Load(order);
            for (int i=0;i<41;i++) TickBakery(.05f);
            yield return null;
            cat=(Vector2)lens.WorldToScreenPoint(bakery.Visitor.position+Vector3.up*.45f);
            Pointer(cat,true);
            Pointer(cat,false,true);
            foreach (var v in Live(3)) yield return v;
            Need(s.Report.assists==1 && s.Sales==10 && !s.Serve() && !hud.Blocked,"Hand delivery failed");
            RoundTrip();
            yield return "ui-trade-arc";
            foreach (var v in Live(20)) yield return v;
            Need(s.SetTag(Bread.Cheese,130),"Price comparison");
            for (int i=0;i<3400 && s.Day==1;i++) TickBakery(.05f);
            Need(s.Day==2 && s.Yesterday.assists==1 && s.Yesterday.empty>0 && s.Yesterday.tooDear>0,"Report lost");
            ShopClick("Ledger");
            yield return "ui-trade-day";
            RoundTrip();
            ShopClick("Last shift");
            var receipt=s.Yesterday;
            Need(receipt.priceMiss==Bread.Cheese && receipt.stockMiss==Bread.Croissant &&
                Says("빵값 13골드 · 예산 12골드"),"Lost the last declined ticket");
            yield return "ui-trade-misses";
            // Read the settled cash components, including the costs of
            // batches started while the previous guest was leaving.
            int openingCash=s.Cash;
            ShopClick("Review money");
            yield return null;
            CheckOrderInk();
            CheckReview(hud.Safe.GetComponentsInChildren<PaperSurface>());
            Need(Says("영업 비용") && Says($"재료비 {s.YesterdayMaterials}골드") &&
                Says("직접 서빙 1명") &&
                !Says("팁 0골드 포함") && !Says("우유 0잔 · 0골드 포함") && !Says("급여 0골드") &&
                s.Cash==openingCash && s.Sales==0 && s.Yesterday.Equals(receipt),
                "Opening the statement posted another receipt");
            ShopClick("Close page");
            yield return null;
            Need(hud.ActivePage=="Review" && Says("가격 비교") && Says("보충 목표 보기"),
                "Closing the statement lost the order list");
            ShopClick("Review price");
            yield return "ui-trade-reprice";
            var earlierSample=s.RecentChange;
            int earlierCash=s.Cash;
            Need(Says("돌아가기") && Says("변경 없음") && !KeyNamed("Apply price").interactable &&
                Says("어제 예산") && Says("12골드 보기") && s.CompareLostOrder(Bread.Cheese,out _),
                "Cannot try yesterday's budget");
            ShopClick("Try budget");
            yield return null;
            Need(Says("되돌리기") && Says("취소") && Says("12골드로 바꾸기") && KeyNamed("Apply price").interactable &&
                Says("적정가 10골드   ·   120%   ·   13 → 12골드") &&
                s.Price(Bread.Cheese)==13 && s.Yesterday.Equals(receipt) && s.RecentChange.Equals(earlierSample) &&
                earlierCash==s.Cash && s.Sales==0,"A comparison was booked as a sale or changed the tag");
            Need(s.FirstBuyerBelow(Bread.Cheese,120,out var lowerTag,out var possible) &&
                lowerTag==10 && possible.Buyers>0 && possible.Uncovered>0 &&
                Says($"어제 예산 12골드도 0명 · 10골드면 {possible.Buyers}명 · {possible.Uncovered}개 부족"),
                "Yesterday's quote failed to explain today's empty demand");
            yield return "ui-trade-try-budget";
            bool ChosenQuote(string key,int amount)
            {
                var button=KeyNamed(key);
                var words=button.GetComponentsInChildren<Text>();
                return !button.GetComponent<PaperSurface>().Chosen &&
                    words.Any(t=>t.text=="되돌리기") && words.Any(t=>t.text.EndsWith("골드로")) &&
                    Says(amount+"골드로 바꾸기");
            }
            Need(Says("10골드 보기") && Says($"수요 {possible.Buyers}명") && ChosenQuote("Try budget",12),
                "Quick previews lost the reach, source or selected price");
            ShopClick("Try demand");
            yield return null;
            Need(Says("구매 의향") && Says("보충 시 이익") &&
                Says("준비 1개 · 2개 더 필요 · 예산 초과 2명"),"A buyer was presented as prepared stock");
            Need(ChosenQuote("Try demand",10) && !ChosenQuote("Try budget",12) && Says("되돌리기") && Says("어제 예산") && Says("12골드 보기") &&
                s.Price(Bread.Cheese)==13 &&
                s.Yesterday.Equals(receipt) && s.Cash==earlierCash,"Preview posted or rewrote a historical ticket");
            ShopClick("Try demand");
            yield return null;
            Need(!KeyNamed("Apply price").interactable && Says("변경 없음") && Says("10골드 보기") &&
                Says("원가 뺀 이익") && !Says("보충 시 이익") && !Says("되돌리기"),"No return to original price");
            ShopClick("Try demand");
            yield return null;
            Need(Says($"적정가 10골드   ·   100%   ·   13 → {lowerTag}골드") &&
                Says($"{possible.Buyers}/{possible.Requests}명") && Says($"{possible.Margin}골드") &&
                s.RecentChange.Equals(earlierSample) && s.Sales==0,"An exploratory discount changed the shop");
            yield return "ui-trade-next-buyer";
            ShopClick("Try budget");
            yield return null;
            ShopClick("Try budget");
            yield return null;
            Need(Says("12골드 보기") && !KeyNamed("Apply price").interactable &&
                s.RecentChange.Equals(earlierSample),"The original price didn't return");
            ShopClick("Try budget");
            yield return null;
            ShopClick("Undo price");
            yield return null;
            Need(hud.ActivePage=="Review" && s.Price(Bread.Cheese)==13 &&
                s.RecentChange.Equals(earlierSample),"Cancelled budget trial didn't return to the report");
            ShopClick("Review price");
            yield return null;
            var heldPrice=hud.Safe.GetComponentInChildren<PaperTrack>();
            var boundsPrice=BoundsOf(heldPrice);
            var priceFinger=new PointerEventData(EventSystem.current)
                { pointerId=32,position=new Vector2(boundsPrice.xMax-1,boundsPrice.center.y) };
            ExecuteEvents.Execute(heldPrice.gameObject,priceFinger,ExecuteEvents.pointerDownHandler);
            OtherFinger("Apply price");
            OtherFinger("Cheaper");
            OtherFinger("Try budget");
            OtherFinger("Try demand");
            Need(heldPrice.value==9 && s.Price(Bread.Cheese)==13,"Saved an unfinished price");
            ExecuteEvents.Execute(heldPrice.gameObject,priceFinger,ExecuteEvents.pointerUpHandler);
            heldPrice.value=6;
            ShopClick("Cheaper");
            yield return null;
            Need(Says("되돌리기"),"Step and quick trial diverged");
            ShopClick("Try budget");
            yield return null;
            ShopClick("Try budget");
            yield return null;
            ShopClick("Apply price");
            yield return null;
            ShopClick("Fine price");
            yield return null;
            Need(!hud.Safe.GetComponentsInChildren<Button>().Any(x=>x.name=="Try budget") &&
                Says("10골드 보기") && s.Price(Bread.Cheese)==12 && s.RecentChange.before==130 && s.RecentChange.after==120,
                "Already matched budget was proposed twice");
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            yield return null;
            Need(s.Price(Bread.Cheese)==12 && s.Yesterday.Equals(receipt) && Says("빵값 13골드 · 예산 12골드"),
                "Today's price rewrote yesterday's tag");
            int beforeGoal=s.Goal(Bread.Croissant);
            ShopClick("Review stock");
            Need(hud.ActivePage=="Target" && Says("변경 없음") && Says("돌아가기") &&
                !KeyNamed("Set target").interactable && s.Goal(Bread.Croissant)==beforeGoal,
                "Review did not open the correct target directly");
            yield return "ui-trade-target";
            var track=hud.Safe.GetComponentInChildren<PaperTrack>();
            var trackArea=BoundsOf(track);
            var drag=new PointerEventData(EventSystem.current)
                { position=new Vector2(trackArea.xMax-1,trackArea.center.y),pointerId=3 };
            var stray=new PointerEventData(EventSystem.current)
                { position=new Vector2(trackArea.xMin+1,trackArea.center.y),pointerId=4 };
            var ray=new List<RaycastResult>();
            EventSystem.current.RaycastAll(drag,ray);
            Need(ray.Count>0 && ray[0].gameObject==track.gameObject,"Covered stock slider");
            ExecuteEvents.Execute(track.gameObject,drag,ExecuteEvents.pointerDownHandler);
            OtherFinger("Set target");
            OtherFinger("Close page");
            Need(hud.ActivePage=="Target" && s.Goal(Bread.Croissant)==beforeGoal,"Applied a moving target");
            drag.eligibleForClick=true;
            hud.InterruptTouch();
            Need(!drag.eligibleForClick && !track.Knob.Pressed,"No release on focus loss");
            ExecuteEvents.Execute(track.gameObject,drag,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(track.gameObject,stray,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(track.gameObject,stray,ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(track.gameObject,stray,ExecuteEvents.pointerUpHandler);
            Need(track.Knob.Pressed && track.value==s.Capacity && BoundsOf(track)==trackArea &&
                s.Goal(Bread.Croissant)==beforeGoal,"Stock slider lost its owner or spent stock");
            yield return "ui-trade-target-full";
            drag.position=stray.position;
            ExecuteEvents.Execute(track.gameObject,drag,ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(track.gameObject,drag,ExecuteEvents.pointerUpHandler);
            Need(!track.Knob.Pressed && track.value==0 && Says("이 빵은 직접 구울 때만 만들어요.") &&
                Says("취소") && Says("목표 0개로 변경") && KeyNamed("Set target").interactable,
                "Could not drag back to manual baking");
            yield return "ui-trade-target-zero";
            ShopClick("Keep target");
            Need(hud.ActivePage=="Review" && s.Goal(Bread.Croissant)==beforeGoal &&
                s.Cash==earlierCash && s.Yesterday.Equals(receipt),"Cancelled preview changed the report");
            yield return null;
            ShopClick("Review stock");
            yield return null;
            ShopClick("Fewer loaves");
            Need(s.Goal(Bread.Croissant)==beforeGoal && Says("지금 목표 2개   ·   새 목표 1개"),
                "Reducing the goal changed the till");
            yield return "ui-trade-target-less";
            ShopClick("More loaves");
            yield return null;
            ShopClick("More loaves");
            yield return "ui-trade-target-more";
            ShopClick("Set target");
            Need(s.Goal(Bread.Croissant)==beforeGoal+1,"Changed the wrong target");
            yield return "ui-trade-restock";
            ShopClick("Goal");
            yield return null;
            ShopClick("Keep target");
            yield return null;
            Need(hud.ActivePage=="Price" && s.Goal(Bread.Croissant)==beforeGoal+1,
                "A later recipe reused the previous report shortcut");
            ShopClick("Close page");
            Need(s.Yesterday.Equals(receipt) && Says("준비 0개 · 보충 목표 3개"),"No feedback after restock");
            yield return "ui-trade-revised";
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            Need(!hud.Blocked,"Trapped in the report");
            var historic=s.Snapshot();
            historic.previous=new CounterReport { tooDear=receipt.tooDear, empty=receipt.empty };
            s=Load(historic);
            yield return null;
            ShopClick("Ledger");
            yield return null;
            ShopClick("Last shift");
            Need(Says("이전 장부에는 빵 이름이 없어요"),"Invented a missing ticket");
            yield return "ui-trade-totals";
            ShopClick("Back to policy");
            yield return null;
            ShopClick("Close page");

            // Test the one-cause form too. The very same goal, opened
            // directly from a receipt or from a recipe, has different back
            // destinations. Only this fixture has a known stock example.
            var rollOnly=s.Snapshot();
            rollOnly.previous=new CounterReport { empty=receipt.empty, stockMiss=receipt.stockMiss };
            rollOnly.automatic=true;
            rollOnly.targets[(int)Bread.Croissant]=0;
            s=Load(rollOnly);
            yield return null;
            ShopClick("Ledger");
            yield return null;
            ShopClick("Last shift");
            yield return null;
            int savedCash=s.Cash;
            Need(Says("크루아상   ·   품절") && s.ReviewOrders(Bread.Croissant).CanRestart &&
                KeyNamed("Review stock").GetComponent<PaperSurface>().role==PaperRole.Primary &&
                !hud.Safe.GetComponentsInChildren<Button>().Any(b=>b.name=="Review price"),
                "The only actionable record should point to croissant supply");
            ShopClick("Review stock");
            yield return null;
            ShopClick("More loaves");
            yield return null;
            ShopClick("Close page");
            yield return null;
            Need(hud.ActivePage=="Review" && s.Cash==savedCash && s.Goal(Bread.Croissant)==0,
                "Closing a direct restock preview applied the target");
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            RoundTrip();

            var list=seed.Snapshot();
            list.unlocked=120; // all four recipe studies
            list.known=384;    // both hidden pairs
            s=Load(list);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Edit menu");
            yield return "ui-trade-board";
            ShopClick("Recipe Croissant");
            yield return "ui-trade-sample";
            Need(s.MenuSelection==0 && s.Wanted==Bread.Cheese && Says("모두 구우면 4명 유지 · 이익 44 (+18)"),
                "Board preview changed a ticket or hid the profit difference");
            ShopClick("Recipe Melon");
            yield return null;
            ShopClick("Recipe Cookie");
            yield return "ui-trade-three";
            ShopClick("Recipe Baguette");
            yield return null;
            ShopClick("Post menu");
            Need(BakeryBusiness.MenuCount(s.MenuSelection)==3 && !s.Listed(Bread.Baguette) &&
                s.Listed(Bread.Cookie) && s.Wanted==Bread.Croissant,"Wrong choice posted");
            RoundTrip();
            yield return "ui-trade-posted";
            ShopClick("Edit menu");
            yield return "ui-trade-current";
            ShopClick("Recipe Croissant");
            yield return null;
            ShopClick("Close page");
            Need(s.Listed(Bread.Croissant),"Closing the menu posted pending edits");
            yield return null;
            ShopClick("Close page");
            list.floor=2;
            list.dining.menu=2+4+8+16+32+128+256;
            var cafeList=list.Copy();
            cafeList.dining.moreTables=true;
            s=Load(cafeList);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Edit menu");
            Need(s.MenuCapacity==7 && BakeryBusiness.MenuCount(s.MenuSelection)==7,"Menu expansion");
            yield return "ui-trade-seven";
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            foreach (var v in Live(68)) yield return v;
            yield return null;
            var oldTicket=s.Wanted;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Edit menu");
            yield return null;
            ShopClick("Recipe Cheese");
            yield return null;
            ShopClick("Post menu");
            Need(s.RecentChange.kind==ChangeKind.Menu && s.RecentChange.skipTicket &&
                s.Wanted==oldTicket && !s.Listed(Bread.Cheese),"Existing ticket was rewritten");
            Need(s.OfferMilk && Says("가게 한눈에") && Says("손님 반응") && Says("0/4명"),"Test needs both the milk and reaction shortcuts");
            yield return "ui-trade-board-change";
            ShopClick("Read reaction");
            Need(Says("새 손님을 기다려요") && Says("이미 받은 주문은 빼고 다음 손님부터 세요.") &&
                !Says("놓친 주문 없음"),"An earlier ticket was used as evidence for the new menu");
            yield return "ui-trade-sample-board";
            ShopClick("Keep change");
            yield return null;
            ShopClick("Close page");
            for (int i=0;i<90 && s.RecentChange.guests==0;i++) TickBakery(1);
            Need(s.RecentChange.empty==1 && s.RecentChange.guests==1 && s.Missed==2,"Old order counted against new menu");
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Read reaction");
            RoundTrip();
            Need(Says("주문한 빵 판매 없음") && Says("품절 1건") && Says("보충 목표를 확인해 보세요"),
                "A missing loaf looks like a price rejection");
            yield return "ui-trade-result-menu";
            ShopClick("Undo change");
            Need(Says("가게 한눈에") && s.MenuSelection==list.dining.menu && s.Missed==2 && s.Cash==list.cash,
                "Menu reversion hid the title or rolled back sales");
            yield return "ui-trade-menu-back";
            ShopClick("Close page");

            var manual=list.Copy();
            manual.automatic=true;
            manual.dining.menu=0;
            manual.targets[(int)Bread.Cheese]=manual.targets[(int)Bread.Croissant]=0;
            s=Load(manual);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Edit menu");
            var seven=new[] { Bread.Cheese,Bread.Croissant,Bread.Melon,Bread.Baguette,Bread.Donut,Bread.Pudding,Bread.Cookie };
            foreach (var id in seven)
            {
                yield return null;
                ShopClick("Recipe "+id);
            }
            Need(Says("판매 최대 0명 유지 · 이익 0 유지 · 7종 목표 0개"),
                "A board with no automatic goals overstates sales or omits the shortage");
            yield return "ui-trade-review-goals";
            ShopClick("Post menu");
            Need(Says("보충 없이 최대 0명 · 빵을 누르면 목표가 1개가 돼요."),"Oversold a manual menu");
            yield return "ui-trade-supply";
            foreach (var id in seven)
            {
                ShopClick("Recipe "+id);
                yield return null;
            }
            Need(Says("목표 1개씩 7종 · 판매 최대 0→7명 · 진열 1칸 부족") && s.MenuSelection==0 && s.Goal(Bread.Cheese)==0,"Goals preview");
            yield return "ui-trade-overfull";
            ShopClick("Close page");
            yield return null;
            ShopClick("Post menu");
            yield return null;
            ShopClick("Post goals");
            Need(s.MenuSelection==list.dining.menu && s.ManualItems(s.MenuSelection)==s.MenuSelection,
                "Cancel or keep manual");
            yield return null;
            ShopClick("Edit menu");
            yield return null;
            ShopClick("Post menu");
            yield return null;
            ShopClick("Recipe Cheese");
            yield return null;
            ShopClick("Recipe Cookie");
            yield return null;
            ShopClick("Recipe Cookie");
            yield return null;
            ShopClick("Recipe Melon");
            yield return "ui-trade-assort";
            ShopClick("Post goals");
            Need(s.Refill().Count==1 && s.Refill().Id==Bread.Cheese && s.Goal(Bread.Melon)==1 &&
                s.Goal(Bread.Cookie)==0 && s.Cash==manual.cash,"Selective top up");
            RoundTrip();
            yield return "ui-trade-new-goals";
            ShopClick("Close page");

            // The owner took melon bread off the board with a full paid case.
            // No substitute fits. Letting one shopper leave is an explicit cost.
            var packed=seed.Snapshot();
            packed.automatic=true;
            packed.dining.menu=2;
            packed.unlocked=8;
            packed.made[3]=packed.stock[3]=6;
            packed.materials=6*seed.Cost(ShopMenu.Get(Bread.Melon));
            packed.opening=packed.cash+packed.materials;
            packed.visitTime=BakeryBusiness.Visit+100;
            s=Load(packed);
            ReopenShop(30);
            s=owner.Store;
            Need(s.ReturnSlip.Pending && s.ReturnSlip.sold==0 && s.Stranded==Bread.Melon,
                "Could not recover the packed case");
            yield return "ui-trade-return-stock";
            ShopClick("Return action");
            Need(!s.ReturnSlip.Pending && s.Stock(Bread.Melon)==6 && s.Completed==0 && hud.ActivePage=="Advice",
                "Return accepted a trade on the player's behalf");
            yield return null;
            ShopClick("Close page");
            s=Load(packed);
            yield return null;
            Need(s.Stranded==Bread.Melon && s.Substitute==Bread.None && s.InspectCounter().Action==Suggestion.Introduce,
                "Bad substitute advice");
            ShopClick("Calendar");
            yield return "ui-trade-stranded";
            ShopClick("Quick help");
            yield return "ui-trade-introduce";
            ShopClick("Keep guest");
            Need(s.Completed==0 && s.Sales==0 && hud.ActivePage=="Advice","Cancel sent a shopper away");
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Shop door");
            RevealOrder();
            yield return "ui-trade-last-option";
            ShopClick("Window pick");
            yield return null;
            ShopClick("Send and introduce");
            Need(s.Sales==0 && s.Missed==1 && s.Upcoming(1)==Bread.Melon && s.Stock(Bread.Melon)==6,"Free sale");
            RoundTrip();
            foreach (var t in Live(49)) yield return t;
            Need(s.Wanted==Bread.Melon && s.WindowPick==Bread.Melon && s.MenuSelection==2,"Lost window pick");
            yield return "ui-trade-pick";
            foreach (var t in Live(64)) yield return t;
            Need(s.WindowPick==Bread.None && s.LastSale==Bread.Melon && s.Sales==30 && s.Stock(Bread.Melon)==5 &&
                s.MenuSelection==2 && s.Upcoming(1)==Bread.Cheese,"Introduction changed the board");
            RoundTrip();
            yield return "ui-trade-open-slot";
            packed.price[3]=1;
            packed.tags=new int[ShopMenu.Slots];
            packed.tags[3]=160;
            s=Load(packed);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Quick help");
            Need(!s.PickInBudget(Bread.Melon),"Over budget window pick");
            yield return "ui-trade-risk";
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");

            var dawn=seed.Snapshot();
            dawn.dining.post.elapsed=BakeryBusiness.PostInterval-150;
            dawn.stock[1]=dawn.made[1]=1;
            dawn.materials=5;
            dawn.cash=35;
            s=Load(dawn);
            foreach (var v in Live(5)) yield return v;
            bool DayIcon(Sprite symbol) => KeyNamed("Day").GetComponent<PaperSurface>().Face
                .Find("Tool").GetComponent<Image>().sprite==symbol && KeyNamed("Day").GetComponentInChildren<Text>().text=="장부";
            Need(s.HasLetter && !hud.Blocked && DayIcon(art.theme.letter),"Missing mail on the ledger");
            yield return "ui-trade-inbox";
            ShopClick("Day");
            Need(KeyNamed("Open letter").GetComponentInChildren<Text>().text=="편지","Unlabelled letter");
            yield return "ui-trade-unread";
            ShopClick("Open letter");
            Need(Says("주문 2명 · 구매 예상 2명") && Says("주문 2명 · 구매 예상 1명") &&
                Says("진열 1개 · 준비 중 0개") && Says("진열 0개 · 준비 중 0개"),
                "Missing order, price or stock comparison");
            yield return "ui-trade-invite";
            ShopClick("First choice");
            Need(!s.HasLetter && s.Cash==35 && s.Letter.left==4 && !s.Answer(0,true),"Letter gave money");
            RoundTrip();
            foreach (var v in Live(58)) yield return v;
            Need(s.Cash==47 && s.Letter.left==3 && s.Report.neighbour==2 && DayIcon(art.Tool("book")),
                "Missing regular or stale envelope after reload");
            Need(SlipSays("+12골드\n팁 2골드 포함","+12\n팁 2 포함"),"Letter tip counted twice or lost in price");
            yield return "ui-trade-loyal";
            ShopClick("Calendar");
            yield return null;
            ShopClick("Letter");
            yield return "ui-trade-replied";
            ShopClick("Return to counter");
            yield return null;

            if (uiReview && !tradeFilm)
            {
                // After the last eligible checkout, the tip on that ticket
                // remains visible until the guest leaves, never on the next.
                var last=seed.Snapshot();
                last.stock[1]=last.made[1]=2;
                last.materials=10;
                last.cash=30;
                last.dining.post=new NeighbourPost {issue=1, left=1, bread=Bread.Cheese, tip=2};
                s=Load(last);
                Need(s.PostMenu(1<<(int)Bread.Cheese),"Missing single-item menu");
                foreach (var v in Live(62)) yield return v;
                Need(s.Letter.left==0 && s.Letter.tip==0 && SlipSays("+12골드\n팁 2골드 포함","+12\n팁 2 포함"),
                    "Final tip lost when invitation expired");
                foreach (var v in Live(102)) yield return v;
                Need(s.Served==2 && s.Sales==22 && SlipSays("+10골드","+10") && !SlipSays("+12골드\n팁 2골드 포함","+12\n팁 2 포함"),
                    "Previous sale leaked into another ticket");
            }

            var window=seed.Snapshot();
            window.day=2;
            window.dining.moreTables=true;
            window.made[1]=window.stock[1]=1;
            window.opening=window.cash+4;
            window.materials=4;
            s=Load(window);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Milk sets");
            Need(s.OfferMilk && s.MilkCost==3,"No milk offer");
            yield return "ui-trade-milk";
            ShopClick("Change sets");
            Need(!s.OfferMilk && s.Cash==40,"Milk switch changed sales");
            RoundTrip();
            yield return "ui-trade-plain";
            ShopClick("Change sets");
            yield return null;
            ShopClick("Leave sets");
            yield return null;
            ShopClick("Close page");
            foreach (var v in Live(42)) yield return v;
            const string setQuote="치즈빵 10골드 · 우유 4골드";
            Need(s.CanServe && GateSays("세트 건네기",14) &&
                (Says("빵 10\n우유 4") || Says("빵 10 · 우유 4")) &&
                SlipSays("치즈빵\n우유 세트 건네기","치즈빵\n세트 건네기","세트\n건네기",setQuote),
                "Missing set handoff");
            yield return "ui-trade-serving";
            if (uiReview && !tradeFilm)
            {
                foreach (var v in HoldOrder(setQuote)) yield return v;
                RepriceDuringPress(()=>Need(s.SetMilk(false),"Missing milk policy"));
                Need(GateSays("빵 건네기",10) && s.SetMilk(true),"Stale milk total");
                TickBakery(0);
            }
            ShopClick("Shop door");
            Need(s.Report.cups==1 && s.Cash==51 && s.Materials==7 && s.Sales==14,"Milk sold twice");
            Need(SlipSays("+14골드\n우유 원가 -3골드","+14\n우유 원가 -3",hint:"매출 14 · 우유 원가 -3 · 잔액 +11"),
                "Receipt must separate revenue from the cost of milk");
            if (uiReview && !tradeFilm)
            {
                foreach (var v in Live(8)) yield return v;
                foreach (var v in HoldOrder("매출 14 · 우유 원가 -3 · 잔액 +11")) yield return v;
            }
            RoundTrip();
            foreach (var v in Live(7)) yield return v;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Milk sets");
            yield return "ui-trade-cups";
            ShopClick("Leave sets");
            yield return null;
            ShopClick("Close page");
            yield return null;

            var staffed=seed.Snapshot();
            staffed.day=4;
            staffed.floor=1;
            staffed.cash=staffed.opening=400;
            staffed.dining.moreTables=true;
            s=Load(staffed);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Next project");
            yield return "ui-trade-hire";
            ShopClick("Invest now");
            foreach (var v in Live(15)) yield return v;
            Need(s.Staff==1 && s.Cashier==0 && !hud.Blocked,"No cashier after hiring");
            yield return "ui-trade-welcome";
            TapWing(0);
            yield return null;
            ShopClick("Schedule");
            yield return "ui-trade-roles";
            Button KeyNamed(string name) => hud.Safe.GetComponentsInChildren<Button>().Single(x=>x.name==name);
            var face=KeyNamed("Assign 0");
            var p=BoundsOf(face).center;
            var q=BoundsOf(KeyNamed("Slot Baking")).center;
            var swap=new PointerEventData(EventSystem.current) { pointerId=4,position=p,pressPosition=p,eligibleForClick=true };
            ExecuteEvents.Execute(face.gameObject,swap,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(face.gameObject,swap,ExecuteEvents.beginDragHandler);
            int arrival=s.VisitTime;
            for (int i=1;i<=10;i++)
            {
                swap.position=Vector2.Lerp(p,q,Mathf.SmoothStep(0,1,i/10f));
                ExecuteEvents.Execute(face.gameObject,swap,ExecuteEvents.dragHandler);
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            Need(!swap.eligibleForClick && s.VisitTime==arrival+500,"Paused or duplicated assignment");
            Need(Says("쿠키 · 반죽   다음 판 반죽 1.5초 → 1.0초") && s.Cashier==0,
                "Hover changed the assignment or skipped its effect");
            yield return "ui-trade-drag";
            ExecuteEvents.Execute(face.gameObject,swap,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(face.gameObject,swap,ExecuteEvents.endDragHandler);
            Need(s.Baker==0 && s.Cashier<0,"Drag did not assign baking duty");
            yield return "ui-trade-baker";
            ShopClick("Slot Register");
            yield return null;
            ShopClick("Go to work");
            Need(s.Cashier==0 && !hud.Blocked,"Switch back");
            Need(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead(),"No team dough");
            s.Advance(s.Remaining);
            Need(s.UseOven(),"No team oven");
            s.Advance(s.Remaining);
            Need(s.UseOven() && s.Display() && s.SetTag(Bread.Cheese,150),"No team display");
            for (int i=0;i<150 && s.ClerkSales==0;i++)
            {
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            Need(s.ClerkSales==1 && s.Price(Bread.Cheese)==15 && s.Sales-s.Report.drinks==13 &&
                s.Report.cups==1 && s.Report.drinks==4,"Clerk did not match the bread budget and milk order");
            foreach (var v in Live(4)) yield return v;
            yield return "ui-trade-clerk";
            RoundTrip();

            // A tired clerk takes a moment to match a regular tag. That wait is not a rejection.
            var delay=order.Copy();
            delay.floor=delay.staff=1;
            delay.team[0].fatigue=85*BakeryBusiness.WorkPerPoint;
            delay.price[1]=1;
            s=Load(delay);
            for (int i=0;i<62;i++) TickBakery(.05f);
            yield return null;
            Need(s.Customer==BuyerStep.Waiting && s.Deal==0 && s.Cashier==0 &&
                SlipSays("쿠키가 계산 중이에요","쿠키\n계산 중"),"Misreported a slow checkout as a lost sale");
            yield return "ui-trade-register";
            foreach (var v in Live(15)) yield return v;
            Need(s.ClerkSales==1 && s.Sales==10 && s.Report.tooDear==0,"Delayed checkout billed twice");

            var rota=staffed.Copy();
            rota.floor=rota.staff=2;
            rota.team[1].fatigue=85*BakeryBusiness.WorkPerPoint;
            s=Load(rota);
            Need(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead(),"No test batch");
            s.Advance(s.Remaining);
            Need(s.UseOven(),"No tray for the runner");
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow);
            Need(s.Runner==1 && s.AtWorkWithTray(1),"Runner did not pick up");
            TickBakery(0);
            yield return null;
            TapWing(0);
            yield return null;
            ShopClick("Schedule");
            yield return null;
            var runner=KeyNamed("Assign 1");
            var slot=KeyNamed("Slot Serving");
            Need(!runner.interactable && !slot.interactable && Says("빵 옮기는 중"),"Unprotected runner");
            yield return "ui-trade-in-transit";
            foreach (var v in Live(64)) yield return v;
            Need(s.Delivery.Empty && !runner.interactable,"A swap interrupted the way back");
            foreach (var v in Live(30)) yield return v;
            Need(runner.interactable && slot.interactable,"Tray lock persisted after the return");

            // An interrupted drag, e.g. the second finger of a pinch, must not
            // promote the selected employee or change a different assignment.
            var one=KeyNamed("Assign 0");
            var two=KeyNamed("Assign 1");
            var first=new PointerEventData(EventSystem.current) { pointerId=9,position=BoundsOf(one).center };
            var second=new PointerEventData(EventSystem.current) { pointerId=10,position=BoundsOf(two).center };
            ExecuteEvents.Execute(one.gameObject,first,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(two.gameObject,second,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(one.gameObject,first,ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(two.gameObject,second,ExecuteEvents.beginDragHandler);
            Need(one.GetComponent<RosterDrag>().Dragging && !two.GetComponent<RosterDrag>().Dragging,"Two roster drags");
            second.position=BoundsOf(KeyNamed("Slot Rest")).center;
            ExecuteEvents.Execute(two.gameObject,second,ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(two.gameObject,second,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(two.gameObject,second,ExecuteEvents.pointerClickHandler);
            OtherFinger("Slot Rest");
            first.position=Vector2.zero;
            ExecuteEvents.Execute(one.gameObject,first,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(one.gameObject,first,ExecuteEvents.endDragHandler);
            // The OS can suspend while a valid destination is highlighted.
            first.position=BoundsOf(one).center;
            ExecuteEvents.Execute(one.gameObject,first,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(one.gameObject,first,ExecuteEvents.pointerExitHandler);
            ExecuteEvents.Execute(one.gameObject,first,ExecuteEvents.beginDragHandler);
            first.position=BoundsOf(KeyNamed("Slot Rest")).center;
            ExecuteEvents.Execute(one.gameObject,first,ExecuteEvents.dragHandler);
            var restPaper=KeyNamed("Slot Rest").GetComponent<PaperSurface>();
            Need(one.GetComponent<RosterDrag>().Dragging && restPaper.Chosen &&
                restPaper.fill==Pigment.Mint500,"Fast drag lost its destination");
            hud.InterruptTouch();
            Need(restPaper && !restPaper.Chosen && restPaper.fill==Pigment.Cream200,
                "Interrupted drag repainted an unselected job");
            Need(!one.GetComponent<RosterDrag>().Dragging,"Lost focus while dragging");
            ExecuteEvents.Execute(one.gameObject,first,ExecuteEvents.endDragHandler);
            Need(s.Runner==1 && s.Cashier==0,"Cancelled assignment committed");
            ShopClick("Assign 1");
            yield return "ui-trade-on-duty";
            ShopClick("Slot Rest");
            yield return null;
            Need(s.Role(1)==Duty.Rest && s.Role(0)==Duty.Register,"Both cats moved to rest");
            yield return "ui-trade-at-rest";
            var energy=s.Fatigue(1);
            foreach (var v in Live(22)) yield return v;
            Need(s.Fatigue(1)<energy && s.Role(1)==Duty.Rest,"Rest time stopped with the roster open");
            ShopClick("Slot Register");
            Need(s.Cashier==1 && s.Role(0)==Duty.Rest,"Shift exchange failed");
            yield return "ui-trade-rotate";
            ShopClick("Go to work");
            RoundTrip();

            // A near-graduation shop. Earn the last two stamps through an
            // actual checkout, then use the roster without charging the shop.
            var trained=seed.Snapshot();
            trained.floor=trained.staff=2;
            trained.made[1]=trained.stock[1]=1;
            trained.materials=5;
            trained.cash=95;
            trained.opening=100;
            trained.team[0].practice=new Practice { register=10,pantry=24 };
            trained.team[1].practice=new Practice { shelf=48, dough=8 };
            s=Load(trained);
            foreach (var v in Live(61)) yield return v;
            Need(s.ClerkSales==1 && s.Record(0).register==12 && s.Record(0).Pin==0 &&
                Says("쿠키 · 계산 배지 획득"),"Did not earn the first pin at the till");
            yield return "ui-trade-pin-earned";
            RoundTrip();
            TapWing(0);
            yield return null;
            ShopClick("Worker 0");
            yield return null;
            ShopClick("Skill pins");
            Need(hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("금배지까지 18번")),
                "The small notebook lost the remaining doubled stamps");
            yield return "ui-trade-stamps";
            ShopClick("Show Serving");
            Need(!KeyNamed("Wear pin").interactable && Says("진열 12번 더 하면 첫 배지가 생겨요."),
                "A new member could wear a free pin");
            yield return "ui-trade-apprentice";
            ShopClick("Show Register");
            yield return null;
            ShopClick("Wear pin");
            Need(s.Record(0).Pin==1 && bakery.WornPin(0)==1 && s.Cashier==0,"Cannot pin the apron");
            yield return "ui-trade-worn";
            ShopClick("Leave pins");
            yield return null;
            ShopClick("Roster");
            yield return "ui-trade-pins-team";
            ShopClick("Worker 1");
            yield return null;
            ShopClick("Skill pins");
            Need(Says("진열 한 번에 피로 -2 · 최저 효율 100%"),"Lost Pepper's gold pin");
            yield return "ui-trade-gold-pin";
            ShopClick("Wear pin");
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Roster");
            yield return null;
            ShopClick("Schedule");
            yield return null;
            ShopClick("Go to work");
            foreach (var v in Live(8)) yield return v;
            Need(s.Record(1).Pin==2 && bakery.WornPin(1)==2 && s.Cash==105 && s.Runner==1,
                "Pin charged gold or swapped workers");
            yield return "ui-trade-pins-floor";
            RoundTrip();
            TapWing(0);
            yield return null;
            ShopClick("Schedule");
            yield return null;
            ShopClick("Assign 0");
            yield return null;
            ShopClick("Training");
            yield return null;
            ShopClick("Show Pantry");
            Need(hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("금배지까지 12번")),
                "No target after selecting another skill");
            yield return "ui-trade-pin-switch";
            ShopClick("Wear pin");
            Need(s.Cashier==0 && s.Record(0).favourite==Duty.Pantry && s.Record(0).Relief(Duty.Register)==0,
                "A pin changed the schedule");
            yield return null;
            ShopClick("Wear pin");
            Need(s.Record(0).Pin==0 && s.Record(0).register==12 && bakery.WornPin(0)==0,
                "Unequipping forgot a skill");
            yield return null;
            ShopClick("Leave pins");
            yield return null;
            ShopClick("Go to work");
            RoundTrip();

            var equipped=staffed.Copy();
            equipped.day=7;
            equipped.staff=1;
            equipped.equipment=5;
            var shortOven=equipped.Copy();
            shortOven.cash=shortOven.opening=17;
            s=Load(shortOven);
            Need(s.TrackProject(FitOut.SideOven),"Could not save for another oven");
            TickBakery(0);
            yield return null;
            Need(CalendarSays("보조 화덕 263골드 더"),"Wrong amount left for second oven");
            yield return "ui-trade-long-goal";
            ShopClick("Calendar");
            yield return null;
            ShopClick("Compare projects");
            yield return "ui-trade-oven-cost";
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            yield return null;
            s=Load(equipped);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Next project");
            Need(s.NextProject==FitOut.SideOven,"Wrong next machine");
            yield return "ui-trade-second";
            ShopClick("Skip purchase");
            yield return null;
            ShopClick("Compare projects");
            Need(KeyNamed("Track Branch").interactable && KeyNamed("Track SideOven").interactable,
                "New branch and second oven unavailable");
            yield return "ui-trade-tier";
            ShopClick("Track SideOven");
            Need(s.TrackedProject==FitOut.SideOven && s.Cash==400,"Side oven quote spent money");
            yield return "ui-trade-chosen-oven";
            ShopClick("Invest now");
            Need(!s.TrackedProject.HasValue && s.Cash==120,"Second oven left the plan pinned");
            owner.Automate(true);
            for (int i=0;i<400 && s.SideBatch.Empty;i++)
            {
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            Need(bakery.Auxiliary && !s.SideBatch.Empty && s.Batch.Id!=s.SideBatch.bread && s.Space>=0,"No pair of ovens");
            foreach (var v in Live(8)) yield return v;
            RoundTrip();
            var side=s.SideBatch;
            string sideLabel=ShopMenu.Get(side.bread).Name+" "+((side.left+999)/1000)+"초";
            var secondOven=hud.Safe.Find("Storefront/Baking/Second oven").GetComponent<Text>();
            string shown=secondOven.text.Replace('\n',' ');
            Need(secondOven.isActiveAndEnabled && (shown=="보조 "+sideLabel || shown==sideLabel),
                "Second oven needs its bread and remaining time");
            yield return "ui-trade-pair";
            if (uiReview && !tradeFilm)
            {
                // Let only the notice settle. Neither kitchen work nor
                // a slow screenshot should move the camera comparison.
                AdvanceReviewTime(2.25f);
                hud.Fit(Safe,Screen.width,Screen.height,Screen.dpi/160);
                var notice=hud.Safe.Find("Notice");
                Need(!notice || !notice.gameObject.activeInHierarchy,"Purchase notice covered the camera review");
            }
            Vector2 mid=Safe.center;
            float pad=Safe.height*.12f;
            int pending=owner.Pending;
            var left=mid-Vector2.right*pad;
            var right=mid+Vector2.right*pad;
            Pointer(mid,true);
            Pointer(mid+Vector2.right*pad);
            // Capture the finger's actual destination. Once released, the
            // inertial distance depends on the pointer sample rate of this GPU.
            TickBakery(.05f);
            Need(CameraPlan.X<0 && panning,"No expanded shop pan "+CameraPlan.X);
            yield return "ui-trade-pan";
            Pointer(mid+Vector2.right*pad,false,true);
            Need(!panning,"Drag not released");
            int progress=s.SideBatch.left;
            ZoomRoom(2,left,right,false);
            for (int i=1;i<=9;i++)
            {
                var width=Vector2.right*pad*Mathf.Lerp(1,1.75f,Mathf.SmoothStep(0,1,i/9f));
                ZoomRoom(2,mid-width,mid+width,false);
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            Need(CameraPlan.Zoom==1.6f && s.SideBatch.left<progress,"Pinch stopped production");
            CheckCards();
            yield return "ui-trade-near";
            for (int i=1;i<=12;i++)
            {
                var width=Vector2.right*pad*Mathf.Lerp(1.75f,.65f,Mathf.SmoothStep(0,1,i/12f));
                ZoomRoom(2,mid-width,mid+width,false);
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            OtherFinger("Arrange");
            ZoomRoom(1,mid,default,false);
            OtherFinger("Options");
            ZoomRoom(0,default,default,false);
            foreach (var v in Live(6)) yield return v;
            Need(CameraPlan.Zoom==.8f && pending==owner.Pending && !hud.Blocked,"Residual pinch ordered a batch");
            CheckCards();
            yield return "ui-trade-far";
            var pinchStart=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name=="Arrange");
            var heldOverHud=new PointerEventData(EventSystem.current)
                { pointerId=14,position=BoundsOf(pinchStart).center,eligibleForClick=true };
            ExecuteEvents.Execute(pinchStart.gameObject,heldOverHud,ExecuteEvents.pointerDownHandler);
            ZoomRoom(2,heldOverHud.position,mid,false);
            ExecuteEvents.Execute(pinchStart.gameObject,heldOverHud,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(pinchStart.gameObject,heldOverHud,ExecuteEvents.pointerClickHandler);
            Need(!hud.Arranging && !heldOverHud.eligibleForClick && ignorePinch,"Pinch activated a HUD command");
            InterruptInput();
            Need(!multi && !ignorePinch,"Pinch left a lock on the next tap");
            ShopClick("Arrange");
            Need(CameraPlan.Zoom==1 && CameraPlan.X==0 && CameraPlan.Y==0 && hud.Arranging,"Cannot reach every table");
            ZoomRoom(2,left,right,false);
            ZoomRoom(2,mid-Vector2.right*2*pad,mid+Vector2.right*2*pad,false);
            ZoomRoom(0,default,default,false);
            Need(CameraPlan.Zoom==1,"Pinching moved a table target");
            yield return null;
            ShopClick("Arrange");
            Need(!hud.Arranging && !hud.Blocked,"Did not leave layout");
            // Run a real first sale to record the coat the buyer wore. Then exercise
            // the same daily card before and after a seventh stamp and a week change.
            const long monday=1798383600;
            s=Load(order);
            Need(s.VisitDay(monday),"Missing calendar");
            yield return null;
            foreach (var v in Live(61)) yield return v;
            Need(s.Visits.stamps==1 && s.AlbumSize==1,"First customer was not recognised");
            yield return "ui-trade-greeting";
            ShopClick("Mission");
            yield return "ui-trade-goals";
            ShopClick("Today");
            yield return "ui-trade-today";
            ShopClick("Album");
            yield return "ui-trade-notes";
            ShopClick("Close page");
            Need(hud.ActivePage=="Daily","Album lost its place");
            yield return null;
            ShopClick("Continue sales");
            RoundTrip();

            yield return null;
            // Register a real greeting via the same village target as a tap.
            ShopClick("Village");
            yield return null;
            for (int i=0;i<180 && !s.Recognise(Familiar.Spectacles);i++)
            {
                TickBakery(.05f);
                var hello=(Vector2)lens.WorldToScreenPoint(bakery.Neighbour(3).position+Vector3.up*.48f);
                if (Safe.Contains(hello) && !HitsHud(hello)) bakery.Greet(hello);
            }
            Need(s.Recognise(Familiar.Spectacles),"No visit from the neighbour with glasses");
            RoundTrip();
            yield return "ui-trade-neighbour";
            ShopClick("Close page");
            var festival=equipped.Copy();
            festival.stock[1]=festival.made[1]=1;
            festival.materials=5;
            festival.cash-=5;
            festival.day=7;
            festival.visits=new VisitBook { stamps=6, faces=15 };
            festival.visits.date=s.Visits.date;
            s=Load(festival);
            owner.Automate(true);
            for (int i=0;i<6200 && s.Visits.Reward!=19;i++) TickBakery(.05f);
            Need(s.Visits.Reward==19 && s.Visits.stamps==7,"Calendar bonus missing");
            RoundTrip();
            yield return null;
            Need(s.Mission.Ready && Says("보상 2개") && !Says("둘 다"),"No separate reward cue on the floor");
            yield return "ui-trade-two-prizes";
            ShopClick("Mission");
            Need(Says("보상 보기") && Says("19골드") && Says($"목표 {s.Mission.Reward}골드 받기") &&
                Says("위의 보상은 하루 기록에서 따로 받아요.") && !Says("직접 하거나"),
                "No guide to the two separate claims");
            yield return "ui-trade-today-link";
            ShopClick("Today");
            Need(Says("하루 14골드와 장터 5골드를 함께 받아요.") && Says("합계 19골드 받기") &&
                s.Visits.Reward==19,"A visit preview lost a reward or collected it prematurely");
            yield return "ui-trade-week";
            int beforeClaim=s.Cash;
            int stamp=s.Visits.date;
            ShopClick("Claim today");
            Need(s.Cash==beforeClaim+19 && !s.CollectVisit(stamp,19) && s.Mission.Ready,
                "Daily claim paid twice or spent the separate mission");
            RoundTrip();
            Need(Says("목표 보상 보기") && !Says("합계 19골드 받기"),"No route to the outstanding goal");
            yield return "ui-trade-collected";
            ShopClick("Album");
            Need(s.AlbumSize==5 && s.Recognise(Familiar.Cookie),"Missing employee");
            yield return "ui-trade-album";
            var faces=hud.Safe.GetComponentsInChildren<Image>().Where(i=>i.name=="Portrait").ToArray();
            Need(faces.Length==6,"Incomplete portraits");
            foreach (var portrait in faces)
            {
                float bottom=BoundsOf(portrait).yMin;
                var captions=portrait.transform.parent.GetComponentsInChildren<Text>();
                Need(captions.Length==2 && captions.All(t=>BoundsOf(t).yMax+2<=bottom),"Name on portrait");
            }
            string pathBefore=hud.PhotoFile;
            string spot=Path.Combine(captures,"pictures","review-"+Guid.NewGuid().ToString("N")+".png");
            string afterSave=Serialize(owner);
            hud.PhotoFile=spot;
            ShopClick("Camera");
            yield return "ui-trade-camera";
            ShopClick("Take photo");
            bool sawPrint=false;
            for (int i=0;i<20 && hud.Exposing;i++)
            {
                sawPrint|=Says("사진을 저장하고 있어요");
                yield return null;
            }
            Need(sawPrint,"No saving state between the shutter and preview");
            Need(hud.ActivePage=="Picture" && File.Exists(spot),"No local picture");
            byte[] original=File.ReadAllBytes(spot);
            Need(original.Length>10000 && Says("이 기기에 보관한 사진"),"Unreadable picture");
            yield return "ui-trade-picture";
            ShopClick("Retake");
            yield return "ui-trade-replace";
            ShopClick("Close page");
            Need(hud.ActivePage=="Friends" && original.SequenceEqual(File.ReadAllBytes(spot)),"Lost saved picture");
            yield return null;
            ShopClick("Camera");
            Need(hud.ActivePage=="Picture","Picture did not reopen from the album");
            yield return null;
            ShopClick("Retake");
            yield return null;
            ShopClick("Take photo");
            for (int i=0;i<20 && hud.Exposing;i++) yield return null;
            Need(hud.ActivePage=="Picture" && File.Exists(spot) && !File.Exists(spot+".previous"),"Could not replace picture");
            yield return null;
            ShopClick("Close page");
            yield return null;
            // Existing file as the parent directory simulates a storage failure.
            hud.PhotoFile=Path.Combine(spot,"shop.png");
            ShopClick("Camera");
            yield return null;
            ShopClick("Take photo");
            for (int i=0;i<20 && hud.Exposing;i++) yield return null;
            Need(!hud.Exposing && hud.ActivePage=="Camera" && File.Exists(spot),"No way back from failed photo");
            yield return "ui-trade-photo-space";
            ShopClick("Close page");
            Need(Serialize(owner)==afterSave,"Photo changed the till or timer");
            hud.PhotoFile=pathBefore;
            yield return null;
            ShopClick("Back to dates");
            Need(s.VisitDay(monday+7*86400),"Calendar did not turn");
            hud.NewDate();
            Need(s.Visits.stamps==7 && s.Visits.festival==0 && !s.CanCollectVisit,"Sunday reward survived reset");
            yield return "ui-trade-market";
            ShopClick("Continue sales");
            RoundTrip();
            var branches=seed.Snapshot();
            branches.floor=branches.staff=branches.branches=2;
            branches.day=12;
            branches.opening=90;
            branches.stock[1]=branches.made[1]=3;
            // Day 12 has a milk discount.
            branches.materials=12;
            branches.cash=78;
            s=Load(branches);
            yield return null;
            ShopClick("Day");
            yield return null;
            ShopClick("Growth");
            yield return null;
            ShopClick("Dispatch");
            yield return "ui-trade-ship";
            ShopClick("Orders 0");
            yield return "ui-trade-rail";
            ShopClick("Offer 1");
            Need(s.Contract(0).Bread==Bread.Loaf && s.Shipped==0 &&
                Says("지금 2개 납품 시 +22골드   ·   본점에 1개 남아요"),"Stock or estimate changed");
            yield return "ui-trade-alternate";
            ShopClick("Sign order");
            Need(s.Contract(0).Bread==Bread.Cheese && s.Spare(Bread.Cheese)==2 &&
                Says("치즈빵 여유 2개 · 공원점은 개당 1골드 더 줘요."),"Missing price difference");
            yield return "ui-trade-joined";
            ShopClick("Ship 0");
            Need(s.Stock(Bread.Cheese)==2 && s.BranchIncome==11 && s.Dispatches(0)==1 && Says("역 앞점 · 치즈빵 한 개 +11골드"),"Transfer missed the till");
            yield return null;
            ShopClick("Orders 0");
            yield return null;
            ShopClick("Offer 2");
            yield return "ui-trade-orders";
            ShopClick("Sign order");
            Need(s.Orders(0).current==1 && s.Orders(0).next==2 && s.BranchIncome==11,"Repriced deliveries");
            RoundTrip();
            yield return "ui-trade-pending";
            ShopClick("Orders 1");
            yield return "ui-trade-park";
            ShopClick("Close page");
            yield return null;
            ShopClick("Ship 1");
            Need(!s.CanShip(0) && !s.CanShip(1) && s.Stock(Bread.Cheese)==1 &&
                Says("공원점 · 치즈빵 한 개 +12골드"),"Lost the guest's loaf");
            RoundTrip();
            yield return "ui-trade-protected";
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Day");
            yield return null;
            Need(Says("매장 0   납품 2") && s.Sales==23 && s.Stock(Bread.Cheese)==1,
                "Counted a shipment as a counter sale");
            ShopClick("Close page");
            yield return null;
            owner.Automate(true);
            for (int i=0;i<12000 && s.Day==12;i++) TickBakery(.05f);
            Need(s.Day==13 && s.Contract(0).Bread==Bread.Croissant && s.Dispatches(0)==0,"Tomorrow was not applied");
            RoundTrip();
            yield return null;
            ShopClick("Day");
            yield return null;
            ShopClick("Growth");
            yield return null;
            ShopClick("Dispatch");
            yield return "ui-trade-next-day";
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");

            var focused=seed.Snapshot();
            focused.floor=focused.staff=focused.branches=2;
            focused.equipment=7;
            focused.day=12;
            focused.opening=focused.cash=420;
            s=Load(focused);
            Need(s.PostMenu(1<<(int)Bread.Croissant) && s.Order(0,2) && s.Order(1,1) &&
                s.SetAutoShip(0,true) && s.SetAutoShip(1,true),"Cannot set aside stock");
            owner.Automate(true);
            yield return null;
            ShopClick("Day");
            yield return null;
            ShopClick("Growth");
            yield return null;
            ShopClick("Dispatch");
            Need(s.Goal(Bread.Croissant)==2 && Says("크루아상만 파는 날은 한 판 5개를 추천해요."),"Small target went unnoticed");
            yield return "ui-trade-tight";
            ShopClick("Loaf goal");
            yield return null;
            Need(Says("5개 보기") && !KeyNamed("Set target").interactable,"No shared tray suggestion");
            ShopClick("Try dispatch goal");
            yield return null;
            Need(Says("목표 5개로 변경") && s.Goal(Bread.Croissant)==2 && s.Shipped==0,"Preview dispatched a tray");
            ShopClick("Keep target");
            yield return null;
            ShopClick("Orders 0");
            yield return "ui-trade-replenish";
            ShopClick("Order target");
            Need(s.Goal(Bread.Croissant)==2,"Advice silently changed the target");
            yield return "ui-trade-more";
            ShopClick("Close page");
            Need(s.Goal(Bread.Croissant)==2 && s.Shipped==0,"Cancel placed an order");
            yield return null;
            ShopClick("Orders 0");
            yield return null;
            ShopClick("Order target");
            yield return null;
            ShopClick("Sign order");
            Need(s.Goal(Bread.Croissant)==5 && s.Stock(Bread.Croissant)==0 && s.Shipped==0,"Goal or invoice drifted");
            RoundTrip();
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            for (int i=0;i<3200 && (s.Dispatches(0)==0 || s.Dispatches(1)==0);i++) TickBakery(.05f);
            Need(s.Served>=2 && s.Dispatches(0)>0 && s.Dispatches(1)>0 && s.BranchIncome==37,
                "Both outlets did not get a surplus piece");
            RoundTrip();
            yield return null;
            ShopClick("Day");
            yield return null;
            ShopClick("Growth");
            yield return null;
            ShopClick("Dispatch");
            Need(s.Stock(Bread.Croissant)==1 && !s.CanShip(0) && !s.CanShip(1) && Says("손님 몫"),
                "Manual button released the next customer's bread");
            yield return "ui-trade-balanced";
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");
            yield return null;
            var house=seed.Snapshot();
            house.floor=house.staff=house.branches=2;
            house.dining.moreTables=house.dining.sideOven=true;
            house.equipment=7;
            house.day=2;
            house.opening=house.cash=455;
            s=Load(house);
            Need(s.NextStyle==WindowStyle.FlowerShop && s.NextProject==null && CalendarSays("꽃집 창가 195골드 더"),
                "No investment after opening the park");
            yield return "ui-trade-after-park";
            ShopClick("Calendar");
            Need(Says("구우면 팁 꽃집 12 · 다과실 21 / 꽃집까지 195골드") && s.Cash==455 && s.Purchases==0,
                "Window quote should flag the unbaked orders on the counter");
            yield return "ui-trade-interior-link";
            ShopClick("Window styles");
            Need(Says("650 · 195 부족") && Says("850 · 395 부족") &&
                Says("남은 팁 0 · 구우면 +12") && Says("남은 팁 0 · 구우면 +21"),"Missing balances or tips for window previews");
            yield return "ui-trade-interiors";
            ShopClick("Try FlowerShop");
            Need(bakery.ShownStyle==WindowStyle.FlowerShop && s.Decor==WindowStyle.Original &&
                s.Purchases==0 && Says("꽃집 창가   ·   195골드 부족"),"Fitting charged the till");
            yield return "ui-trade-room-price";
            ShopClick("Compare rooms");
            Need(bakery.ShownStyle==s.Decor,"Preview survived closing");
            yield return null;
            ShopClick("Offer milk");
            yield return "ui-trade-sets-link";
            ShopClick("Choose decor");
            yield return null;
            ShopClick("Close page");
            Need(hud.ActivePage=="Window","Wrong link back to sets");

            s=Load(house);
            for (int i=0;i<36*s.Guests && s.Completed<s.Guests;i++) TickBakery(1);
            Need(s.PreviewTomorrow && s.Day==2,"Did not reach the last guest at the window");
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Milk sets");
            Need(hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("내일 세트 ")),
                "Milk forecast still shows zero remaining orders");
            yield return "ui-trade-evening-sets";
            ShopClick("Choose decor");
            Need(hud.Safe.GetComponentsInChildren<Text>().Count(t=>t.text.StartsWith("내일 주문 팁 ") ||
                t.text.StartsWith("내일 팁 "))==2,
                "Window cards do not forecast the same day");
            yield return "ui-trade-evening-tips";

            house.stock[1]=house.made[1]=1;
            house.cash=1800;
            house.opening=1804;
            house.materials=4;
            s=Load(house);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Window styles");
            yield return null;
            ShopClick("Try FlowerShop");
            yield return "ui-trade-bouquet";
            ShopClick("Apply style");
            foreach (var v in Live(6)) yield return v;
            Need(bakery.ShownStyle==WindowStyle.FlowerShop && s.Decor==bakery.ShownStyle &&
                s.Cash==1150 && CameraPlan.Focusing,"Flower display or receipt missing");
            RoundTrip();
            yield return "ui-trade-florist";
            foreach (var v in Live(15)) yield return v;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Window styles");
            yield return null;
            ShopClick("Try TeaRoom");
            Need(s.Decor==WindowStyle.FlowerShop && bakery.ShownStyle==WindowStyle.TeaRoom,"Wrong previews");
            yield return "ui-trade-tea-room";
            ShopClick("Apply style");
            for (int i=0;i<150 && s.Served==0;i++)
            {
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            foreach (var v in Live(5)) yield return v;
            Need(s.Report.StyleTips==3 && s.Report.cups==1 && s.LastPrice==17 &&
                s.Cash==314 && bakery.ShownStyle==WindowStyle.TeaRoom,"The set was not tipped exactly once");
            yield return "ui-trade-tearoom-sale";
            ShopClick("Calendar");
            yield return null;
            ShopClick("Window styles");
            Need(Says("보유 314골드   ·   오늘 창가 팁 3골드"),"Missing tips");
            yield return "ui-trade-owned";
            ShopClick("Try FlowerShop");
            Need(Says("꽃집 창가   ·   무료 교체"),"Asked to pay twice");
            yield return "ui-trade-back-to-flowers";
            ShopClick("Apply style");
            Need(s.Cash==314 && s.Decor==WindowStyle.FlowerShop,"Double charged");
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Window styles");
            yield return null;
            ShopClick("Original room");
            yield return "ui-trade-unfurnished";
            ShopClick("Apply style");
            Need(s.Decor==WindowStyle.Original && s.NextStyle==WindowStyle.Original && s.Cash==314 &&
                s.Purchases==1500 && s.Report.StyleTips==3,"Lost a set or changed the sale");
            RoundTrip();
            yield return null;

            // Same bought room, now on an automated eight-hour return.
            house.automatic=true;
            house.dining.tea=true;
            house.dining.style=WindowStyle.TeaRoom;
            s=Load(house);
            ReopenShop(9*3600);
            s=owner.Store;
            Need(s.ReturnSlip.Capped && s.ReturnSlip.cups>0 &&
                s.ReturnSlip.styleTips==s.ReturnSlip.cups*3 && s.Cash==1800+s.ReturnSlip.Net,
                "The room's receipts did not reconcile on return");
            yield return "ui-trade-decor-return";
            int restored=s.Cash;
            ShopClick("Close page");
            Need(!s.ReturnSlip.Pending && s.Cash==restored,"The room's tips were posted twice");
            RoundTrip();
            yield return null;

            // Per-piece tips can cost more in displaced orders. Offer a
            // comparison, not an automatic promotion or a free reward.
            var sign=seed.Snapshot();
            sign.stock[(int)Bread.Croissant]=sign.made[(int)Bread.Croissant]=1;
            sign.materials=seed.Cost(ShopMenu.Get(Bread.Croissant));
            sign.cash-=sign.materials;
            s=Load(sign);
            Need(s.Promote(Bread.Croissant),"Missing plain sign");
            yield return null;
            ShopClick("Calendar");
            Need(Says("치즈빵 추천 시 전체 이익 38→29 (-9)"),"No forewarning on the calendar");
            yield return "ui-trade-sign-cost";
            ShopClick("Special");
            Need(Says("크루아상 대신 추천 · 이익 38→29 (-9)") && Says("추천 판매당 팁 1") && Says("추천하기") &&
                s.Featured.Id==Bread.Croissant && s.Special==Bread.None && s.Cash==sign.cash,
                "Tip hid the displaced croissant or a quote committed the change");
            yield return "ui-trade-sign-compare";
            ShopClick("Close page");
            yield return null;
            ShopClick("Close page");

            // A day change, the clerk's actual job and a price sample must
            // not displace each other's controls. The roster is live.
            var shift=beforeTag.Copy();
            shift.floor=shift.staff=1;
            shift.team[0].fatigue=80*BakeryBusiness.WorkPerPoint;
            shift.dining.moreTables=true;
            s=Load(shift);
            Need(s.SetTag(Bread.Cheese,120),"No changed tag for a tired clerk");
            foreach (var v in Live(3)) yield return v;
            Need(Says("1일 · 교대") && s.Cashier==0 && !hud.Blocked,"Missing shift hint");
            yield return "ui-trade-shift-alert";
            ShopClick("Calendar");
            Need(Says("쿠키 · 효율 60%") && Says("교대 보기") && s.ShiftReview==0 &&
                KeyNamed("Read reaction") && KeyNamed("Milk sets") && KeyNamed("Compare projects"),
                "No choice between staff and counter actions");
            yield return "ui-trade-shift-check";
            ShopClick("Review shift");
            yield return null;
            Need(s.ClerkMatches>0 && Says($"쿠키 · 계산   할인 가능 {s.ClerkMatches}건 · 회복에 41초"),
                "No budget/rest trade-off for the clerk");
            yield return "ui-trade-clerk-cover";
            ShopClick("Slot Rest");
            Need(s.Role(0)==Duty.Rest && s.RestMs(0)>0,"No break after explicit assignment");
            RoundTrip();
            yield return null;
            ShopClick("Close page");
            Need(hud.ActivePage=="Advice" && Says("휴식 중"),"Lost the route back to the calendar");
            yield return "ui-trade-break-time";
            ShopClick("Close page");
            yield return null;
            Need(Says("1일 · 휴식"),"No break on the calendar");
            for (int i=0;i<1000 && s.RestMs(0)>0;i++)
            {
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            Need(s.RestMs(0)==0 && s.Cashier<0 && s.ShiftReview==0 &&
                s.Completed>0 && Says("1일 · 복귀"),"Clock, day or work changed on a break");
            RoundTrip();
            yield return null;
            ShopClick("Calendar");
            Need(Says("업무 복귀") && s.Role(0)==Duty.Rest,"Changed duty by reading the calendar");
            yield return "ui-trade-back-ready";
            ShopClick("Review shift");
            Need(Says("회복 완료") && s.Cashier<0,"Recovered worker not selectable");
            yield return "ui-trade-recovered";
            ShopClick("Slot Register");
            yield return null;
            ShopClick("Go to work");
            Need(!hud.Blocked && s.Cashier==0 && s.ShiftReview==-1 && CalendarSays("1일 · 투자 보기"),"No return to work");
            RoundTrip();

            var handoff=seed.Snapshot();
            handoff.floor=handoff.staff=1;
            s=Load(handoff.Copy());
            Need(s.SetPortions(1) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead(),
                "No opening order");
            s.Advance(s.Remaining);
            Need(s.UseOven(),"No fresh loaf");
            owner.Automate(true);
            foreach (var v in Live(13)) yield return v;
            Need(Says("1일 · 진열") && s.Step==BakeStep.InOven && s.RunnerCandidate==0,
                "No advance offer to help before the bell");
            yield return "ui-trade-preassign";
            ShopClick("Calendar");
            Need(Says("진열 담당 보기") && s.Runner<0 && s.Cashier==0 && s.Materials==5,
                $"Runner preview changed clerk {s.Cashier}, runner {s.Runner} or bill {s.Materials}");
            yield return "ui-trade-cover-cost";
            ShopClick("Quick help");
            yield return null;
            ShopClick("Slot Serving");
            yield return null;
            ShopClick("Go to work");
            for (int i=0;i<210 && s.Delivery.Empty;i++)
            {
                TickBakery(.05f);
                if (i%10==0) yield return null;
            }
            Need(s.Runner==0 && s.Cashier<0 && s.Delivery.Pieces(Bread.Cheese)==1 &&
                s.RunnerCandidate<0 && !Says("1일 · 진열"),"Missed or duplicated the pickup");
            ShopClick("Calendar");
            Need(Says("진열 담당이 빵을 옮기고 있어요.") && !Says("진열 담당 보기"),"A second job for one loaf");
            yield return "ui-trade-covered";
            ShopClick("Close page");
            RoundTrip();
            // A manual batch gets a choice, not an automatic refill. The
            // runner is credited on delivery, never on opening the roster.
            s=Load(handoff.Copy());
            Need(!s.Automatic && s.SetPortions(1) && s.Add(Ingredient.Flour) &&
                s.Add(Ingredient.Milk) && s.Knead(),"No hand-made cheese bread");
            s.Advance(s.Remaining);
            Need(s.UseOven(),"No hand-made batch");
            foreach (var v in Live(13)) yield return v;
            yield return null;
            ShopClick("Calendar");
            Need(Says("진열 담당 보기") && s.ClerkMatches==1 &&
                Says("진열을 맡기면 할인 1건은 직접 해요.") && s.Cashier==0 && !s.Automatic,
                "No manual pickup choice");
            yield return "ui-trade-carry-offer";
            ShopClick("Quick help");
            yield return null;
            ShopClick("Slot Serving");
            yield return null;
            foreach (var v in Live(20)) yield return v;
            Need(Says($"쿠키 · 진열   직접 꺼낼 시간 2초 · 운반 {2.2f:0.0}초") && !s.Automatic && s.AssistantBatches==0,
                "Unclear manual priority");
            yield return "ui-trade-carry-time";
            ShopClick("Go to work");
            foreach (var v in Live(12)) yield return v;
            Need(Says("쿠키 진열") && !s.Automatic && s.Step==BakeStep.InOven,"No helper at the clock");
            yield return "ui-trade-carry-clock";
            Need(owner.Queue(WorkPlace.Oven),"No manual reservation");
            foreach (var v in Live(4)) yield return v;
            Need(!Says("쿠키 진열") && !s.RunnerCanCollect && s.AssistantBatches==0,"Two pickups");
            owner.Cancel();
            for (int i=0;i<200 && s.Step!=BakeStep.Ready;i++)
            {
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            Need((Says("곧 쿠키가 진열") || Says("곧 쿠키가\n진열")) && s.RunnerCanCollect && s.Step==BakeStep.Ready,
                "Missing hand-off after cancelling the reservation");
            yield return "ui-trade-carry-choice";
            for (int i=0;i<130 && s.AssistantBatches==0;i++)
            {
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            yield return null;
            ShopClick("Calendar");
            Need(!s.Automatic && s.Step==BakeStep.Empty && s.Delivery.Empty && s.Materials==5 &&
                s.AssistantBatches==1 && Says("알바 진열 1판"),
                $"Missing single delivery {s.Step}, count {s.AssistantBatches}, bill {s.Materials}");
            yield return "ui-trade-carry-done";
            ShopClick("Close page");
            RoundTrip();
            // A ticket follows the tray that covers this customer's order.
            // A runner is informational. Never start a refill from that card.
            s=Load(handoff.Copy());
            Need(s.Assign(0,Duty.Serving) && s.SetPortions(1) && s.Add(Ingredient.Flour) &&
                s.Add(Ingredient.Milk) && s.Knead(),"No staff pickup");
            s.Advance(s.Remaining);
            Need(s.UseOven(),"No pickup batch");
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow);
            foreach (var v in Live(2)) yield return v;
            yield return null;
            ShopClick("Order");
            RevealOrder();
            Need(Says("옮기는 중 · 주방 보기") && owner.Ticket==TicketPrep.Delivery,
                "The delivery looks like a missing order");
            yield return "ui-trade-ticket-delivery";
            ShopClick("Continue order");
            foreach (var v in Live(69)) yield return v;
            Need(s.Materials==5 && s.Served==1 && s.AssistantBatches==1 && owner.Pending==0 &&
                owner.NextRecipe==Bread.None,"Checking a delivery bought more ingredients");
            RoundTrip();

            s=Load(seed.Snapshot());
            foreach (var v in Live(65)) yield return v;
            yield return null;
            ShopClick("Recipes");
            Need(Says("손님 주문 · 치즈빵   한 판 재료비와 시간을 확인해요."),"Missing order in recipe book");
            yield return "ui-trade-ticket-menu";
            ShopClick("Close page");
            yield return null;
            ShopClick("Order");
            RevealOrder();
            yield return null;
            ShopClick("Make order");
            IEnumerable<string> WalkToJob()
            {
                for (int i=0;i<220 && owner.Pending>0;i++)
                {
                    TickBakery(.05f);
                    if (tradeFilm) yield return null;
                }
                Need(owner.Pending==0,"The next station is unreachable");
                yield return null;
            }
            foreach (var v in WalkToJob()) yield return v;
            Need(owner.Ticket==TicketPrep.Bowl && s.Materials==0,"The order isn't in the bowl");
            ShopClick("Order");
            RevealOrder();
            Need(Says("반죽하기"),"No station for prepared ingredients");
            yield return "ui-trade-ticket-bowl";
            ShopClick("Continue order");
            foreach (var v in WalkToJob()) yield return v;
            Need(owner.Ticket==TicketPrep.Kneading,"A second trip for ingredients");
            int charged=s.Materials, pieces=s.Count;
            foreach (var v in Live(34)) yield return v;
            yield return null;
            ShopClick("Calendar");
            Need(Says("화덕에 넣기"),"The queue has no action for the waiting dough");
            yield return "ui-trade-ticket-dough";
            ShopClick("Quick help");
            foreach (var v in WalkToJob()) yield return v;
            int waitSeconds=(BakeryBusiness.Visit+BakeryBusiness.Patience-s.VisitTime+999)/1000;
            Need(owner.Ticket==TicketPrep.Baking &&
                SlipSays($"치즈빵 굽는 중\n{s.WaitingBehind}명 대기 · {waitSeconds}초",$"굽는 중\n{s.WaitingBehind}명 {waitSeconds}초"),
                "The oven still says sold out");
            yield return "ui-trade-ticket-baking";
            ShopClick("Order");
            RevealOrder();
            Need(Says("굽는 중 · 주방 보기"),"The order can start a second batch");
            yield return "ui-trade-ticket-progress";
            ShopClick("Continue order");
            Need(owner.Pending==0 && owner.NextRecipe==Bread.None,"Repeated an order while baking");
            for (int i=0;i<190 && s.Step==BakeStep.InOven;i++)
            {
                TickBakery(.05f);
                if (tradeFilm) yield return null;
            }
            yield return null;
            ShopClick("Order");
            RevealOrder();
            Need(Says("직접 꺼내기"),"Cannot pick up the finished order");
            yield return "ui-trade-ticket-pickup";
            ShopClick("Continue order");
            foreach (var v in WalkToJob()) yield return v;
            ShopClick("Order");
            RevealOrder();
            Need(Says("진열하기"),"Cannot put the order on the shelf");
            yield return "ui-trade-ticket-display";
            ShopClick("Continue order");
            foreach (var v in WalkToJob()) yield return v;
            foreach (var v in Live(20)) yield return v;
            Need(!s.Automatic && s.Served==1 && s.Materials==charged && charged==5*pieces &&
                s.Stock(Bread.Cheese)==pieces-1 && owner.NextRecipe==Bread.None,
                "One order must use one paid batch and serve one visitor");
            yield return "ui-trade-ticket-sale";
            RoundTrip();
            // Read actual results first, then price the *same remaining*
            // customers both ways. Opening a quote is never a decision.
            s=Load(seed.Snapshot());
            Need(s.PostMenu(2) && s.SetTag(Bread.Cheese,130),"No price comparison");
            yield return null;
            void ExpectChoice(string left,string right,MenuChoice focus)
            {
                var a=KeyNamed(left);
                var b=KeyNamed(right);
                Need(BoundsOf(a).xMax<BoundsOf(b).xMin &&
                    a.GetComponent<PaperSurface>().role==(focus==MenuChoice.Keep ? PaperRole.Primary : PaperRole.Secondary) &&
                    b.GetComponent<PaperSurface>().role==(focus==MenuChoice.Change ? PaperRole.Primary : PaperRole.Secondary),
                    "Choice order or recommendation changed on "+hud.ActivePage);
            }
            IEnumerable<string> CompareNow()
            {
                ShopClick("Calendar");
                yield return null;
                ShopClick("Read reaction");
                yield return null;
                ExpectChoice("Keep change","Undo change",MenuChoice.Neither);
                ShopClick("Compare reaction");
            }
            foreach (var v in CompareNow()) yield return v;
            Need(Says("예상 구매 4명") && Says("예상 구매 0명") &&
                Says("되돌리면   구매 +4명   ·   이익 +20골드") &&
                s.Sales==0 && s.Price(Bread.Cheese)==13,"Price quote changed orders or omitted a loss");
            ExpectChoice("Keep change","Undo change",MenuChoice.Change);
            yield return "ui-trade-compare-price";
            ShopClick("See reaction");
            Need(Says("판매 예상") && s.RecentChange.guests==0,"Quote created a sale");
            yield return null;
            ShopClick("Compare reaction");
            yield return null;
            ShopClick("Keep change");
            Need(s.Price(Bread.Cheese)==13 && KeyNamed("Read reaction"),"Kept the wrong terms");
            yield return null;
            ShopClick("Close page");
            Need(s.SetTag(Bread.Croissant,160),"Need an unlisted item");
            yield return null;
            foreach (var v in CompareNow()) yield return v;
            Need(Says("두 가격 모두 이 빵을 찾는 손님이 없어요."),"Zero demand reported as a price rejection");
            ExpectChoice("Keep change","Undo change",MenuChoice.Neither);
            yield return "ui-trade-compare-none";
            ShopClick("Close page");
            yield return null;
            ShopClick("Keep change");
            yield return null;
            ShopClick("Close page");

            var priceTomorrow=seed.Snapshot();
            priceTomorrow.made[1]=priceTomorrow.stock[1]=5;
            priceTomorrow.materials=25;
            priceTomorrow.cash=15;
            s=Load(priceTomorrow);
            Need(s.PostMenu(2) && s.SetTag(Bread.Cheese,130),"No closing hour quote");
            for (int i=0;i<5;i++)
            {
                s.Advance(BakeryBusiness.Visit);
                Need(s.Haggle(),"Cannot serve the last order");
                if (i<4) s.Advance(BakeryBusiness.Exit);
            }
            TickBakery(0);
            yield return null;
            ShopClick("Day");
            yield return null;
            Need(Says("판매 5개") && Says($"진열 0   매출 {s.Sales}") && s.Sales!=5*s.Price(Bread.Cheese),
                "Last checkout must show the discounted receipts");
            ShopClick("Close page");
            yield return null;
            foreach (var v in CompareNow()) yield return v;
            Need(s.PreviewTomorrow && s.Day==1 && s.RecentChange.Complete &&
                Says("내일 주문 · 치즈빵 8건 · 모두 구우면") && Says("원가 뺀 이익 +36골드"),
                "Repriced the wrong customers at closing time");
            yield return "ui-trade-compare-tomorrow";
            int closingCash=s.Cash;
            ShopClick("Undo change");
            Need(s.Price(Bread.Cheese)==10 && s.Day==1 && s.Cash==closingCash &&
                s.RecentChange.guests==0,"Changed yesterday's sale");
            yield return null;
            ShopClick("Close page");
            RoundTrip();

            var menuHistory=seed.Snapshot();
            menuHistory.automatic=true;
            menuHistory.floor=2;
            menuHistory.unlocked=120;
            menuHistory.known=384;
            menuHistory.dining.menu=2+4+8+16+32+128+256;
            menuHistory.dining.moreTables=true;
            s=Load(menuHistory);
            s.Advance(BakeryBusiness.Visit);
            var oldBoard=s.MenuSelection;
            Need(s.PostMenu(oldBoard-2) && s.RecentChange.skipTicket,"No open order at menu change");
            TickBakery(0);
            yield return null;
            foreach (var v in CompareNow()) yield return v;
            Need(s.Wanted==Bread.Cheese && s.OfferMilk && Says("남은 주문 11건 · 복구하면 +1명 · 이익 +5골드") &&
                Says("초코 도넛 목표 0개 · 보충 비교") &&
                Says("이전 · 7종") && Says("지금 · 6종") && Says("치즈빵 다시 올리기"),
                "Menu quote rewrote the current order");
            yield return "ui-trade-compare-menu";
            ShopClick("Test refill");
            Need(KeyNamed("Set target") && s.Wanted==Bread.Cheese && s.MenuSelection==oldBoard-2,
                "Trying a supply rule took over the open ticket");
            yield return "ui-trade-compare-fill";
            ShopClick("Keep target");
            Need(KeyNamed("Undo change") && s.RecentChange.skipTicket && s.Cash==40,"Lost the original comparison");
            yield return null;
            ShopClick("Undo change");
            Need(s.MenuSelection==oldBoard && s.Wanted==Bread.Cheese && s.Cash==40,"Menu reversion charged cash");
            yield return null;
            ShopClick("Close page");
            RoundTrip();

            var closingRoll=seed.Snapshot();
            closingRoll.automatic=true;
            closingRoll.made[1]=closingRoll.stock[1]=5;
            closingRoll.materials=25;
            closingRoll.cash=15;
            s=Load(closingRoll);
            Need(s.SetGoal(Bread.Croissant,0) && s.SetTag(Bread.Croissant,80) && s.PostMenu(2),
                "Cannot prepare the last two menus");
            for (int i=0;!s.PreviewTomorrow && i<120;i++) s.Advance(1000);
            TickBakery(0);
            yield return null;
            foreach (var v in CompareNow()) yield return v;
            var oldReaction=s.RecentChange;
            int cashBefore=s.Cash;
            Need(s.Day==1 && s.PreviewTomorrow && s.Sales==40 && Says("지금 · 치즈빵만") &&
                Says("수요 7명 · 가능 4명") &&
                Says("내일 주문 8건 · 복구하면 -2명 · 이익 -12골드") &&
                Says("크루아상 목표 0개 · 보충 비교") && Says("기본 메뉴로 복구") &&
                KeyNamed("Test refill"),"No way to fix a missing loaf");
            ExpectChoice("Keep change","Undo change",MenuChoice.Keep);
            yield return "ui-trade-compare-short";
            ShopClick("Test refill");
            Need(Says("지금 6명 · 이익 +36   /   이전 7명 · 이익 +51") && Says("지금 목표 0개   ·   새 목표 1개"),
                "Wrong menu or price in the replenishment comparison");
            yield return "ui-trade-compare-preview";
            ShopClick("More loaves");
            Need(Says("내일 한 판 2개 · 재료비 10 · 예상 잔액 45골드") && Says("이전 메뉴로 돌아가야 이 빵을 보충해요.") &&
                s.Goal(Bread.Croissant)==0,
                "Did not use tomorrow's cost for the older board");
            yield return "ui-trade-compare-two";
            ShopClick("Close page");
            Need(s.Goal(Bread.Croissant)==0 && s.Cash==cashBefore && s.RecentChange.Equals(oldReaction) &&
                KeyNamed("Test refill"),"Cancelling replaced the menu");
            yield return null;
            ShopClick("Test refill");
            yield return null;
            ShopClick("More loaves");
            yield return null;
            ShopClick("Set target");
            Need(s.Cash==cashBefore && s.MenuSelection==2 && s.RecentChange.Equals(oldReaction) &&
                s.Goal(Bread.Croissant)==2 && !hud.Safe.GetComponentsInChildren<Button>().Any(b=>b.name=="Test refill") &&
                Says("되돌리면   구매 +1명   ·   이익 +15골드"),"Refill silently changed the board or the sample");
            ExpectChoice("Keep change","Undo change",MenuChoice.Change);
            yield return "ui-trade-compare-filled";
            ShopClick("Undo change");
            Need(s.Goal(Bread.Croissant)==2 && s.MenuSelection==0 && s.Price(Bread.Croissant)==14 &&
                s.Cash==cashBefore && s.Sales==40 && s.RecentChange.guests==0,"Reposting lost a setting or sale");
            yield return null;
            ShopClick("Close page");
            RoundTrip();

            var noMoney=seed.Snapshot();
            noMoney.cash=0;
            noMoney.stock[2]=noMoney.made[2]=1;
            noMoney.opening=noMoney.materials=seed.Cost(ShopMenu.Get(Bread.Croissant));
            noMoney.automatic=true;
            s=Load(noMoney);
            Need(s.PostMenu(2) && s.SetGoal(Bread.Cheese,0) && s.SetTag(Bread.Cheese,130),"No price preview");
            TickBakery(0);
            yield return null;
            foreach (var v in CompareNow()) yield return v;
            yield return null;
            ShopClick("Test refill");
            Need(Says("지금 0명 · 이익 0   /   이전 4명 · 이익 +20") && Says("재료비가 모자라요.") && s.Cash==0,
                "Implied that an empty till could pay for the first tray");
            yield return "ui-trade-compare-empty";
            ShopClick("Keep target");
            Need(s.Price(Bread.Cheese)==13 && s.Goal(Bread.Cheese)==0 && KeyNamed("Undo change"),
                "A cancelled price preview was committed");
            yield return null;
            ShopClick("Keep change");
            yield return null;
            ShopClick("Close page");
            RoundTrip();

            // Return to the same order after preview. Let the real cook
            // and till finish it without directly crediting a single loaf.
            var pausedBread=seed.Snapshot();
            pausedBread.automatic=true;
            pausedBread.targets[1]=pausedBread.targets[2]=0;
            s=Load(pausedBread);
            s.Advance(BakeryBusiness.Visit);
            TickBakery(0);
            yield return null;
            int waitingSince=s.VisitTime;
            Need(s.Customer==BuyerStep.Waiting && owner.CanRefillTicket && s.Wanted==Bread.Cheese && s.Cash==40,
                "No waiting guest with a stopped target");
            yield return "ui-trade-wait-short";
            ShopClick("Order");
            RevealOrder();
            Need(KeyNamed("Make order") && KeyNamed("Refill order") && KeyNamed("Goodbye"),
                "Missing a choice between a one-off batch and future refills");
            yield return "ui-trade-wait-choice";
            ShopClick("Refill order");
            Need(Says("지금 목표 0개   ·   새 목표 1개") && Says("지금 한 판 1개 · 재료비 5 · 예상 잔액 35골드"),
                "Wrong bill for a waiting guest");
            yield return "ui-trade-wait-target";
            ShopClick("More loaves");
            Need(Says("지금 한 판 2개 · 재료비 10 · 예상 잔액 30골드") && s.Goal(Bread.Cheese)==0 && s.Cash==40,
                "Target preview paid for the batch");
            yield return "ui-trade-wait-two";
            ShopClick("Keep target");
            RevealOrder();
            Need(hud.ActivePage=="Customer" && KeyNamed("Refill order") && s.Goal(Bread.Cheese)==0,
                "Cancelled target lost the customer");
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Calendar");
            Need(Says("치즈빵 보충 목표가 0개예요.") && Says("재고 조정"),"Missing shortage on the calendar");
            yield return "ui-trade-wait-link";
            ShopClick("Quick help");
            Need(hud.ActivePage=="TicketGoal" && Says("지금 목표 0개   ·   새 목표 1개"),"Stale target or wrong page");
            yield return null;
            ShopClick("Close page");
            Need(hud.ActivePage=="Advice" && s.VisitTime==waitingSince,"Lost the route back or advanced time");
            yield return null;
            ShopClick("Close page");
            yield return null;
            ShopClick("Order");
            RevealOrder();
            yield return null;
            ShopClick("Refill order");
            yield return null;
            ShopClick("Set target");
            Need(!hud.Blocked && s.Goal(Bread.Cheese)==1 && s.Goal(Bread.Croissant)==0 && s.Cash==40 &&
                s.Materials==0 && s.VisitTime==waitingSince && !owner.CanRefillTicket,"Extra payment or skipped order");
            yield return "ui-trade-wait-on";
            for (int i=0;i<700 && s.Completed==0;i++)
                foreach (var v in Live(1)) yield return v;
            Need(s.Sales==10 && s.Materials==5 && s.Cash==45 && s.Served==1 && s.Completed==1 &&
                s.Stock(Bread.Cheese)==0 && s.Goal(Bread.Croissant)==0,"Wrong sale or duplicate batch");
            foreach (var v in Live(7)) yield return v;
            yield return "ui-trade-wait-sale";
            RoundTrip();

            // Two alternatives for the same shop. Trimming replenishment
            // never spends the case budget. Confirming a purchase never
            // rewrites the owner's goals.
            var crowded=seed.Snapshot();
            crowded.automatic=true;
            crowded.cash=crowded.opening=70;
            crowded.targets[1]=4;
            crowded.targets[2]=5;
            s=Load(crowded.Copy());
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Compare projects");
            Need(Says("목표 9칸 · 현재 6칸"),"Cannot compare demand to existing shelf");
            yield return "ui-trade-case-compare";
            ShopClick("Track Showcase");
            Need(Says("목표까지 3칸 부족 · 설치하면 1칸 여유") &&
                s.TrackedProject==FitOut.Showcase && KeyNamed("Invest now").interactable,"Wrong case proposal");
            yield return "ui-trade-case-offer";
            ShopClick("Review shelf");
            Need(Says("지금 목표 5개   ·   새 목표 2개") && Says("지금 진열대에 꼭 맞아요.") &&
                !KeyNamed("Fewer loaves").interactable && s.Goal(Bread.Croissant)==5,"Unprotected shelf reduction");
            yield return "ui-trade-case-fit";
            ShopClick("More loaves");
            Need(Says("조정해도 1칸 부족해요. 팔면 빈자리가 생겨요."),"No residual shortage");
            yield return "ui-trade-case-part";
            ShopClick("Keep target");
            Need(hud.ActivePage=="Plan" && s.Goal(Bread.Croissant)==5 && s.Cash==70,"Cancel spent funds or changed goal");
            yield return null;
            ShopClick("Review shelf");
            yield return null;
            ShopClick("Set target");
            Need(hud.ActivePage=="Advice" && s.Goal(Bread.Croissant)==2 && s.Goal(Bread.Cheese)==4 &&
                s.Cash==70 && s.Purchases==0 && s.Materials==0 && s.InspectShelf().Remaining==0 &&
                s.TrackedProject==FitOut.Showcase && Says("목표") && Says("목표까지 6칸 · 지금 6칸으로 충분해요") &&
                !hud.Safe.GetComponentsInChildren<Button>().Any(x=>x.name=="Invest now"),
                "Saving the goal revealed the buy button or spent cash");
            yield return "ui-trade-case-kept";
            RoundTrip();
            ShopClick("Next project");
            Need(!hud.Safe.GetComponentsInChildren<Button>().Any(x=>x.name=="Review shelf") &&
                Says("목표까지 6칸 · 지금 6칸으로 충분해요"),"Kept proposing more reductions");
            yield return "ui-trade-case-spare";
            ShopClick("Skip purchase");
            yield return null;
            ShopClick("Close page");
            yield return null;

            s=Load(crowded.Copy());
            yield return null;
            ShopClick("Day");
            yield return null;
            ShopClick("Equipment");
            Need(Says("목표 9칸 · 현재 6칸"),"Missing shelf pressure on the equipment card");
            Need(Says("45") && Says("90 · 20 부족") && Says("150 · 80 부족"),
                "A shelf fits the budget, but the mixer and oven still need savings");
            yield return "ui-trade-case-tools";
            ShopClick("Improve Showcase");
            Need(KeyNamed("Buy equipment").interactable && Says("목표까지 3칸 부족 · 설치하면 1칸 여유"),
                "Different case quote from equipment");
            yield return "ui-trade-case-tool-offer";
            ShopClick("Review shelf");
            yield return null;
            ShopClick("Close page");
            Need(hud.ActivePage=="Upgrade" && s.Cash==70 && s.Goal(Bread.Croissant)==5,"Lost return path to equipment");
            yield return null;
            ShopClick("Buy equipment");
            Need(s.Capacity==10 && s.Cash==25 && s.Purchases==45 && s.Materials==0 &&
                s.Goal(Bread.Cheese)==4 && s.Goal(Bread.Croissant)==5 && s.InspectShelf().Remaining==1,
                "Equipment purchase also edited a goal or ordered extra bread");
            // Only the receipt runs here. Do not release a new guest while the
            // equipment sheet shows the debit, even on a slow capture host.
            if (uiReview)
            {
                Need(Says("보유 25골드"),"Receipt still shows the opening balance");
                AdvanceReviewTime(.14f);
                TickBakery(0);
                Need(Says("보유 25골드"),"Coin motion changed available cash");
                AdvanceReviewTime(.14f);
                TickBakery(0);
            }
            else
            {
                for (int i=0;i<1800 && !Says("보유 25골드");i++)
                {
                    yield return null;
                    TickBakery(0);
                }
            }
            Need(Says("보유 25골드") && s.VisitTime==0 && s.Cash==25,"Case debit did not settle");
            yield return "ui-trade-case-large";
            RoundTrip();

            var beyond=crowded.Copy();
            beyond.targets[1]=beyond.targets[2]=6;
            s=Load(beyond);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Compare projects");
            yield return null;
            ShopClick("Track Showcase");
            Need(Says("목표까지 6칸 부족 · 설치해도 2칸 부족"),"Suggested buying would solve the whole problem");
            yield return "ui-trade-case-over";
            ShopClick("Review shelf");
            Need(Says("조정해도 2칸 부족해요. 팔면 빈자리가 생겨요."),"Overpromised the single change");
            yield return "ui-trade-case-first-cut";
            ShopClick("Set target");
            Need(s.InspectShelf().Choice==Bread.Cheese && s.Cash==70,"Should offer another option");
            yield return null;
            ShopClick("Next project");
            Need(Says("목표까지 2칸 부족 · 설치하면 2칸 여유"),"Second shelf quote did not adapt");
            yield return "ui-trade-case-second";
            ShopClick("Review shelf");
            Need(Says("지금 목표 6개   ·   새 목표 4개") && Says("지금 진열대에 꼭 맞아요."),
                "Did not select the other bread");
            yield return "ui-trade-case-next-cut";
            ShopClick("Set target");
            Need(s.InspectShelf().Remaining==0 && !s.InspectShelf().CanTrim && s.Cash==70 && s.Purchases==0 &&
                s.Goal(Bread.Cheese)==4 && s.Goal(Bread.Croissant)==2 && s.Sales==0 && s.Completed==0,
                "Two manual decisions also committed an investment");
            yield return null;
            ShopClick("Close page");
            RoundTrip();
            beyond=crowded.Copy();
            beyond.automatic=false;
            s=Load(beyond);
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Compare projects");
            yield return null;
            ShopClick("Track Showcase");
            Need(Says("지금 0/6칸 사용 · 설치하면 10칸") &&
                !hud.Safe.GetComponentsInChildren<Button>().Any(x=>x.name=="Review shelf"),
                "An inactive goal demanded physical shelf space");
            yield return "ui-trade-case-manual";
            ShopClick("Skip purchase");
            yield return null;
            ShopClick("Close page");
            RoundTrip();

            // The same material warning belongs to direct equipment and
            // expansion quotes, not only the investment pinned on the HUD.
            var millBook=seed.Snapshot();
            millBook.opening=millBook.cash=120;
            s=Load(millBook.Copy());
            yield return null;
            ShopClick("Day");
            yield return null;
            ShopClick("Growth");
            yield return null;
            ShopClick("Grow Floor");
            Need(Says("구매 후 0골드 · 치즈빵 원가 5골드 부족") && KeyNamed("Confirm growth").interactable,
                "No working capital warning from the expansion route");
            yield return "ui-trade-mill-floor";
            ShopClick("Keep shop");
            yield return null;
            ShopClick("Close page");
            Need(s.Cash==120 && s.FloorLevel==0,"The expansion preview committed an investment");
            yield return null;

            millBook.opening=millBook.cash=45;
            millBook.automatic=true;
            s=Load(millBook.Copy());
            yield return null;
            ShopClick("Day");
            yield return null;
            ShopClick("Equipment");
            yield return null;
            ShopClick("Improve Showcase");
            Need(Says("구매 후 0골드 · 치즈빵 원가 5골드 부족") && KeyNamed("Buy equipment").interactable,
                "No working capital warning from equipment");
            yield return "ui-trade-mill-case";
            ShopClick("Buy equipment");
            Need(s.Cash==0 && s.Purchases==45 && s.Capacity==10 && !s.Snapshot().assisted,
                "Purchase included unrequested ingredients");
            yield return null;
            ShopClick("Close page");
            foreach (var v in Live(BakeryBusiness.Visit/50+1)) yield return v;
            Need(Says("무료 반죽") && s.Automatic && s.Customer==BuyerStep.Waiting && owner.CanAskMill &&
                s.Materials==0 && s.Step==BakeStep.Empty && owner.Pending==0,"Missing opt-in or free batch started itself");
            yield return "ui-trade-mill-door";
            ShopClick("Order");
            RevealOrder();
            Need(KeyNamed("Mill order").interactable && Says("무료 재료로 치즈빵 반죽"),"No free route in the order");
            yield return "ui-trade-mill-guest";
            ShopClick("Close page");
            yield return null;
            ShopClick("Shop door");
            ShopClick("Shop door");
            Need(owner.Pending==3 && !owner.CanAskMill && s.InBowl==0 && s.Automatic &&
                s.Cash==0 && s.Materials==0 && !s.Snapshot().assisted,"Repeated tap began another route");
            foreach (var v in Live(3)) yield return v;
            yield return "ui-trade-mill-flour";
            for (int i=0;i<300 && s.Step==BakeStep.Empty;i++)
                foreach (var v in Live(1)) yield return v;
            Need(s.Step==BakeStep.Kneading && s.Cash==0 && s.Count==1 && s.Batch.Id==Bread.Cheese &&
                s.Snapshot().assisted && s.Materials==0,"Wrong charge or sample size");
            yield return "ui-trade-mill-mix";
            RoundTrip();
            for (int i=0;i<600 && s.Completed==0;i++)
                foreach (var v in Live(1)) yield return v;
            Need(s.Served==1 && s.Completed==1 && s.Cash==10 && s.Sales==10 && s.Purchases==45 &&
                s.Materials==0 && !owner.CanAskMill,"First cash after emptying the till");
            foreach (var v in Live(5)) yield return v;
            yield return "ui-trade-mill-first-sale";
            RoundTrip();

            // Same waiting guest, same till. A quote must not spend the loaf.
            ShopBook PriceTicket(int stock,bool auto,bool lastOrder=false)
            {
                var saved=seed.Snapshot();
                saved.stock[1]=saved.made[1]=stock;
                saved.materials=stock*5;
                saved.cash=40-saved.materials;
                Need(BakeryBusiness.TryRestore(saved,out var store),"Cannot load price ticket");
                var session=new ShopRun(store);
                session.Automate(auto);
                Need(store.PostMenu(2) && store.SetTag(Bread.Cheese,160),"Cannot post high price");
                if (lastOrder)
                    while (store.Completed<store.Guests-1)
                    {
                        store.Advance(BakeryBusiness.Visit-store.VisitTime);
                        Need(store.LetGo(),"No last order");
                    }
                store.Advance(BakeryBusiness.Visit-store.VisitTime+100);
                Need(store.Deal>0 && store.CompareDeal(out _),"No discount");
                return store.Snapshot();
            }

            void ReadDeal(string id,string expected)
            {
                var key=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name==id);
                var touch=new PointerEventData(EventSystem.current)
                    { pointerId=92,position=BoundsOf(key).center,eligibleForClick=true };
                string before=Serialize(owner);
                key.OnPointerDown(touch);
                OtherFinger(id=="Sell once" ? "Change tag and sell" : "Sell once");
                key.Release(touch,PantryButton.HoldSeconds);
                key.OnPointerClick(touch);
                Need(!touch.eligibleForClick && hud.ActivePage=="Deal" && Says(expected) &&
                    Serialize(owner)==before,"Reading altered the order or lost the cost for "+id);

                touch.eligibleForClick=true;
                key.OnPointerDown(touch);
                key.OnPointerExit(touch);
                key.OnPointerUp(touch);
                key.OnPointerClick(touch);
                Need(!touch.eligibleForClick && hud.ActivePage=="Deal" && Serialize(owner)==before,
                    "Sliding away accepted a discount");
            }
            var comparison=PriceTicket(1,false);
            s=Load(comparison);
            yield return null;
            ShopClick("Order");
            RevealOrder();
            Need(KeyNamed("Compare discount").interactable,"Order lacks price comparison");
            var lineTap=hud.Safe.GetComponentInChildren<CounterDialogue>();
            var holdLine=new PointerEventData(EventSystem.current)
                { pointerId=13,position=BoundsOf(lineTap).center,eligibleForClick=true };
            ExecuteEvents.Execute(lineTap.gameObject,holdLine,ExecuteEvents.pointerDownHandler);
            OtherFinger("Goodbye");
            OtherFinger("Compare discount");
            InterruptInput();
            ExecuteEvents.Execute(lineTap.gameObject,holdLine,ExecuteEvents.pointerClickHandler);
            Need(!holdLine.eligibleForClick && hud.ActivePage=="Customer" && s.Completed==0,
                "Another finger dismissed the customer");
            yield return "ui-trade-discount-order";
            ShopClick("Compare discount");
            Need(Says("이번에 다 팔려요. 다음 빵은 직접 구워 주세요.") && Says("가격표 16골드") &&
                Says("가격표 10골드"),"Missing explanation after last loaf");
            ExpectChoice("Sell once","Change tag and sell",MenuChoice.Neither);
            yield return "ui-trade-discount-only";
            ReadDeal("Sell once","유지  ·  매출 0 · 재료비 0 · 이익 0골드");
            ReadDeal("Change tag and sell","변경  ·  매출 0 · 재료비 0 · 이익 0골드");
            ShopClick("Close page");
            yield return null;
            RevealOrder();
            Need(s.Completed==0 && s.Sales==0 && s.Price(Bread.Cheese)==16 &&
                s.Stock(Bread.Cheese)==1 && s.VisitTime==comparison.visitTime,"Preview settled an order");
            ShopClick("Compare discount");
            yield return null;
            ShopClick("Sell once");
            Need(s.Completed==1 && s.Sales==10 && s.LastPrice==10 && s.Price(Bread.Cheese)==16 &&
                s.RecentChange.cheaper==1 && !s.Haggle(),"One sale must not change the tag");
            RoundTrip();
            foreach (var v in Live(3)) yield return v;
            Need(SlipSays("+10골드\n다음 가격 16골드","+10\n다음 16"),"Receipt lost the original tag");
            yield return "ui-trade-discount-single";

            // Do not let the affirmative footer carry a second tap through
            // to a sale. Backing out and restoring zero both keep this guest.
            var refillTicket=PriceTicket(1,true);
            refillTicket.targets[(int)Bread.Cheese]=0;
            s=Load(refillTicket);
            yield return null;
            ShopClick("Order");
            yield return null;
            ShopClick("Compare discount");
            // Wait for the sheet layout before recording either footer position.
            yield return null;
            string pausedOrder=Serialize(owner);
            var acceptArea=BoundsOf(KeyNamed("Change tag and sell"));
            Need(s.CompareDeal(out var atZero) && atZero.CanRefill && atZero.Change.Covered==0,
                "No reason for a refill");
            ShopClick("Compare deal refill");
            yield return null;
            Need(hud.ActivePage=="Target" && Says("목표만 1개로") && Says("이후 이익  ·  이번만 0  /  변경 15골드"),
                "Wrong after-sale forecast");
            ShopClick("More loaves");
            ShopClick("Keep target");
            yield return null;
            Need(hud.ActivePage=="Deal" && Serialize(owner)==pausedOrder,"Target cancel changed the bill");
            ShopClick("Compare deal refill");
            yield return null;
            var saveGoal=KeyNamed("Set target");
            var sameSpot=BoundsOf(saveGoal).center;
            Need(acceptArea.Contains(sameSpot),"Non-overlapping deal controls");
            Click(saveGoal,sameSpot);
            TickBakery(0);
            yield return null;
            Click(KeyNamed("Change tag and sell"),sameSpot,.174);
            TickBakery(0);
            Need(Says("한 번 더 눌러 확인해요") && s.Sales==0 && s.Completed==0 &&
                s.Price(Bread.Cheese)==16 && s.Goal(Bread.Cheese)==1,"Goal edit leaked through to the till");
            ShopClick("Compare deal refill");
            yield return null;
            Need(!KeyNamed("Set target").interactable,"Offered an unchanged target");
            ShopClick("Fewer loaves");
            ShopClick("Set target");
            yield return null;
            Need(Serialize(owner)==pausedOrder && hud.ActivePage=="Deal","Reversing the goal lost this guest");
            ShopClick("Close page");
            yield return null;
            Need(hud.ActivePage=="Customer" && s.Completed==0,"Closing a discount dismissed the customer");

            var recurring=PriceTicket(3,true);
            s=Load(recurring);
            yield return null;
            ShopClick("Order");
            yield return null;
            ShopClick("Compare discount");
            Need(Says("이번만 할인") && Says("가격표 변경") && s.CompareDeal(out var preview) &&
                preview.Change.Covered>preview.Keep.Covered && preview.Keep.Requests==s.Guests-1,
                "Next order comparison includes this guest");
            ExpectChoice("Sell once","Change tag and sell",MenuChoice.Change);
            Need(Says("결제 10골드") && Says("예상 이익 15골드") && Says("예상 이익 0골드") &&
                Says("수요 3명 · 최대 3개"),"Missing stock or margin after the discount");
            yield return "ui-trade-discount-repeat";
            ReadDeal("Change tag and sell","변경  ·  매출 30 · 재료비 15 · 이익 15골드");
            ShopClick("Change tag and sell");
            Need(s.Sales==10 && s.Stock(Bread.Cheese)==2 && s.Price(Bread.Cheese)==10 &&
                s.RecentChange.before==160 && s.RecentChange.guests==0 && !s.RecentChange.skipTicket &&
                !s.Haggle(),"Tag did not change or the current guest counted twice");
            RoundTrip();
            foreach (var v in Live(3)) yield return v;
            Need(SlipSays("+10골드\n다음 가격 10골드","+10\n다음 10"),"Receipt retained a superseded tag");
            yield return "ui-trade-discount-tag";
            for (int i=0;i<160 && s.Completed<2;i++)
                foreach (var v in Live(1)) yield return v;
            Need(s.Completed==2 && s.Sales==20 && s.RecentChange.guests==1 && s.RecentChange.bought==1,
                "Next order did not use the price tag");
            ShopClick("Calendar");
            yield return null;
            ShopClick("Read reaction");
            yield return "ui-trade-discount-follow";
            RoundTrip();

            s=Load(PriceTicket(2,false,true));
            yield return null;
            ShopClick("Order");
            yield return null;
            ShopClick("Compare discount");
            Need(s.CompareDeal(out var endQuote) && endQuote.Tomorrow && s.Day==1 && s.Sales==0,
                "Preview crossed the day boundary");
            ExpectChoice("Sell once","Change tag and sell",MenuChoice.Change);
            Need(Says("예상 이익 8골드") && Says("결제 12골드"),"Closing sale mixed into tomorrow's margin");
            yield return "ui-trade-discount-tomorrow";
            ReadDeal("Change tag and sell","변경  ·  매출 12 · 재료비 4 · 이익 8골드");
            ShopClick("Change tag and sell");
            Need(s.PreviewTomorrow && s.Sales==endQuote.Payment && s.PricePercent(Bread.Cheese)==endQuote.Match,
                "Wrong closing payment");
            RoundTrip();
            for (int i=0;i<=BakeryBusiness.Exit/50 && s.Day==1;i++)
                foreach (var v in Live(1)) yield return v;
            Need(s.Day==2 && s.Sales==0 && s.YesterdaySales==endQuote.Payment &&
                s.Estimate(endQuote.Bread,endQuote.Match).Equals(endQuote.Change),"Wrong next-day quote");
            yield return "ui-trade-discount-next";
            RoundTrip();
            // The two previews do not place an order. Prices are independent of
            // the menu choice and a repeat tap must not undo an accepted change.
            s=Load(seed.Snapshot());
            Need(s.VisitDay(monday),"No weekly market");
            owner.Automate(true);
            yield return null;
            ShopClick("Mission");
            yield return null;
            ShopClick("Today");
            Need(Says("하루 목표 0/3   ·   모두 마치면 7골드   ·   한국 자정까지") && Says("장터 메뉴 비교"),
                "The empty daily page promised a payout");
            yield return "ui-trade-fair-shortcut";
            ShopClick("Plan fair");
            Need(s.CompareFair(out var market) && market.NowBread.Requests==2 &&
                market.OtherBread.Requests==5 && market.OtherBread.Covered==4 &&
                Says("장터 빵 5건 · 최대 4개") && Says("바꾸면 목표 가능 · 이익 +18골드") &&
                KeyNamed("Accept fair board").GetComponent<PaperSurface>().role==PaperRole.Primary &&
                KeyNamed("Keep fair board").GetComponent<PaperSurface>().role==PaperRole.Secondary,
                "Missing roll forecast");
            yield return "ui-trade-fair-choice";
            var confirmMarket=KeyNamed("Accept fair board");
            var heldMarket=new PointerEventData(EventSystem.current)
                { pointerId=12,position=BoundsOf(confirmMarket).center,eligibleForClick=true };
            ExecuteEvents.Execute(confirmMarket.gameObject,heldMarket,ExecuteEvents.pointerDownHandler);
            OtherFinger("Fair recipe");
            OtherFinger("Keep fair board");
            hud.InterruptTouch();
            ExecuteEvents.Execute(confirmMarket.gameObject,heldMarket,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(confirmMarket.gameObject,heldMarket,ExecuteEvents.pointerClickHandler);
            Need(s.MenuSelection==0 && !heldMarket.eligibleForClick && hud.ActivePage=="Fair",
                "Applied during interruption");
            ShopClick("Fair recipe");
            Need(hud.ActivePage=="Price","Missing market price editor");
            yield return "ui-trade-fair-price";
            ShopClick("Price 1");
            yield return null;
            ShopClick("Close page");
            Need(hud.ActivePage=="Fair" && s.CompareFair(out var dear) &&
                dear.OtherBread.Covered<market.OtherBread.Covered && !s.PostFair(market),
                "Old market after editing the price");
            yield return "ui-trade-fair-dear";
            ShopClick("Keep fair board");
            Need(s.MenuSelection==0 && s.PricePercent(Bread.Croissant)==120 && s.VisitGold==0,
                "Keep erased a separate price change");
            yield return null;
            ShopClick("Plan fair");
            yield return null;
            ShopClick("Fair recipe");
            yield return null;
            ShopClick("Price -1");
            yield return null;
            ShopClick("Close page");
            Need(s.CompareFair(out var low) && low.OtherBread.Covered==5 && s.Cash==40,"Lower quote");
            yield return "ui-trade-fair-low";
            ShopClick("Accept fair board");
            Need(hud.ActivePage=="Daily" && s.MenuSelection==4 && !s.PostFair(low) &&
                s.Visits.Reward==0 && s.Sales==0 && s.Automatic,"Market paid for a forecast");
            yield return "ui-trade-fair-accepted";
            ShopClick("Plan fair");
            Need(s.CompareFair(out var backToBoth) && backToBoth.Current==4 &&
                backToBoth.Alternative==0 && s.MenuSelection==4 && Says("둘 다 목표 가능 · 바꾸면 이익 -2골드") &&
                KeyNamed("Keep fair board").GetComponent<PaperSurface>().role==PaperRole.Primary &&
                KeyNamed("Accept fair board").GetComponent<PaperSurface>().role==PaperRole.Secondary,
                "Cheaper mixed menu marked as the better offer");
            yield return "ui-trade-fair-return";
            ShopClick("Close page");
            yield return null;
            ShopClick("Continue sales");
            for (int i=0;i<5000 && s.Visits.festival<2;i++) TickBakery(.05f);
            Need(s.Visits.festival==2 && !s.CanCollectVisit,"Two orders paid the festival");
            RoundTrip();
            yield return "ui-trade-fair-selling";
            ShopClick("Mission");
            yield return null;
            ShopClick("Today");
            yield return null;
            ShopClick("Plan fair");
            Need(s.CompareFair(out var half) && half.Need==2,"Wrong market progress");
            yield return "ui-trade-fair-half";
            ShopClick("Keep fair board");
            yield return null;
            ShopClick("Continue sales");
            for (int i=0;i<5000 && !s.Visits.FairComplete;i++) TickBakery(.05f);
            Need(s.Visits.Reward==5 && !s.CompareFair(out _),"Fair did not finish");
            yield return null;
            ShopClick("Mission");
            yield return null;
            ShopClick("Today");
            Need(Says("장터 5골드 받기") && !Says("하루 5골드 받기"),"Fair prize looked like a daily goal");
            Need(Says("하루 목표 0/3   ·   모두 마치면 7골드   ·   한국 자정까지") &&
                Says("장터 5골드 받기") && !Says("하루 7골드 받기"),"Weekly and daily pay overlap");
            yield return "ui-trade-fair-prize";
            int beforeMarket=s.Cash;
            ShopClick("Claim today");
            Need(s.Cash==beforeMarket+5 && !s.CollectVisit(market.Date,5) && s.VisitGold==5,
                "Paid twice for four rolls");
            RoundTrip();
            yield return "ui-trade-fair-paid";
            s=Load(seed.Snapshot());
            Need(s.VisitDay(monday+7*86400) && s.PostMenu(4) && s.SetGoal(Bread.Cheese,0),
                "Could not set up next week's market");
            foreach (var v in Live(64)) yield return v;
            Need(s.Wanted==Bread.Croissant,"No existing order");
            yield return null;
            ShopClick("Mission");
            yield return null;
            ShopClick("Today");
            yield return null;
            ShopClick("Plan fair");
            Need(s.CompareFair(out var off) && off.OtherBread.Requests==4 &&
                off.OtherBread.Covered==0 && !off.Automatic,"Missing manual market hint");
            yield return "ui-trade-fair-manual";
            ShopClick("Accept fair board");
            Need(!s.Automatic && s.MenuSelection==2 && s.Wanted==Bread.Croissant &&
                s.Goal(Bread.Cheese)==0 && s.VisitGold==0,"Market replaced the order or enabled baking");
            yield return null;
            ShopClick("Continue sales");
            yield return "ui-trade-fair-hold";
            RoundTrip();
            // Price and menu estimates are a ceiling. See preparation costs, a
            // full tray or a prior customer's reservation before accepting.
            var poor=seed.Snapshot();
            poor.automatic=true;
            poor.cash=poor.opening=5;
            s=Load(poor);
            Need(s.VisitDay(monday),"No low cash market");
            yield return null;
            ShopClick("Mission");
            yield return null;
            ShopClick("Today");
            yield return null;
            ShopClick("Plan fair");
            Need(Says("한 개 더 구우려면 재료비 2골드가 더 필요해요.") && s.Cash==5 &&
                KeyNamed("Keep fair board").GetComponent<PaperSurface>().role==PaperRole.Secondary &&
                KeyNamed("Accept fair board").GetComponent<PaperSurface>().role==PaperRole.Secondary,
                "Unfunded offer highlighted on the market");
            yield return "ui-trade-fair-cost";
            var jammed=seed.Snapshot();
            jammed.automatic=true;
            jammed.stock[1]=jammed.made[1]=6;
            jammed.materials=30;
            jammed.cash=10;
            s=Load(jammed);
            Need(s.VisitDay(monday),"No full case market");
            yield return null;
            ShopClick("Mission");
            yield return null;
            ShopClick("Today");
            yield return null;
            ShopClick("Plan fair");
            Need(Says("진열대가 꽉 찼어요. 먼저 남은 빵을 팔아요.") && s.Space==0,"No full case warning");
            yield return "ui-trade-fair-full";
            s=Load(crowded.Copy());
            Need(s.VisitDay(monday),"No crowded market");
            s.Advance(BakeryBusiness.Visit);
            TickBakery(0);
            yield return null;
            ShopClick("Mission");
            yield return null;
            ShopClick("Today");
            yield return null;
            ShopClick("Plan fair");
            Need(Says("바꾸면 진열대가 3칸 모자라요. 수량을 조절해요.") &&
                s.Wanted==Bread.Cheese && s.Goal(Bread.Croissant)==5,"Missing reserved spaces");
            yield return "ui-trade-fair-room";
            ShopClick("Keep fair board");
            RoundTrip();

            // The unopened store must not create a target. Follow the first
            // missing step from the dispatch sheet without paying for it.
            IEnumerable<string> OpenDispatch()
            {
                yield return null;
                ShopClick("Day");
                yield return null;
                ShopClick("Growth");
                yield return null;
                ShopClick("Dispatch");
            }
            s=Load(seed.Snapshot());
            foreach (var v in OpenDispatch()) yield return v;
            Need(Says("매장 증축 · 120골드") && !Says("자동 꺼짐"),"No path to the first outlet");
            yield return "ui-trade-first-site";
            ShopClick("Next outlet");
            Need(Says("매장 증축") && !KeyNamed("Confirm growth").interactable && s.FloorLevel==0,
                "A locked branch charged the player");
            var station=seed.Snapshot();
            station.day=12;
            station.floor=station.staff=station.branches=1;
            station.opening=station.cash=350;
            s=Load(station);
            owner.Automate(true);
            foreach (var v in OpenDispatch()) yield return v;
            Need(Says("매장 증축 · 260골드") && Says("식빵 목표 0개") &&
                !hud.Safe.GetComponentsInChildren<Button>().Any(x=>x.name=="Cheese goal" || x.name=="Auto ship 1"),
                "Closed outlet has an active contract");
            yield return "ui-trade-one-site";
            ShopClick("Auto ship 0");
            Need(s.AutoShip(0) && Says("자동 대기"),"Zero-target outlet not explained");
            yield return "ui-trade-no-loaf";
            string beforeOffer=Serialize(owner);
            ShopClick("Loaf goal");
            yield return null;
            Need(Says("1개 보기") && !KeyNamed("Set target").interactable,"No loaf quote");
            ShopClick("More loaves");
            yield return null;
            ShopClick("More loaves");
            yield return null;
            ShopClick("Try dispatch goal");
            yield return null;
            Need(Says("되돌리기") && Says("목표 1개로 변경") && Serialize(owner)==beforeOffer,
                "Preview took payment or reserved a delivery");
            ShopClick("Try dispatch goal");
            yield return null;
            Need(Says("목표 2개로 변경") && Says("1개 보기"),"Preview lost my manual quantity");
            ShopClick("Keep target");
            yield return null;
            Need(hud.ActivePage=="Dispatch" && Serialize(owner)==beforeOffer,"Preview changed my standing order");
            ShopClick("Orders 0");
            yield return null;
            ShopClick("Order target");
            Need(s.Goal(Bread.Loaf)==0 && Says("목표만 적용") &&
                Says($"목표 1개 · 지금 1개 구우면 재료비 {s.BatchCost(ShopMenu.Loaf,1)}골드"),"Target or material cost changed");
            yield return "ui-trade-one-loaf";
            ShopClick("Back to outlets");
            Need(s.Goal(Bread.Loaf)==0 && s.Shipped==0,"Cancelling changed the policy");
            yield return null;
            ShopClick("Orders 0");
            yield return null;
            ShopClick("Order target");
            yield return null;
            ShopClick("Sign order");
            Need(s.Goal(Bread.Loaf)==1 && s.Shipped==0 && s.Materials==0 && Says("자동 켜짐"),"Bad target change");
            RoundTrip();
            yield return "ui-trade-route-ready";
            ShopClick("Next outlet");
            Need(Says("매장 증축") && KeyNamed("Confirm growth").interactable,"Wrong second outlet step");
            yield return null;
            ShopClick("Confirm growth");
            Need(s.FloorLevel==2 && s.Cash==90,"Second floor did not cost 260");
            yield return null;
            ShopClick("Dispatch");
            Need(Says("후추 채용 · 200골드"),"Expansion did not reveal the next hire");
            yield return "ui-trade-next-hire";
            RoundTrip();

            var lateTray=seed.Snapshot();
            lateTray.day=12;
            lateTray.floor=lateTray.staff=lateTray.branches=2;
            lateTray.regulars=2;
            lateTray.opening=90;
            lateTray.equipment=7;
            lateTray.stock[1]=lateTray.made[1]=2;
            lateTray.materials=8;
            lateTray.cash=82;
            s=Load(lateTray);
            lateTray.completed=lateTray.missed=s.Guests-1;
            s=Load(lateTray);
            Need(s.PostMenu(1<<(int)Bread.Cheese) && s.Order(0,1),"Cannot stage the last order");
            s.Advance(BakeryBusiness.Visit+1200);
            Need(s.PreviewTomorrow && s.Served==1 && s.Stock(Bread.Cheese)==1,"No overnight reservation");
            RoundTrip();
            foreach (var v in OpenDispatch()) yield return v;
            Need(Says("내일 몫") && !KeyNamed("Ship 0").interactable && !KeyNamed("Ship 1").interactable,
                "Last piece of tomorrow's order is offered to the branches");
            yield return "ui-trade-overnight";
            ShopClick("Orders 0");
            Need(Says("마지막 한 개는 내일 첫 손님 몫이에요."),"Conditions lost the reservation");
            yield return "ui-trade-first-loaf";
            ShopClick("Back to outlets");
            Need(s.Shipped==0 && s.Stock(Bread.Cheese)==1,"Reviewing terms shipped a loaf");
            RoundTrip();

            foreach (bool overbooked in new[]{false,true})
            {
                var shortBook=seed.Snapshot();
                shortBook.floor=shortBook.staff=shortBook.branches=1;
                shortBook.opening=shortBook.cash=overbooked ? 40 : 0;
                s=Load(shortBook);
                Need(s.SetAutoShip(0,true) && s.SetGoal(Bread.Cheese,overbooked ? 4 : 3),"Could not stage a new route");
                owner.Automate(true);
                foreach (var v in OpenDispatch()) yield return v;
                yield return null;
                ShopClick("Orders 0");
                yield return null;
                ShopClick("Order target");
                string warning=overbooked ? "목표 1개로 올리면 진열 1칸 부족 · 팔리면 보충해요." :
                    $"목표 1개 · 한 개를 구우려면 {s.BatchCost(ShopMenu.Loaf,1)}골드 더 필요해요.";
                Need(Says(warning) && s.Goal(Bread.Loaf)==0 && s.Shipped==0,"Missing cost of a loaf on the contract");
                yield return overbooked ? "ui-trade-route-space" : "ui-trade-route-cash";
                ShopClick("Close page");
                Need(s.Cash==shortBook.cash && s.Goal(Bread.Loaf)==0,"Review spent cash");
                RoundTrip();
            }
            s=Load(branches);
            Need(s.Order(0,1) && s.Ship(1),"Could not supply the higher bidder");
            foreach (var v in OpenDispatch()) yield return v;
            Need(Says("지점 매출 12골드") && s.Spare(Bread.Cheese)==1 && s.Shipped==1,"Stale surplus after selling to the park");
            yield return "ui-trade-route-total";
            ShopClick("Ship 0");
            Need(s.Cash==branches.cash+23 && s.Shipped==2 && s.Stock(Bread.Cheese)==1 &&
                !KeyNamed("Ship 1").interactable && !KeyNamed("Ship 0").interactable,"Counted shared surplus twice");
            RoundTrip();
            // A counter payment and an automatic delivery share one coin
            // flight. Show the two amounts separately, including a final
            // invitation tip in the counter amount only.
            foreach (bool invite in new[]{false,true})
            {
                var till=seed.Snapshot();
                till.floor=till.staff=till.branches=2;
                till.stock[1]=till.made[1]=3;
                till.materials=15;
                till.cash=25;
                if (invite) till.dining.post=new NeighbourPost {issue=1, left=1, bread=Bread.Cheese, tip=2};
                s=Load(till);
                int site=invite ? 1 : 0;
                Need(s.PostMenu(1<<(int)Bread.Cheese) && s.Order(0,1) && s.SetAutoShip(site,true),"No active route");
                owner.Automate(true);
                for (int i=0;i<120 && s.Served==0;i++) TickBakery(.05f);
                int paid=invite ? 12 : 10;
                string amounts=invite ? "본점 +12 (팁 2 포함)\n공원점 +12골드" : "본점 +10골드\n역 앞점 +11골드";
                string folded=invite ? "본점 12\n공원 12\n팁 2" : "본점 10\n역 앞 11";
                Need(s.CheckoutBranch==site && s.Served==1 && s.Shipped==1 && s.LastPrice==paid &&
                    s.Sales==paid+s.Contract(site).Price && SlipSays(amounts,folded),"Automatic receipt mixed price, tips or dispatch");
                yield return invite ? "ui-trade-route-tip" : "ui-trade-route-sale";
                int sold=s.Sales;
                // Releasing a press at 1.6 s used to miss a receipt that
                // disappeared 0.7 s before the customer actually left.
                for (int i=0;i<27;i++) TickBakery(.05f);
                var bill=KeyNamed("Order");
                Need(bill && s.CheckoutBranch==site,"No receipt for departing customer");
                var pressBill=new PointerEventData(EventSystem.current)
                    {pointerId=2,position=BoundsOf(bill).center,eligibleForClick=true};
                ExecuteEvents.Execute(bill.gameObject,pressBill,ExecuteEvents.pointerDownHandler);
                for (int i=0;i<5;i++) TickBakery(.05f);
                Need(SlipSays(amounts,folded) && bill.GetComponent<PaperSurface>().Pressed,
                    "Delivery receipt vanished under the finger before the guest left");
                ExecuteEvents.Execute(bill.gameObject,pressBill,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(bill.gameObject,pressBill,ExecuteEvents.pointerClickHandler);
                TickBakery(0);
                Need(hud.ActivePage=="Dispatch" && s.Sales==sold && s.Shipped==1,"Receipt charged or opened wrong page");
                yield return null;
                ShopClick("Close page");
                yield return null;
                ShopClick("Close page");
                Need(SlipSays(amounts,folded),"Receipt unavailable after closing the branch page");
                pressBill.eligibleForClick=true;
                ExecuteEvents.Execute(bill.gameObject,pressBill,ExecuteEvents.pointerDownHandler);
                for (int i=0;i<60 && s.Customer==BuyerStep.Leaving;i++) TickBakery(.05f);
                ExecuteEvents.Execute(bill.gameObject,pressBill,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(bill.gameObject,pressBill,ExecuteEvents.pointerClickHandler);
                Need(!hud.Blocked && s.CheckoutBranch==-1 && !SlipSays(amounts,folded) &&
                    s.Sales==sold && s.Shipped==1,"Stale dispatch receipt reached a later guest");
                RoundTrip();
            }
            // A second tap at the same location would buy a table before
            // the price can be read. Exercise the intersection of the two
            // real, raycastable buttons, including compact and tablet layouts.
            s=Load(seed.Snapshot());
            yield return null;
            ShopClick("Calendar");
            yield return null;
            var openEstimate=KeyNamed("Next project");
            var area=BoundsOf(openEstimate);
            ShopClick("Next project");
            yield return null;
            var payArea=BoundsOf(KeyNamed("Invest now"));
            float x1=Math.Max(area.xMin,payArea.xMin),x2=Math.Min(area.xMax,payArea.xMax);
            float y1=Math.Max(area.yMin,payArea.yMin),y2=Math.Min(area.yMax,payArea.yMax);
            Need(x2>x1 && y2>y1,"Expected overlapping button positions across pages");
            var common=new Vector2((x1+x2)/2,(y1+y2)/2);
            Need(Says("빵 먼저") && Says("치즈빵 2개 가능") && Says("반죽 후 25골드") &&
                Says("구매 후 10골드") && KeyNamed("Prepare before tables").interactable,"No payment comparison");
            ShopClick("Close page");
            yield return null;
            Click(KeyNamed("Next project"),common);
            yield return null;
            Click(KeyNamed("Invest now"),common,.184);
            Need(s.Tables==2 && s.Cash==40 && s.Purchases==0 && hud.ActivePage=="Plan" &&
                Says("한 번 더 눌러 확인해요"),"Double tap spent the table budget");
            yield return "ui-trade-repeat";
            Click(KeyNamed("Invest now"),common,.21);
            Need(s.Tables==2 && s.Cash==40 && s.Purchases==0 && hud.ActivePage=="Plan",
                "A third fast tap spent the table budget");
            Click(KeyNamed("Invest now"),common,.61);
            Need(s.Tables==4 && s.Purchases==30 && s.Cash==10 && !hud.Blocked,"Explicit purchase blocked");
            RoundTrip();

            if (uiReview)
            {
                s=Load(seed.Snapshot());
                yield return null;
                ShopClick("Calendar");
                yield return null;
                ShopClick("Next project");
                yield return null;
                ShopClick("Prepare before tables");
                yield return null;
                Need(!s.Automatic && s.Portions==3 && owner.Pending>0 && s.Cash==40 && s.Purchases==0 &&
                    owner.FirstTrayAfterTables().Preparing && CalendarSays("테이블 30골드"),
                    "A pickup bought tables or lost the material bill");
                for (int i=0;i<400 && !owner.CanChangeOrder;i++) TickBakery(.05f);
                yield return null;
                Need(s.Bill==15 && Says("반죽하기") && s.Cash==40,"The quoted tray changed");
                ShopClick("Calendar");
                yield return null;
                ShopClick("Next project");
                yield return null;
                Need(KeyNamed("Continue baking").interactable,"Reordered a tray in progress");
                ShopClick("Invest now");
                yield return null;
                int shortageSeconds=(BakeryBusiness.Visit+BakeryBusiness.Patience-s.VisitTime+999)/1000;
                var lowTicket=hud.Safe.Find("Storefront/Order");
                string shortageHint=$"치즈빵 잔액 부족 · {s.WaitingBehind}명 대기 · {shortageSeconds}초";
                var printed=string.Join(" ",lowTicket.GetComponentsInChildren<Text>().Select(t=>t.text));
                Need(s.Portions==3 && s.Cash==10 && s.Purchases==30 && s.Materials==0 &&
                    owner.TrayShortfall==5 && Says("수량 조절") &&
                    lowTicket.GetComponent<PaperSurface>().Hint==shortageHint && printed.Contains("잔액 부족") &&
                    printed.Contains(s.WaitingBehind+"명") && printed.Contains(shortageSeconds+"초"),
                    "Investment changed the bowl or the waiting customer's shortfall");
                ShopClick("Shop door");
                yield return null;
                Need(Says("구울 수량 줄이기") && Says("5골드 남음") && Says("0골드 남음") && Says("5골드 부족") &&
                    Says("2개까지 가능해요 · 아래 재료를 누르면 하나씩 빼요") && !KeyNamed("Quantity 3").interactable && KeyNamed("Quantity 2").interactable,
                    "Offered a tray without enough gold");
                var locked=KeyNamed("Quantity 3");
                var contact=new PointerEventData(EventSystem.current)
                    {pointerId=8,position=BoundsOf(locked).center,eligibleForClick=true};
                ExecuteEvents.Execute(locked.gameObject,contact,ExecuteEvents.pointerDownHandler);
                Need(locked.GetComponent<PaperSurface>().Pressed && Says("재료비 5골드가 더 필요해요"),
                    "The blocked tray needs an immediate reason");
                yield return null;
                ExecuteEvents.Execute(locked.gameObject,contact,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(locked.gameObject,contact,ExecuteEvents.pointerClickHandler);
                Need(s.Materials==0 && s.Cash==10 && s.Portions==3 && s.InBowl==2 &&
                    hud.ActivePage=="Portions","A blocked press spent money or lost the bowl");
                yield return null;
                ShopClick("Quantity 2");
                yield return null;
                Need(Says("반죽하기") && s.Portions==2 && s.Bill==10 && s.Cash==10 && s.Materials==0,
                    "Changing the quantity bought or discarded the dough");
                ShopClick("Shop door");
                for (int i=0;i<200 && s.Materials==0;i++) TickBakery(.05f);
                Need(s.Cash==0 && s.Materials==10 && s.Purchases==30 && s.Tables==4 && !s.Automatic,
                    "The table and the dough were not charged exactly once");
                RoundTrip();
            }

            // Same prices, different order of operations. Don't let the
            // purchase drown out the counter when it leaves no ingredient cash.
            s=Load(tight);
            yield return null;
            foreach (var v in Live(44)) yield return v;
            ShopClick("Calendar");
            Need(Says("구매하면 크루아상 원가 3골드 부족") && Says("빵 건네기") &&
                KeyNamed("Quick help").GetComponent<PaperSurface>().role==PaperRole.Primary &&
                KeyNamed("Quick help").GetComponent<PaperSurface>().fill==Pigment.Cheese400 &&
                KeyNamed("Next project").GetComponent<PaperSurface>().role==PaperRole.Secondary,
                "No immediate choice to cover the ingredient cost");
            yield return "ui-trade-earmark";
            ShopClick("Quick help");
            Need(s.Cash==44 && s.Purchases==0 && s.Served==1 && s.Tables==2,"Sold and invested together");
            yield return null;
            ShopClick("Calendar");
            Need(!Says("구매하면 크루아상 원가 3골드 부족") &&
                KeyNamed("Next project").GetComponent<PaperSurface>().role==PaperRole.Primary,
                "Investment did not recover after the counter sale");
            yield return "ui-trade-cleared";

            // The last visitor is still on screen. The following day's
            // closing figures must match an isolated quote exactly.
            foreach (bool staff in new[]{false,true})
            {
                var dusk=seed.Snapshot();
                dusk.opening=dusk.cash=34;
                if (staff) dusk.staff=dusk.floor=1;
                s=Load(dusk);
                for (int i=0;i<5000 && !s.PreviewTomorrow;i++) TickBakery(.1f);
                var tomorrowCash=s.BudgetFor(FitOut.Tables);
                int departure=s.VisitTime;
                Need(s.PreviewTomorrow && s.Day==1 && tomorrowCash.Available==(staff ? 0 : 4) &&
                    tomorrowCash.Ingredient==4 && tomorrowCash.Missing==(staff ? 4 : 0),"Wrong cash at exit");
                yield return null;
                ShopClick("Calendar");
                if (staff) Need(Says("구매하면 내일 치즈빵 원가 4골드 부족"),"Missing tomorrow's shortfall");
                yield return null;
                ShopClick("Next project");
                Need(Says(staff ? "내일 0골드 · 치즈빵 1개에 4골드" : "내일 4골드 · 치즈빵 1개에 4골드") &&
                    (!staff || Says("급여 4골드 차감 · 재료비 4골드 부족")) && departure==s.VisitTime,
                    "Closing estimate changed the books or ignored wages");
                yield return staff ? "ui-trade-paid-night" : "ui-trade-next-piece";
                ShopClick("Invest now");
                TickBakery(-departure/1000f+.1f);
                Need(s.Day==2 && s.Cash==tomorrowCash.Available && s.YesterdayPurchases==30 &&
                    s.YesterdayWages==tomorrowCash.Wages && s.NextPiece().cost==4,"Double charge at rollover");
                RoundTrip();
            }
            // Another customer need not be worth the discount. Keep the
            // two quotes on the same real morning, before the first sale.
            s=Load(seed.Snapshot());
            owner.Automate(true);
            Need(s.PostMenu(0) && s.SetTag(Bread.Croissant,110) && s.SetGoal(Bread.Croissant,2),
                "Could not set the croissant price");
            for (int i=0;i<3400 && s.Day==1;i++) TickBakery(.05f);
            Need(s.Day==2 && s.Yesterday.priceMiss==Bread.Croissant && s.Yesterday.refusedLimit==14,
                "Lost yesterday's croissant budget");
            yield return null;
            ShopClick("Ledger");
            yield return null;
            ShopClick("Last shift");
            yield return null;
            ShopClick("Review price");
            yield return null;
            Need(Says("어제 예산 14골드면 1개 더 팔아도 이익은 3골드 줄어요") &&
                Says("14골드 보기") && Says("변경 없음"),"The quote hid a volume/margin tradeoff");
            ShopClick("Try budget");
            yield return null;
            Need(Says("매출 +2 · 재료비 +5 · 이익 -3골드") && Says("14골드로 바꾸기") &&
                Says("되돌리기") &&
                Says("3/3명  (+1)") && Says("27골드  (-3)") && s.Price(Bread.Croissant)==20 && s.Sales==0,
                "A larger volume hid the loss per batch");
            yield return "ui-trade-more-for-less";
            ShopClick("Undo price");
            Need(s.Price(Bread.Croissant)==20 && s.Sales==0,"Checking another volume changed the price");
            RoundTrip();
            // The cash comparison is reversed the next day. A higher cash
            // balance alone doesn't tell us which shop has more goods left.
            var sameMorning=s.Snapshot();
            foreach (bool lowered in new[]{false,true})
            {
                s=Load(sameMorning.Copy());
                if (lowered) Need(s.SetTag(Bread.Croissant,80),"Missing the quoted price");
                for (int i=0;i<4400 && s.Day==2;i++) TickBakery(.05f);
                int loavesAtOpen=lowered ? 1 : 4;
                Need(s.Day==3 && s.Cash==(lowered ? 108 : 98) && s.OpeningLoaves==loavesAtOpen &&
                    s.YesterdaySales==(lowered ? 82 : 80) && s.YesterdayMaterials==(lowered ? 18 : 26),
                    "Closing balance lost the cost of tomorrow's bread");
                yield return null;
                var dayThree=JsonUtility.ToJson(s.Snapshot());
                ShopClick("Ledger");
                yield return null;
                ShopClick("Last shift");
                yield return null;
                ShopClick("Review money");
                yield return null;
                CheckOrderInk();
                CheckReview(hud.Safe.GetComponentsInChildren<PaperSurface>());
                Need(Says($"오늘로 넘긴 빵 {loavesAtOpen}개") && Says("작업 중인 빵 포함") &&
                    Says($"어제 이익  +{s.YesterdayProfit}골드") && JsonUtility.ToJson(s.Snapshot())==dayThree,
                    "Reading the next receipt changed the count or balance");
                RoundTrip();
            }
            if (uiReview)
            {
                var fullTill=seed.Snapshot();
                fullTill.opening=fullTill.cash=999999999;
                s=Load(fullTill);
                foreach (var v in HoldProject("테이블 30골드 · 구매 후 999,999,969골드")) yield return v;
                var close=tight.Copy();
                close.cash=28;
                close.opening=33;
                s=Load(close);
                foreach (var v in Live(44)) yield return v;
                Need(s.CanServe,"No guest while checking the quote");
                foreach (var v in HoldProject("테이블 30골드 · 2골드 더 필요","테이블 30골드 · 구매 후 8골드"))
                    yield return v;
                RoundTrip();
            }

            // Before there is enough cash, a single live ticket can make
            // the difference. Even if it does, never buy the goal implicitly.
            foreach (int coins in new[]{17,20,28})
            {
                var near=tight.Copy();
                near.cash=coins;
                near.opening=coins+5;
                s=Load(near);
                yield return null;
                foreach (var v in Live(2)) yield return v;
                Need(CalendarSays(coins>=21 ? "테이블 "+(30-coins)+"골드 더" : "테이블 30골드") &&
                    !s.TrackedProject.HasValue,"Calendar should count down from 70 percent");
                Need(s.TrackProject(FitOut.Tables),"No table plan");
                foreach (var v in Live(44)) yield return v;
                yield return null;
                ShopClick("Calendar");
                yield return null;
                string effect=coins==17 ? "구매까지 3골드 더" : coins==20 ? "사면 재료비 7골드 부족" : "사면 8골드 남음";
                Need(Says("지금 팔면 +10골드 · "+effect),"Calendar omitted the current customer");
                ShopClick("Next project");
                Need(Says("치즈빵 · 10골드") && Says("지금 팔면 +10골드 · "+effect) && !KeyNamed("Invest now").interactable &&
                    KeyNamed("Sell first").interactable && s.Cash==coins && s.Stock(Bread.Cheese)==1,
                    "Cash progress confused with a sale or a funded purchase");
                yield return coins==17 ? "ui-trade-still-saving" :
                    coins==20 ? "ui-trade-empty-wallet" : "ui-trade-one-away";
                if (coins==28)
                {
                    ShopClick("Close page");
                    Need(s.Cash==coins && s.Sales==0 && s.TrackedProject==FitOut.Tables,"Dismissal spent cash");
                    yield return null;
                    ShopClick("Next project");
                    yield return null;
                }
                ShopClick("Sell first");
                Need(!hud.Blocked && s.Cash==coins+10 && s.Served==1 && s.Purchases==0 &&
                    s.TrackedProject==FitOut.Tables && s.Tables==2,"One sale also bought the table");
                if (coins==28)
                {
                    foreach (var v in Live(8)) yield return v;
                    Need(Says("판매 직후 38골드 · 테이블 비용 확보"),"Cannot tell when to revisit the plan");
                    yield return "ui-trade-table-covered";
                }
                RoundTrip();
            }

            var nearCase=seed.Snapshot();
            nearCase.opening=38;
            nearCase.cash=23;
            nearCase.stock[1]=nearCase.made[1]=3;
            nearCase.materials=15;
            nearCase.dining.moreTables=true;
            nearCase.floor=nearCase.staff=nearCase.branches=1;
            s=Load(nearCase);
            yield return null;
            owner.Automate(true);
            Need(s.Order(0,1) && s.SetAutoShip(0,true) && s.TrackProject(FitOut.Showcase),
                "Could not prepare the store and station");
            // Keep the counter ticket and the production policy independent.
            Need(s.SetGoal(Bread.Cheese,1) && s.SetGoal(Bread.Croissant,0),"Could not suspend the second batch");
            foreach (var v in Live(44)) yield return v;
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Next project");
            Need(Says("치즈빵 세트 · 14골드") && Says("우유 원가 -3 · 납품 +11") &&
                Says("지금 팔면 +22골드 · 사면 재료비 7골드 부족") && s.Cash==23 && s.Sales==0,
                "Window set, outlet, milk or next batch missing from funding preview");
            yield return "ui-trade-combined-sale";
            ShopClick("Sell first");
            Need(s.Sales==25 && s.LastPrice==14 && s.BranchIncome==11 && s.Materials==18 && s.Cash==45 &&
                s.Shipped==1 && s.Served==1 && !s.Owns(FitOut.Showcase) && s.TrackedProject==FitOut.Showcase,
                "Did not reconcile till, dispatch and materials");
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Next project");
            Need(Says("구매 후 0골드 · 크루아상 1개에 7골드") && KeyNamed("Invest now").interactable &&
                KeyNamed("Skip purchase"),"Paid ticket was still available after checkout");
            yield return "ui-trade-combined-after";
            RoundTrip();

            // Confirm both exits with the same stock and cash. Dismissing the
            // forecast must leave the sign up. A sign never changes the bowl.
            s=Load(sign);
            Need(s.Promote(Bread.Croissant),"Could not put up the original sign");
            yield return null;
            ShopClick("Calendar");
            yield return null;
            ShopClick("Special");
            yield return null;
            ShopClick("Promote");
            Need(s.Special==Bread.Cheese && s.Target.Id==Bread.Croissant && Says("추천 바꾸기") &&
                Says("추천 · 전체 예상 이익 9골드 감소") && s.Cash==sign.cash && s.Sales==0,
                "Lost the recipe or cannot revisit the recommendation");
            yield return "ui-trade-reconsider";
            ShopClick("Promote");
            Need(Says("지금 · 치즈빵 추천 · 예상 이익 29골드") && Says("이익 38골드 (+9)") &&
                Says("이익 26골드 (-3)") && Says("수요 4명 · 3개 더 굽기") && Says("크루아상 복원") &&
                s.Cash==sign.cash && s.Sales==0,"Sign options disagree");
            yield return "ui-trade-sign-decisions";
            ShopClick("Close page");
            Need(s.Special==Bread.Cheese && s.Featured.Id==Bread.Cheese && Says("추천 바꾸기"),
                "Dismissing the forecast removed the sign");
            yield return null;
            ShopClick("Promote");
            yield return null;
            ShopClick("Restore sign");
            Need(s.Special==Bread.None && s.Featured.Id==Bread.Croissant && s.Cash==sign.cash &&
                s.EstimateBoard(s.MenuSelection).Margin==38 && s.Target.Id==Bread.Croissant &&
                Says("크루아상 복원 · 예상 이익 +9골드"),"Original loaf not restored");
            // A small sheet lends its heading to the success toast. Ensure the
            // heading returns when the toast expires, without changing the sign.
            if (uiReview) AdvanceReviewTime(2.25f);
            else
            {
                double afterNotice=Time.unscaledTimeAsDouble+2.25;
                while (Time.unscaledTimeAsDouble<afterNotice) yield return null;
            }
            hud.Fit(Safe,Screen.width,Screen.height,Screen.dpi/160);
            Need(Says("크루아상") && !Says("크루아상 복원 · 예상 이익 +9골드") && s.Featured.Id==Bread.Croissant,
                "Restored title still covered by the notice");
            yield return "ui-trade-original-menu";
            RoundTrip();
            ShopClick("Close page");
            yield return null;
            ShopClick("Special");
            yield return null;
            ShopClick("Promote");
            yield return null;
            ShopClick("Promote");
            yield return null;
            ShopClick("Clear tip");
            Need(s.Special==Bread.None && s.Featured.Id==Bread.Cheese && s.Cash==sign.cash &&
                s.EstimateBoard(s.MenuSelection).Margin==26 && s.Target.Id==Bread.Croissant &&
                Says("추천하기") && Says("추천 해제 · 예상 이익 -3골드"),"Removing just the tip undid another choice");
            yield return "ui-trade-tip-removed";
            RoundTrip();

            // Compare the last piece with automatic discounts on and off.
            // Occupied slots exchange duties; they do not shut the till.
            var single=seed.Snapshot();
            single.floor=single.staff=1;
            single.stock[1]=single.made[1]=1;
            single.opening=180;
            single.materials=5;
            single.cash=175;
            s=Load(single.Copy());
            Need(s.PostMenu(2) && s.SetTag(Bread.Cheese,120),"No limited cheese board");
            yield return null;
            TapWing(0);
            yield return null;
            ShopClick("Schedule");
            Need(s.Cashier==0 && s.CompareRegister().Pieces==0 &&
                Says("끌어서 비교 · 자동 할인 · 예상 매출 -2 · 판매 이익 -2골드"),"A discount was counted as a new buyer");
            yield return "ui-trade-lone-cheese";
            PointerEventData OverJob(Button start,Duty job)
            {
                var point=BoundsOf(start).center;
                var evt=new PointerEventData(EventSystem.current) { pointerId=6,position=point,pressPosition=point,eligibleForClick=true };
                ExecuteEvents.Execute(start.gameObject,evt,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(start.gameObject,evt,ExecuteEvents.beginDragHandler);
                evt.position=BoundsOf(KeyNamed("Slot "+job)).center;
                ExecuteEvents.Execute(start.gameObject,evt,ExecuteEvents.dragHandler);
                TickBakery(.05f);
                return evt;
            }
            void DropJob(Button start,PointerEventData evt)
            {
                ExecuteEvents.Execute(start.gameObject,evt,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(start.gameObject,evt,ExecuteEvents.endDragHandler);
            }
            var who=KeyNamed("Assign 0");
            var over=OverJob(who,Duty.Baking);
            Need(Says("계산을 쉬면 · 예상 매출 +2 · 판매 이익 +2골드") && s.Cashier==0 &&
                s.Sales==0 && s.Stock(Bread.Cheese)==1,"Hover consumed the only loaf");
            yield return "ui-trade-open-till";
            DropJob(who,over);
            Need(s.Cashier<0 && s.Baker==0 && Says("끌어서 비교 · 계산을 맡기면 · 예상 매출 -2 · 판매 이익 -2골드"),
                "Till comparison kept the old role");
            yield return "ui-trade-keep-price";
            RoundTrip();
            single.floor=single.staff=2;
            s=Load(single.Copy());
            Need(s.PostMenu(2) && s.SetTag(Bread.Cheese,120),"No partner");
            yield return null;
            TapWing(0);
            yield return null;
            ShopClick("Schedule");
            yield return null;
            who=KeyNamed("Assign 0");
            over=OverJob(who,Duty.Serving);
            Need(s.Cashier==0 && Says("후추가 계산을 이어받아요. 자동 할인은 그대로예요."),"A swap emptied the till");
            yield return "ui-trade-share-till";
            DropJob(who,over);
            Need(s.Cashier==1 && s.Runner==0 && s.Sales==0,"Wrong colleague");
            RoundTrip();

            single.floor=single.staff=1;
            single.made[1]=single.stock[1]=single.materials=0;
            single.cash=single.opening;
            s=Load(single.Copy());
            owner.Automate(true);
            Need(s.PostMenu(2) && s.SetTag(Bread.Cheese,120),"No automatic order");
            yield return null;
            TapWing(0);
            yield return null;
            ShopClick("Schedule");
            var impact=s.CompareRegister();
            Need(impact.Pieces>0 && impact.Margin>0 &&
                Says($"끌어서 비교 · 자동 할인 · 예상 매출 +{impact.Receipts} · 판매 이익 +{impact.Margin}골드"),
                "Did not include auto production");
            yield return "ui-trade-auto-till";
            s=Load(single.Copy());
            Need(!s.Automatic && s.PostMenu(2) && s.SetTag(Bread.Cheese,120),"Wrong unattended order");
            yield return null;
            TapWing(0);
            yield return null;
            ShopClick("Schedule");
            Need(s.ClerkMatches>0 && Says("끌어서 비교 · 지금은 할인해도 판매 이익이 같아요."),"Unfunded sale");
            yield return "ui-trade-no-bread";

            // An individual role card is paused. Closing a comparison and
            // opening it twice must not spend time, take a tip or reassign anyone.
            single.stock[1]=single.made[1]=1;
            single.materials=5;
            single.cash=175;
            s=Load(single.Copy());
            Need(s.PostMenu(2) && s.SetTag(Bread.Cheese,120),"No last loaf on the card");
            yield return null;
            TapWing(0);
            yield return null;
            ShopClick("Worker 0");
            Need(Says("자동 할인 비교") && s.Cashier==0,"No individual register comparison");
            yield return "ui-trade-till-card";
            ShopClick("Compare till");
            foreach (var v in Live(12)) yield return v;
            Need(Says("예상 판매 1개 · 매출 12") && Says("예상 판매 1개 · 매출 10") &&
                Says("지금 · 자동 할인") && Says("판매 이익 +7골드") && Says("판매 이익 +5골드") && Says("쿠키 쉬게 하기") &&
                Says("쉬면 판매 이익 +2골드 · 추가 급여 없음") && s.VisitTime==single.visitTime &&
                s.Cashier==0,"Wrong before/after the price match");
            yield return "ui-trade-displace";
            ShopClick("Keep till");
            Need(s.Cashier==0 && s.Cash==175 && s.Stock(Bread.Cheese)==1,"Kept choice reassigned the clerk");
            yield return null;
            ShopClick("Compare till");
            yield return null;
            ShopClick("Change till");
            Need(s.Cashier<0 && s.Role(0)==Duty.Rest && s.ClerkSales==0 && s.Sales==0,"No explicit rest");
            yield return "ui-trade-rest-till";
            RoundTrip();
            ShopClick("Compare till");
            Need(Says("지금 · 가격표대로") && Says("쿠키에게 계산 맡기기") &&
                Says("맡기면 판매 이익 -2골드 · 급여도 나가요"),"No return option");
            yield return "ui-trade-return-till";
            ShopClick("Change till");
            Need(s.Cashier==0 && s.Cash==175 && s.VisitTime==single.visitTime,
                "Returning to the register altered an order");
            RoundTrip();
            single.stock[1]=single.made[1]=single.materials=0;
            single.cash=single.opening;
            s=Load(single.Copy());
            owner.Automate(true);
            Need(s.PostMenu(2) && s.SetTag(Bread.Cheese,120) && s.SetGoal(Bread.Cheese,2),
                "No automatic register card");
            yield return null;
            TapWing(0);
            yield return null;
            ShopClick("Worker 0");
            yield return null;
            ShopClick("Compare till");
            Need(Says("예상 판매 3개 · 매출 36") && Says("예상 판매 7개 · 매출 74") &&
                Says("판매 이익 +21골드") && Says("판매 이익 +39골드") && s.Sales==0 && s.Cash==180,
                "No comparison with refills or quoted sales were paid");
            Need(Says("계산 이익 +18골드 · 추가 급여 최대 12골드"),"Wages counted beyond the last guest");
            yield return "ui-trade-refill-till";
            ShopClick("Close page");
            Need(s.Cashier==0 && hud.ActivePage=="Duties" && s.Cash==180,"Close lost the register");

            if (uiReview) foreach (var v in InspectMenuPricing(seed,Load)) yield return v;
            audible=before;
            Debug.Log($"Bakery trading {Screen.width} screens={DecisionViews} assist=1 clerk=1 handoffMs=320 focusMs=600 zoom=0.8..1.6");
        }
    }
}
#endif
