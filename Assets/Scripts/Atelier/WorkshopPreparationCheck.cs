#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        int prepInk;

        // Either entry to the quantity sheet is a preview. A short
        // touch stays a tap, even if the click arrives on a later frame.
        IEnumerable<string> InspectTrayKey(BakeryBusiness shop)
        {
            var key=hud.Safe.Find("Storefront/Recipes").GetComponent<PantryButton>();
            int gold=shop.Cash, count=shop.Portions;
            Need(!hud.Safe.Find("Storefront/Batch") && key && key.Measure!=null,"Extra tray touch target");
            // Start on a settled frame so the readback compares the same
            // painted surface. Each press slides off without placing an order.
            for (int i=0;i<6;i++) yield return null;
            foreach (var mark in ProbeTaps("Recipes")) yield return mark;
            var point=BoundsOf(key).center;
            var tap=new PointerEventData(EventSystem.current){pointerId=4,position=point,eligibleForClick=true};
            key.OnPointerDown(tap);
            key.OnPointerExit(tap);
            key.Release(tap,PantryButton.HoldSeconds);
            key.OnPointerClick(tap);
            Need(!hud.Blocked,"Slide opened the wrong sheet");

            Click(key,hold:PantryButton.HoldSeconds-.001f);
            TickBakery(0);
            yield return null;
            Need(hud.ActivePage=="Prepare" && hud.Safe.GetComponentsInChildren<Button>()
                .Single(b=>b.name=="Batch").GetComponentsInChildren<Text>()
                .Select(t=>t.text).SequenceEqual(new[]{"치즈빵","수량"}),"Tap lost the quantity shortcut");
            CheckOrderInk();
            // tray-recipes
            for (int i=0;i<3;i++) yield return null;
            foreach (var mark in ProbeTaps("Batch")) yield return mark;
            foreach (var mark in ProbeTaps("Recipe Croissant")) yield return mark;
            ShopClick("Batch");
            // Compare the first frame of a smaller sheet with its settled
            // frame. A stale cut from the book would expose the bright room.
            yield return LiveMenu;
            for (int i=0;i<2;i++) yield return null;
            yield return CachedMenu;
            Need(hud.ActivePage=="Portions" && Says("구울 수량과 재료비"),"Missing tap route");
            CheckOrderInk();
            // tray-amount
            foreach (var mark in ProbeTaps("Quantity 1")) yield return mark;
            ShopClick("Close page");
            yield return null;
            Need(hud.ActivePage=="Prepare" && shop.Cash==gold && shop.Portions==count &&
                shop.Materials==0 && owner.Pending==0 && !owner.ManualRoute,
                "Inspecting the tray lost the recipe book or started a pickup");
            CheckOrderInk();
            // tray-back
            ShopClick("Close page");
            yield return null;
            Need(!hud.Blocked,"Did not return to the counter");
            tap.eligibleForClick=true;
            key.OnPointerDown(tap);
            float start=Time.unscaledTime;
            while (Time.unscaledTime-start<PantryButton.HoldSeconds+.04f) yield return null;
            TickBakery(0);
            Need(Says("손을 떼면 수량을 정할 수 있어요") && !hud.Blocked,"No feedback before releasing the tray");
            CheckOrderInk();
            // tray-long
            key.OnPointerUp(tap);
            key.OnPointerClick(tap);
            TickBakery(0);
            yield return null;
            Need(hud.ActivePage=="Portions" && Says("구울 수량과 재료비"),"Hold did not reach the same sheet");
            CheckOrderInk();
            ShopClick("Close page");
            yield return null;
            Need(shop.Cash==gold && shop.Portions==count && !owner.ManualRoute &&
                shop.Materials==0 && owner.Pending==0 && !hud.Blocked,"Preview committed the order");

            // Invalidate the press even when only the quantity changes.
            tap.eligibleForClick=true;
            key.OnPointerDown(tap);
            Need(shop.SetPortions(1),"Could not change the tray");
            TickBakery(0);
            key.Release(tap,PantryButton.HoldSeconds);
            key.OnPointerClick(tap);
            Need(!hud.Blocked && !tap.eligibleForClick && shop.Cash==gold && shop.Portions==1,
                "Holding through a change opened a different order");
        }

        IEnumerable<string> InspectHeldTray(BakeryBusiness shop)
        {
            ShopClick("Shop door");
            TickBakery(.05f);
            yield return null;
            Need(shop.Automatic && owner.Current==WorkPlace.Board,"No automatic trip to interrupt");
            HoldTray();
            yield return null;
            Need(Says("수량을 고르면 다음 자동 보충이 기다려요."),"No notice of hand priority");
            CheckOrderInk();
            // tray-choose
            ShopClick("Quantity 1");
            for (int i=0;i<15;i++) TickBakery(.05f);
            yield return null;
            Need(owner.HoldingBowl && GateSays("재료 담기") && shop.Automatic && shop.Materials==0 &&
                shop.Portions==1 && shop.Goal(Bread.Cheese)==3,"No way to collect the selected amount");
            CheckOrderInk();
            // tray-held
            HoldTray();
            yield return null;
            Need(Says("자동 보충 계속") && shop.Materials==0,"Missing return to automatic pickup");
            CheckOrderInk();
            // tray-resume
            ShopClick("Resume refill");
            TickBakery(.05f);
            yield return null;
            Need(!owner.HoldingBowl && owner.Current==WorkPlace.Board && shop.Automatic && shop.Materials==0 &&
                shop.Refill().Count==3,"Releasing the empty tray lost the target");
            CheckOrderInk();
            // tray-again
            HoldTray();
            yield return null;
            ShopClick("Quantity 2");
            yield return null;
            Need(owner.HeldPickup.Count==2 && owner.HeldPickup.Cost==10 && !owner.ManualRoute &&
                shop.Cash==40 && shop.Automatic && GateSays("재료 담기"),"Selected quantity ignored");
            RepriceDuringPress(()=>Need(shop.SetPortions(1),"Cannot change hand size"));
            Need(shop.Materials==0 && GateSays("재료 담기") && owner.Pending==0,"Picked the revised amount");
            ShopClick("Shop door");
            yield return null;
            ShopClick("Shop door");
            yield return null;
            Need(!hud.Blocked && !Says("직접 준비 · 재료 담기를 눌러요") && shop.Automatic &&
                owner.ManualRoute && owner.Pending==2 &&
                !owner.HoldingBowl && shop.Materials==0,"Lost or duplicated held pickup");
            CheckOrderInk();
            // tray-pick
            for (int i=0;i<200 && (owner.Pending>0 || owner.IsWorking);i++) TickBakery(.05f);
            yield return null;
            Need(shop.InBowl==2 && shop.Portions==1 && shop.Materials==0 && GateSays("반죽하기",-5),
                "Replaced the manual bill");
            CheckOrderInk();
            // tray-bill
            ShopClick("Shop door");
            for(int i=0;i<200 && shop.Step==BakeStep.Empty;i++) TickBakery(.05f);
            yield return null;
            Need(shop.Count==1 && shop.Cash==35 && shop.Materials==5 && shop.Automatic &&
                shop.Goal(Bread.Cheese)==3,"Changed policy or charged multiple times");
            CheckOrderInk();
            // tray-debit
        }

        // Follow one real till receipt into the next refill. The automatic
        // quantities must never leak into the player's editable order.
        IEnumerable<string> InspectWorkingTray(BakeryBusiness shop)
        {
            void Until(System.Func<bool> ready)
            {
                for (int i=0;i<650 && !ready();i++) TickBakery(.05f);
                Need(ready(),"Refill stalled at "+shop.Step+" / "+owner.Current);
            }

            bool Words(string key,string value) => hud.Safe.Find("Storefront/"+key)
                .GetComponentsInChildren<Text>().Any(t=>t.text.Replace("\n"," ").Replace(" · "," ")==value);

            void CheckTray(string task)
            {
                Need(Words("Task",task) && Words("Recipes","직접 3개") && Words("Recipes","치즈빵") &&
                    Words("Bin Flour","0/1") && Words("Bin Milk","0/1"),
                    "Paid work replaced the hand tray at "+task);
                CheckOrderInk();
            }

            ShopClick("Shop door");
            Until(()=>shop.Served==1 && owner.Current==WorkPlace.Board);
            yield return null;
            CheckTray("크루아상 자동 2개");
            Need(shop.Cash==35 && Words("Balance","35"),"Refill showed a partial sale");
            // tray-plan
            Need(GateSays("자동 설정"),"Automatic stop under the sale");
            ShopClick("Shop door");
            yield return null;
            Need(hud.ActivePage=="Policy" && Says("자동 끄기") && owner.Current==WorkPlace.Board &&
                shop.Automatic && shop.Materials==15,"A late tap switched off the shop");
            CheckOrderInk();
            // tray-policy
            ShopClick("Close page");
            yield return null;
            Need(!hud.Blocked && shop.Automatic && owner.Current==WorkPlace.Board,"Closed policy lost refill");
            Until(()=>shop.Step==BakeStep.Kneading);
            yield return null;
            CheckTray("크루아상 2개 반죽 중");
            // tray-mixing
            Until(()=>shop.Step==BakeStep.Dough && owner.Current==WorkPlace.Oven);
            yield return null;
            CheckTray("크루아상 2개 넣기");
            // tray-hearth
            HoldTray();
            yield return null;
            Need(Says("직접 구울 수량과 재료비") && Says("15골드") &&
                Says("빈자리가 2칸이라 2개까지 구워요."),"Opened the oven quantity instead of the hand tray");
            CheckOrderInk();
            // tray-size
            ShopClick("Close page");
            yield return null;
            // Holding a key while the oven frees the bowl must not
            // unexpectedly start a manual trip. A new press still wins.
            var bin=hud.Safe.Find("Storefront/Bin Flour");
            var tap=new PointerEventData(EventSystem.current)
                {pointerId=4,position=BoundsOf(bin).center,eligibleForClick=true};
            ExecuteEvents.Execute(bin.gameObject,tap,ExecuteEvents.pointerDownHandler);
            Need(bin.GetComponent<PaperSurface>().Pressed,"No feedback on flour");
            Until(()=>shop.Step==BakeStep.InOven);
            ExecuteEvents.Execute(bin.gameObject,tap,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(bin.gameObject,tap,ExecuteEvents.pointerClickHandler);
            yield return null;
            Need(!tap.eligibleForClick && !owner.ManualRoute && owner.Pending==0 && shop.InBowl==0 &&
                shop.Batch.Id==Bread.Croissant && shop.Count==2 && shop.Pinned.Id==Bread.Cheese &&
                shop.Portions==3 && shop.Automatic && Words("Baking","크루아상 2개") &&
                hud.Safe.Find("Storefront/Baking")
                    .GetComponentsInChildren<Image>().Any(x=>x.sprite==art.RecipePicture(Bread.Croissant)),
                "Wrong bake or old scoop released after payment");
            CheckOrderInk();
            // tray-timer
            int paid=shop.Materials;
            ShopClick("Bin Flour");
            yield return null;
            Need(owner.ManualRoute && owner.Current==WorkPlace.Flour && shop.Automatic &&
                shop.Materials==paid && Words("Bin Flour","1/1"),"Fresh scoop lost priority or billed again");
            CheckOrderInk();
            // tray-scoop
        }

        // This runs alongside the gallery without adding frame names.
        // Press the amount itself and vary the quote while a finger is down.
        IEnumerable<string> InspectSizedTray(BakeryBusiness s)
        {
            void Until(System.Func<bool> done)
            {
                for (int i=0;i<400 && !done();i++) TickBakery(.05f);
                Need(done(),"Hand tray stuck at "+s.Step+" / "+owner.Current);
            }

            Need(s.VisitDay(1798383600),"Missing first-visit album");
            HoldTray();
            yield return null;
            var one=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name=="Quantity 1");
            var cost=one.GetComponentsInChildren<Text>().Single(t=>t.text=="5골드");
            Click(one,BoundsOf(cost).center);
            TickBakery(0);
            yield return null;
            Need(s.Portions==1 && !s.Automatic && owner.HoldingBowl && GateSays("재료 담기"),
                "Choosing a size started automation");
            ShopClick("Shop door");
            ShopClick("Shop door");
            Need(owner.Pending==2 && !hud.Blocked && s.Materials==0,"Repeated pickup");
            Until(()=>owner.Pending==0 && !owner.IsWorking);
            Need(s.InBowl==2 && s.Cash==40 && GateSays("반죽하기",-5),"Missing first bill");
            RepriceDuringPress(()=>Need(s.SetPortions(2),"Cannot resize tray"));
            Need(owner.Pending==0 && GateSays("반죽하기",-10),"Released a changed tray");
            Need(s.SetPortions(1),"Cannot reset tray");
            TickBakery(0);
            ShopClick("Shop door");
            ShopClick("Shop door");
            Need(!hud.Blocked && owner.Pending==1,"Repeated knead");
            Until(()=>s.Step==BakeStep.Dough);
            Need(s.Cash==35 && s.Materials==5 && s.Count==1 && s.Goal(Bread.Cheese)==3 && !s.Automatic,
                "Incorrect debit or automatic target");
            ShopClick("Shop door");
            Until(()=>s.Step==BakeStep.Ready);
            ShopClick("Shop door");
            Until(()=>s.Step==BakeStep.OnTray);
            ShopClick("Shop door");
            Until(()=>s.Served==1 || s.CanServe);
            if (s.CanServe) ShopClick("Shop door");
            Until(()=>s.Served==1);
            Need(s.Wanted==Bread.None && s.LastSale==Bread.Cheese && s.LastPrice==10,
                "The receipt changed while the customer was leaving");
            // A shelf trip can still be finishing. Do not interrupt it.
            for (int i=0;i<15;i++) TickBakery(.05f);
            Need(owner.BatchOffer.Id==Bread.Croissant && GateSays("재료 담기"),
                "Missing next pickup during "+s.Customer+" / "+owner.Pending+" / "+owner.BatchOffer.Id);
            yield return null;
            var slip=hud.Safe.Find("Storefront/Order").GetComponent<PaperSurface>();
            // The first guest keeps the coat they wore at the back of the
            // line. A longer walkthrough can start this check on any coat.
            int coat=Enumerable.Range(0,3).Single(i=>bakery.Visitor==bakery.Shopper(i));
            string name=new[]{"삼색이","우유","초코"}[coat];
            Need(s.AlbumSize==1 && s.Recognise((Familiar)coat) && slip.Hint=="+10골드 · "+name+"의 첫 방문" &&
                (Says("새 손님 · "+name) || Says("새 손님")) &&
                !Says(name+" · 수첩에 첫 인사를 적었어요"),"First visit for "+name+" on "+slip.Hint);
            foreach (var v in HoldOrder(slip.Hint)) yield return v;
            Need(s.Customer==BuyerStep.Leaving && owner.Pending==0 && s.Materials==5,
                "Reading a receipt picked the next guest's bread");
            // The offer belongs to the same person on both sides of the doorway.
            var forecast=owner.BatchOffer;
            Until(()=>s.Wanted!=Bread.None);
            Need(forecast.Matches(owner.BatchOffer) && !Says("새 손님 · "+name) &&
                !Says("새 손님"),"Receipt leaked to the next order");
            Need(s.Cash==45 && s.Sales==10 && s.Served==1 && !s.Automatic &&
                GateSays("재료 담기") && owner.BatchOffer.Id==Bread.Croissant,"Missing second order");
            yield return null;
            HoldTray();
            yield return null;
            Need(Says("추천 1개 · 판매가 18골드 · 예상 구매 1명"),"Missing live demand");
            ShopClick("Close page");
            yield return null;
            Need(s.Pinned.Id==Bread.Cheese && owner.Pending==0 && s.Cash==45,"Preview committed a recipe");
            ShopClick("Shop door");
            Need(owner.Pending==3 && s.Pinned.Id==Bread.Croissant && s.Portions==1 && s.Materials==5,
                "Picked a different recipe or spent money before kneading");
        }

        // Settle an assisted first sale, then press the new pickup just
        // before the old receipt disappears. Read the actual Unity controls.
        IEnumerable<string> InspectNextPickup(BakeryBusiness s)
        {
            Need(s.VisitDay(1798383600) && s.CanServe && s.Mission.Kind==MissionKind.Sell,
                "Missing first visit for receipt check");
            ShopClick("Shop door");
            Need(hud.Safe.Find("Storefront/Balance").GetComponentsInChildren<Text>().Any(t=>t.text=="45"),
                "A new material quote still shows the wallet before the sale");
            Need(s.Completed==1 && s.LastSale==Bread.Cheese && s.Sales==10 && s.Cash==45 &&
                s.Mission.Ready && Says($"목표 달성 · {s.Mission.Reward}골드 받기"),
                "First visit hid the simultaneous goal");
            ShopClick("Shop door");
            Need(owner.Pending==0 && !hud.Blocked && !s.Automatic && s.Materials==5,
                "Repeated payment picked up a second tray");
            for(int i=0;i<40;i++) TickBakery(.05f);
            yield return null;
            Need(GateSays("재료 담기") && s.Customer==BuyerStep.Leaving &&
                owner.BatchOffer.Suggested && owner.BatchOffer.Id==Bread.Croissant,
                "The next tray wasn't visible before the guest changed");
            RepriceDuringPress(()=>Need(s.SetTag(Bread.Croissant,90),"No alternate tray price"));
            Need(owner.Pending==0 && s.SetTag(Bread.Croissant,100),"Changed quote collected ingredients");
            TickBakery(0);
            var key=hud.Safe.Find("Storefront/Shop door");
            var touch=new PointerEventData(EventSystem.current)
                {pointerId=4,position=BoundsOf(key).center,eligibleForClick=true};
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerDownHandler);
            for(int i=0;i<4;i++) TickBakery(.05f);
            Need(s.Customer==BuyerStep.Entering && key.GetComponent<PaperSurface>().Pressed,
                "The outgoing receipt swallowed a press for the next guest");
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(key.gameObject,touch,ExecuteEvents.pointerClickHandler);
            TickBakery(0);
            Need(owner.Pending==3 && !hud.Blocked && s.Pinned.Id==Bread.Croissant && s.Portions==1 &&
                s.Cash==45 && s.Materials==5 && s.Served==1 && s.AlbumSize==1 && !s.Automatic,
                "The same tray was lost, duplicated or paid too soon");
        }

        // Try a new sign from a completed expansion. Confirming is the
        // only gesture allowed to alter the price, board or automatic goal.
        IEnumerable<string> InspectMenuPricing(BakeryBusiness seed,System.Func<ShopBook,BakeryBusiness> load)
        {
            const Bread cake=Bread.Cake;
            var start=seed.Snapshot();
            start.day=12;
            start.floor=2;
            start.opening=start.cash=23456;
            start.equipment=7;
            start.unlocked=120;
            start.automatic=true;
            var s=load(start);
            yield return null;
            Need(s.SetTag(cake,160) && s.SetGoal(cake,0),"Missing premium cake");
            TickBakery(0);
            ShopClick("Ledger");yield return null;
            ShopClick("Growth");yield return null;
            ShopClick("Grow Floor");yield return null;
            ShopClick("Recipe Cake");yield return null;
            Need(Says("딸기 케이크 예산 초과 · 192골드 수요 0명") && Says("144골드 보기"),"Missing price comparison");
            yield return "ui-shift-menu-high";
            ShopClick("Try menu price");yield return null;
            Need(Says("192→144골드 · 수요 4명 · 목표 0개") && Says("되돌리기"),"Missing empty target");
            yield return "ui-shift-menu-trial";
            ShopClick("Try menu price");yield return null;
            Need(Says("192 · 목표 0개") && s.Price(cake)==192,"Undo lost the posted price");
            yield return "ui-shift-menu-reset";
            ShopClick("Post menu");yield return null;
            ShopClick("Recipe Cake");yield return null;
            Need(Says("192골드에 살 손님 0명 · 구우면 26골드가 들어요") &&
                Says("보충 적용") && s.Cash==23456 && s.Goal(cake)==0,
                "Zero demand hid the cost of unsold stock");
            ShopClick("Recipe Cake");yield return null;
            ShopClick("Try menu price");yield return null;
            Need(Says("가격 적용") && Says("144 · 목표 0개") && Says("192골드로") &&
                Says("첫 재료비") && Says("최대 판매") && Says("0명") && Says("4명") &&
                Says("0골드") && Says("472골드") && s.Price(cake)==192,"Must compare without posting");
            yield return "ui-shift-menu-manual";
            ShopClick("Recipe Cake");yield return null;
            Need(Says("함께 적용") && Says("192→144골드 · 팔릴 때마다 1개씩 다시 구워요") &&
                Says("4명") && Says("472골드") && Says("26골드") && Says("144 · 목표 1개") &&
                s.Cash==23456 && s.Goal(cake)==0,"No sales estimate for the new price");
            yield return "ui-shift-menu-together";
            ShopClick("Close page");yield return null;
            Need(Says("144 · 목표 0개"),"Lost the pending price or kept the discarded target");
            yield return "ui-shift-menu-back";
            ShopClick("Close page");yield return null;
            Need(s.Price(cake)==192 && s.Goal(cake)==0 && s.MenuSelection==0,"A preview reached the ledger");
            ShopClick("Grow Floor");yield return null;
            ShopClick("Recipe Cake");yield return null;
            Need(Says("192 · 목표 0개") && !Says("되돌리기"),"Discarded draft was revived");
            yield return "ui-shift-menu-reopened";
            ShopClick("Try menu price");yield return null;
            ShopClick("Post menu");yield return null;
            ShopClick("Recipe Cake");yield return null;
            ShopClick("Post goals");yield return null;
            Need(s.Price(cake)==144 && s.Goal(cake)==1 && s.MenuSelection==(1<<(int)cake) &&
                s.Cash==23456 && Says("딸기 케이크 144골드 · 목표 1개"),"Wrong menu receipt");
            yield return "ui-shift-menu-applied";
            RoundTrip();

            foreach (bool full in new[]{false,true})
            {
                var state=seed.Snapshot();
                state.day=full ? 1 : 12;
                state.floor=2;
                state.equipment=7;
                state.unlocked=120;
                state.automatic=true;
                state.cash=full ? 120 : 0;
                state.stock[1]=state.made[1]=full ? BakeryBusiness.LargeCase : 0;
                state.materials=state.stock[1]*5;
                state.opening=state.cash+state.materials;
                s=load(state);
                yield return null;
                Need(s.SetGoal(cake,1),"No refill for accepted cake prices");
                TickBakery(0);
                ShopClick("Calendar");yield return null;
                ShopClick("Edit menu");yield return null;
                ShopClick("Recipe Cake");yield return null;
                Need(Says(full ? "딸기 케이크 수요 7명 · 진열 공간 필요" : "딸기 케이크 수요 9명 · 재료비 26골드 부족"),
                    "A profit estimate hid a blocked first batch");
                yield return full ? "ui-shift-menu-room" : "ui-shift-menu-cash";
                ShopClick("Compare bread");yield return null;
                Need(Says("되돌리기") && Says(full ? "치즈빵 메뉴 · 진열 10개 · 수요 7명" :
                    "치즈빵 메뉴 · 무료 반죽 1개 시작") && s.MenuSelection==0 && owner.Pending==0 &&
                    s.OnDisplay==state.stock[1] && s.Cash==state.cash,"Preview started a different loaf");
                ShopClick("Compare bread");yield return null;
                Need(Says(full ? "진열 10개" : "무료 반죽") && s.MenuSelection==0 && owner.Pending==0,
                    "Undo lost the cake");
                ShopClick("Compare bread");yield return null;
                ShopClick("Post menu");yield return null;
                Need(s.MenuSelection==1<<(int)Bread.Cheese && (owner.Pending>0)==!full &&
                    s.Goal(cake)==1 && s.OnDisplay==state.stock[1] && s.Materials==state.materials &&
                    s.Cash==state.cash && s.Served==0,"Menu applied stock or ingredients twice");
            }

            // Opening the one-row supply sheet and confirming a zero
            // target share a rectangle. Test the second down event, not
            // just the action callback, and keep taps on the loaf live.
            s=load(seed.Snapshot());
            yield return null;
            owner.Automate(true);
            Need(s.SetGoal(Bread.Croissant,0),"No manual croissant");
            TickBakery(0);
            ShopClick("Calendar");yield return null;
            ShopClick("Edit menu");yield return null;
            ShopClick("Recipe Croissant");yield return null;
            Button Find(string name) => hud.Safe.GetComponentsInChildren<Button>().Single(b=>b.name==name);
            var center=BoundsOf(Find("Post menu")).center;
            Click(Find("Post menu"),center);yield return null;
            Need(Says("목표 유지") && BoundsOf(Find("Post goals")).Contains(center),"Expected a shared header key");
            Click(Find("Post goals"),center,.14);yield return null;
            Need(hud.ActivePage=="Supply" && Says("보충할 빵을 확인해요") && s.MenuSelection==0,
                "Review committed a zero refill on the second tap");
            Click(Find("Post goals"),center,.21);yield return null;
            Need(hud.ActivePage=="Supply" && s.MenuSelection==0,"Third tap posted the board");
            Click(Find("Recipe Croissant"),elapsedSeconds:.08);yield return null;
            Need(Says("보충 적용") && s.Goal(Bread.Croissant)==0,"Ignored a deliberate refill");
            ShopClick("Post goals");yield return null;
            Need(s.MenuSelection==1<<(int)Bread.Croissant && s.Goal(Bread.Croissant)==1,
                "Failed to post the deliberate refill");
            RoundTrip();
        }

        // Run these on the real counter. Every named step is part of
        // both the reference gallery and the iOS simulator comparison.
        IEnumerable<string> InspectBudgetChoice(BakeryBusiness seed,System.Func<ShopBook,BakeryBusiness> Load)
        {
            BakeryBusiness After(int start,int tag)
            {
                var b=seed.Snapshot();
                b.stock[1]=b.made[1]=1;
                b.opening=start;b.cash=start-5;b.materials=5;
                b.visitTime=BakeryBusiness.Arrival+100;
                var now=Load(b);
                Need(now.VisitDay(1798383600) && now.SetTag(Bread.Croissant,tag),"Missing order price");
                TickBakery(0);
                ShopClick("Shop door");
                Need(now.Completed==1 && now.LastSale==Bread.Cheese && now.LastPrice==10,"Sale failed");
                if (start<40) Need(now.Improve(FitOut.Tables),"Cannot install tables");
                for (int i=0;i<16;i++) TickBakery(.05f);
                return now;
            }
            var s=After(40,160);
            yield return null;
            Need(GateSays("가격 비교"),"No price action");
            RepriceDuringPress(()=>Need(s.SetTag(Bread.Croissant,120),"No matching tag"));
            Need(GateSays("재료 담기") && owner.Pending==0,"Repriced under a finger");
            Need(s.SetTag(Bread.Croissant,160),"No premium tag");
            TickBakery(0);
            ShopClick("Shop door");yield return null;
            yield return "ui-shift-high-check";
            ShopClick("Try order");yield return null;
            yield return "ui-shift-high-match";
            Need(Says("이 손님 예산 22골드 · 구매 가능") && s.Price(Bread.Croissant)==29,
                "Queue and current budget confused");
            ShopClick("Undo price");yield return null;
            Need(!hud.Blocked && s.Price(Bread.Croissant)==29 && s.Materials==5,"Wrong cancel price");
            yield return "ui-shift-high-cancel";
            ShopClick("Shop door");yield return null;
            ShopClick("Try order");yield return null;
            ShopClick("Apply price");yield return null;
            Need(!hud.Blocked && s.Price(Bread.Croissant)==22 && s.Materials==5 && s.Cash==45 &&
                owner.BatchOffer.Suggested && GateSays("재료 담기"),"Missing pickup");
            yield return "ui-shift-high-done";
            ShopClick("Shop door");yield return null;
            Need(owner.Pending==3 && s.Pinned.Id==Bread.Croissant && s.Cash==45,"Different pickup price");
            yield return "ui-shift-high-go";
            s=After(31,100);yield return null;
            Need(GateSays("다른 빵 보기"),"No alternative");
            RepriceDuringPress(()=>Need(s.SetTag(Bread.Cheese,90),"No alternative tag"));
            Need(GateSays("다른 빵 보기") && owner.Pending==0,"Changed the quoted substitute");
            Need(s.SetTag(Bread.Cheese,100),"No standard tag");
            TickBakery(0);
            ShopClick("Shop door");yield return null;
            Need(Says("반죽 후 잔액 1골드 · 빵 한 개 이익 5골드") && s.Cash==6,"Hidden cost");
            yield return "ui-shift-low-check";
            ShopClick("Close page");yield return null;
            Need(!hud.Blocked && s.Materials==5 && owner.Pending==0,"Wrong cancel");
            HoldTray();yield return null;
            Need(Says("1개를 구우려면 1골드가 더 필요해요.") &&
                !hud.Safe.GetComponentsInChildren<Button>().Single(b=>b.name=="Quantity 1").interactable,
                "Unaffordable button");
            yield return "ui-shift-low-disabled";
            ShopClick("Affordable loaf");yield return null;
            Need(s.Cash==6 && owner.Pending==0 && hud.ActivePage=="Alternative","Spent during comparison");
            yield return "ui-shift-low-from-batch";
            ShopClick("Close page");yield return null;
            Need(hud.ActivePage=="Portions","Lost the batch page");
            ShopClick("Close page");yield return null;
            Need(!hud.Blocked,"A held tray returned to an old recipe book");
            ShopClick("Recipes");yield return null;
            ShopClick("Batch");yield return null;
            ShopClick("Affordable loaf");yield return null;
            ShopClick("Close page");yield return null;
            Need(hud.ActivePage=="Portions","Lost the tray after checking another recipe");
            ShopClick("Close page");yield return null;
            Need(hud.ActivePage=="Prepare" && s.Cash==6 && s.Materials==5 && owner.Pending==0,
                "The alternative changed the book or spent the order");
            ShopClick("Close page");yield return null;
            ShopClick("Shop door");yield return null;
            ShopClick("Gather other");yield return null;
            Need(owner.Pending==2 && !s.Automatic && s.Portions==1 && s.Pinned.Id==Bread.Cheese &&
                s.Cash==6 && s.Served==1,"Other didn't start");
            yield return "ui-shift-low-go";
            void Until(System.Func<bool> done)
            {
                for (int i=0;i<530 && !done();i++)TickBakery(.05f);
                Need(done(),"Incomplete alternative "+s.Step+" "+s.Customer+" "+owner.Pending);
            }
            Until(()=>s.InBowl==2 && owner.Pending==0 && !owner.IsWorking);
            yield return null;
            yield return "ui-shift-low-bill";
            ShopClick("Shop door");
            Until(()=>s.Step==BakeStep.Dough);
            Need(s.Cash==1 && s.Materials==10,"Paid twice");
            ShopClick("Shop door");Until(()=>s.Step==BakeStep.Ready);
            ShopClick("Shop door");Until(()=>s.Step==BakeStep.OnTray);
            ShopClick("Shop door");Until(()=>s.OnDisplay==1 && owner.CanChangeOrder);
            for (int i=0;i<15;i++) TickBakery(.05f);
            yield return null;
            yield return "ui-shift-low-ready";
            ShopClick("Order");RevealOrder();yield return null;
            CheckSaleOption("Offer","치즈빵 10골드","대신 팔기");
            Need(Says("손님 · 품절"),"Missing reason to substitute");
            yield return "ui-shift-low-confirm";
            ShopClick("Offer");yield return null;
            Need(s.Cash==11 && s.Served==2 && s.LastPrice==10 && s.Materials==10,"Sale failed");
            yield return "ui-shift-low-done";
            s=After(31,100);yield return null;
            ShopClick("Shop door");yield return null;
            ShopClick("Bake once");yield return null;
            Need(owner.Pending==3 && !s.Automatic && s.Cash==6 && owner.Commission==Bread.Cheese,"Not delegated");
            yield return "ui-shift-once-go";
            HoldTray();yield return null;
            Need(Says("재료비 5골드 · 반죽할 때 결제") && Says("이어받기"),"Missing cost before payment");
            yield return "ui-shift-once-before";
            ShopClick("Keep baking");yield return null;
            hud.Order(WorkPlace.Oven);
            Need(owner.Pending==3 && owner.Commission==Bread.Cheese,"An early oven tap cancelled the route");
            Until(()=>s.Step==BakeStep.Kneading);yield return null;
            Need(GateSays("이어받기") && s.Cash==1 && s.Materials==10,"Takeover missing");
            yield return "ui-shift-once-bill";
            Until(()=>s.Step==BakeStep.InOven);
            for (int i=0;i<35;i++) TickBakery(.05f);
            yield return null;
            yield return "ui-shift-once-bake";
            ShopClick("Bin Milk");yield return null;
            Need(Says("재료비 5골드 · 결제 완료") && Says("이어받기"),"Missing receipt");
            yield return "ui-shift-once-paid";
            ShopClick("Close page");yield return null;
            Need(owner.Replacement==Bread.Cheese,"Missing replacement");
            ShopClick("Order");RevealOrder();yield return null;
            Need(Says("치즈빵 준비 중") && Says("주방으로 돌아가기"),"Missing return key");
            yield return "ui-shift-once-guest";
            ShopClick("View substitute");yield return null;
            Until(()=>s.Step==BakeStep.OnTray);yield return null;
            yield return "ui-shift-once-tray";
            Until(()=>s.OnDisplay==1 && owner.CanChangeOrder);
            Need(owner.Commission==Bread.None && !s.Automatic && s.Served==1 && s.Substitute==Bread.Cheese,"Order not returned");
            for (int i=0;i<15;i++) TickBakery(.05f);
            yield return null;
            yield return "ui-shift-once-ready";
            ShopClick("Order");RevealOrder();yield return null;
            yield return "ui-shift-once-offer";
            ShopClick("Close page");yield return null;
            Need(GateSays("대신 권하기",10),"Missing shelf price");
            RepriceDuringPress(()=>Need(s.SetTag(Bread.Cheese,90),"Cannot resize shelf price"));
            Need(GateSays("대신 권하기",9) && s.Cash==1 && s.Stock(Bread.Cheese)==1,"Stale shelf sale");
            Need(s.SetTag(Bread.Cheese,100),"Cannot restore shelf price");
            TickBakery(0);
            ShopClick("Shop door");
            ShopClick("Shop door");yield return null;
            Need(s.Cash==11 && s.Served==2 && s.LastPrice==10 && s.Materials==10,"Unpaid cheese");
            yield return "ui-shift-once-done";
            s=After(31,100);yield return null;
            Until(()=>s.Wanted==Bread.Croissant && owner.OrderTimeLeft==owner.OfferSeconds(Bread.Cheese)-1);
            yield return null;
            ShopClick("Shop door");yield return null;
            Need(!hud.Safe.GetComponentsInChildren<Button>().Single(b=>b.name=="Gather other").interactable &&
                Says("치즈에게 맡기기"),"No cutoff");
            yield return "ui-shift-once-short";
            ShopClick("Bake once");yield return null;
            Until(()=>s.Step==BakeStep.InOven);
            yield return null;
            ReleaseKey(PantryButton.HoldSeconds,true,"Shop door");
            yield return null;
            Need(owner.Commission==Bread.Cheese && s.Cash==1 && Says("이미 낸 재료비는 다시 안 내요"),
                "Reading the handoff hint took over the paid loaf");
            CheckOrderInk();
            ReleaseKey(PantryButton.HoldSeconds-.001f,false,"Shop door");
            yield return null;
            var door=hud.Safe.Find("Storefront/Shop door").GetComponent<PaperSurface>();
            bool ShowsNext() => hud.Safe.Find("Storefront/Recipes").GetComponentsInChildren<Text>()
                .Select(t=>t.text).SequenceEqual(new[]{"다음 빵 · 1개","크루아상"});
            Need(owner.Commission==Bread.None && s.Cash==1 && s.Step==BakeStep.InOven && owner.Pending==0 &&
                ShowsNext() && string.IsNullOrEmpty(door.Hint) &&
                hud.Safe.Find("Storefront/Baking").GetComponentsInChildren<Image>().Any(x=>x.sprite==art.RecipePicture(Bread.Cheese)),
                "Lost the current loaf or the next recipe on handoff");
            yield return "ui-shift-once-hand";
            Until(()=>s.Step==BakeStep.Ready);
            yield return null;
            Need(s.OnDisplay==0 && !s.Automatic && s.Materials==10 && GateSays("빵 꺼내기") &&
                ShowsNext() && owner.Replacement==Bread.Cheese,"Lost paid loaf");
            yield return "ui-shift-once-take";
            foreach (var step in InspectManualOrder(After)) yield return step;
            foreach (var step in InspectCounterPrices(seed,Load)) yield return step;
            // Compare the same visitor at the counter, after the previous
            // receipt disappears. Keep even the unblocked order as a control.
            foreach (string reason in new[]{"high","low","both","ready"})
            {
                bool poor=reason=="low" || reason=="both";
                bool dear=reason=="high" || reason=="both";
                s=After(poor ? 31 : 40,dear ? 160 : 100);
                for (int i=0;i<102;i++) TickBakery(.05f);
                yield return null;
                Need(s.Customer==BuyerStep.Waiting && GateSays(poor ? "다른 빵 보기" :
                    dear ? "가격 비교" : "재료 담기"),"Wrong counter advice "+reason);
                yield return "ui-shift-"+reason+"-wait";
            }
        }

        // Switching the offer swaps the action, never the positions of the loaves.
        // Use the rasterized text and artwork, not just the outer button rectangles.
        Rect[] InspectLoafChoice(bool faster,Rect[] first=null)
        {
            var cards=hud.Safe.GetComponentsInChildren<PaperSurface>().Where(p=>p.role==PaperRole.Card)
                .OrderBy(p=>BoundsOf(p).center.x).ToArray();
            Need(cards.Length==2 && Says("남은 29초") && Says("딸기 케이크 재료비 8골드 부족   ·   보유 17골드"),
                "Lost the order during comparison");
            var seen=new List<Rect>();
            for (int i=0;i<2;i++)
            {
                var card=cards[i];
                bool current=(i==1)==faster;
                var id=i==0 ? Bread.Melon : Bread.Cheese;
                var loaf=card.GetComponentsInChildren<Image>().Single(x=>x.name=="Review picture");
                Need(loaf.sprite==art.RecipePicture(id) && !loaf.raycastTarget &&
                    card.Chosen==current && card.name==(current ? "Current offer" : "Compare loaf"),
                    "Wrong loaf in slot "+i);
                var tap=card.GetComponent<Button>();
                Need(current ? !tap && !card.GetComponent<Image>().raycastTarget && card.Drop==0 :
                    tap && tap.interactable && card.GetComponent<Image>().raycastTarget && card.Drop>0,
                    "Active choice must stay flat, only the other loaf switches");
                var words=card.GetComponentsInChildren<Text>();
                Need(words.Length==3 && words[0].text==ShopMenu.Get(id).Name &&
                    words[1].text=="직접 약 "+owner.OfferSeconds(id)+"초" &&
                    words[2].text==(i==0 ? "이익 21골드" : "이익 6골드"),"Wrong offer details "+id);
                seen.Add(BoundsOf(card));
                seen.Add(BoundsOf(loaf));
                foreach (var label in words) seen.AddRange(PrintedQuads(label));
            }
            var manual=hud.Safe.GetComponentsInChildren<Button>().Single(k=>k.name=="Gather other");
            var once=hud.Safe.GetComponentsInChildren<Button>().Single(k=>k.name=="Bake once");
            Need(manual.interactable==faster && once.interactable &&
                owner.Pending==0 && owner.Store.Cash==17,"Choosing a loaf spent money or started work");
            seen.Add(BoundsOf(manual));
            seen.Add(BoundsOf(once));
            if (first!=null)
            {
                Need(first.Length==seen.Count,"Text changed when choosing bread");
                for (int i=0;i<first.Length;i++)
                    Need((seen[i].min-first[i].min).sqrMagnitude<.01f && (seen[i].max-first[i].max).sqrMagnitude<.01f,
                        "Loaf comparison moved at "+i);
            }
            return seen.ToArray();
        }

        // All breads unlocked, a three-digit tag and enough time to
        // choose between a profitable commission and a quick manual tray.
        IEnumerable<string> InspectCounterPrices(BakeryBusiness seed,System.Func<ShopBook,BakeryBusiness> Load)
        {
            BakeryBusiness Long(Bread id,int cash,int tag,Bread stock=Bread.None)
            {
                var b=seed.Snapshot();
                b.floor=1;
                foreach (var r in Recipe.All)
                {
                    if (r.Hidden) b.known|=1<<(int)r.Id;
                    else if (r.Id>=Bread.Melon) b.unlocked|=1<<(int)r.Id;
                }
                b.day=2;b.featured=id;b.ticket=id;
                b.visitTime=BakeryBusiness.Visit+150;
                b.cash=b.opening=90;
                var now=Load(b);
                b.visitTime=BakeryBusiness.Visit+150;
                if (stock!=Bread.None)
                {
                    b.made[(int)stock]=1;b.stock[(int)stock]=1;
                    b.materials+=now.BatchCost(ShopMenu.Get(stock),1);
                }
                b.cash=cash;b.opening=cash+b.materials-b.sales;
                now=Load(b);
                Need(now.SetTag(id,tag),"Tag");
                if (stock!=Bread.None) Need(now.SetTag(stock,150),"Stock tag");
                TickBakery(0);
                return now;
            }
            var s=Long(Bread.Cake,90,160);
            yield return null;
            Need(GateSays("가격 비교"),"No price action "+s.Wanted+" "+s.Limit+" "+owner.BatchOffer.Id);
            yield return "ui-shift-cake";
            ShopClick("Shop door");yield return null;
            yield return "ui-shift-cake-check";
            ShopClick("Try order");yield return null;
            yield return "ui-shift-cake-match";
            ShopClick("Undo price");yield return null;
            HoldTray();yield return null;
            yield return "ui-shift-cake-batch";
            s=Long(Bread.Cake,17,160);
            yield return null;
            yield return "ui-shift-cake-low";
            Need(GateSays("다른 빵 보기"),"No alternative "+s.Cash+" "+owner.BatchOffer.MissingGold);
            ShopClick("Shop door");yield return null;
            var positions=InspectLoafChoice(false);
            Need(Says("멜론빵   ·   재료비 9골드   ·   판매가 30골드"),"Wrong margin preview");
            yield return "ui-shift-cake-both";
            ShopClick("Compare loaf");yield return null;
            InspectLoafChoice(true,positions);
            Need(Says("치즈빵   ·   재료비 4골드   ·   판매가 10골드"),"Wrong fast preview");
            yield return "ui-shift-cake-fast";
            ShopClick("Compare loaf");yield return null;
            InspectLoafChoice(false,positions);
            yield return "ui-shift-cake-return";
            ShopClick("Close page");yield return null;
            HoldTray();yield return null;
            yield return "ui-shift-cake-missing";
            s=Long(Bread.Cake,6,160,Bread.Donut);
            yield return null;
            Need(s.Substitute==Bread.Donut,"No replacement");
            yield return "ui-shift-cake-ready";
            ShopClick("Order");RevealOrder();yield return null;
            CheckSaleOption("Offer","초코 도넛 113골드","대신 팔기");
            Need(Says("손님 · 품절"),"Missing cake shortage");
            yield return "ui-shift-cake-confirm";
            CheckSaleRead("Offer","초코 도넛 판매 후",true);
            ShopClick("Offer");yield return null;
            Need(s.LastPrice==113 && s.Served==1 && Says("+113골드"),"Donut price "+s.LastPrice);
            yield return "ui-shift-cake-done";
        }

        // Compare a held ingredient with the order at release, then test
        // the explicit bowl conversion with and without a surplus scoop.
        IEnumerable<string> InspectManualOrder(System.Func<int,int,BakeryBusiness> After)
        {
            var s=After(31,100);yield return null;
            ShopClick("Recipes");yield return null;
            yield return "ui-shift-scoop-choose";
            Need(Says("1골드 부족") && Says("재료비 5골드") && !hud.Safe.GetComponentsInChildren<Button>()
                .Single(b=>b.name=="Recipe Croissant").interactable,"Missing live cost");
            ShopClick("Recipe Cheese");yield return null;
            Need(owner.Pending==0 && s.Cash==6 && hud.Blocked,"Short wallet loaded the expensive recipe");
            yield return "ui-shift-scoop-cost";
            ShopClick("Close page");yield return null;
            ShopClick("Close page");yield return null;
            var bin=hud.Safe.GetComponentsInChildren<PantryButton>().Single(b=>b.name=="Bin Flour");
            var touch=new PointerEventData(EventSystem.current)
                {pointerId=11,position=BoundsOf(bin).center,eligibleForClick=true};
            ExecuteEvents.Execute(bin.gameObject,touch,ExecuteEvents.pointerDownHandler);
            Need(bin.GetComponent<PaperSurface>().Pressed,"A jar press was invisible");
            yield return null;
            yield return "ui-shift-scoop-hand";
            Need(s.SetTag(Bread.Croissant,160),"Cannot change the order");
            TickBakery(0);
            ExecuteEvents.Execute(bin.gameObject,touch,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(bin.gameObject,touch,ExecuteEvents.pointerClickHandler);
            TickBakery(0); yield return null;
            Need(!touch.eligibleForClick && owner.Pending==0 && s.Materials==5,"Held the previous order");
            yield return "ui-shift-scoop-stop";
            ShopClick("Bin Flour");yield return null;
            Need(owner.Pending==1 && s.Pinned.Id==Bread.Croissant && s.Portions==1,"Wrong scoop");
            yield return "ui-shift-scoop-first";
            for(int i=0;i<160 && !owner.CanChangeOrder;i++) TickBakery(.05f);
            Need(s.InBowl==1 && owner.Pending==0 && s.Cash==6,"Wrong bowl");
            yield return null;
            yield return "ui-shift-scoop-ready";
            ShopClick("Bin Milk");
            for(int i=0;i<160 && !owner.CanChangeOrder;i++) TickBakery(.05f);
            Need(s.MixResult.Id==Bread.Cheese && s.Bill==5,"Wrong mixed bill");yield return null;
            Need(GateSays("다른 빵 보기"),"Ignored the bowl");
            yield return "ui-shift-scoop-cheese";
            ShopClick("Shop door");yield return null;
            yield return "ui-shift-scoop-confirm";
            ShopClick("Close page");yield return null;
            Need(s.InBowl==2 && s.Pinned.Id==Bread.Croissant && s.Cash==6,"Lost the bowl");
            ShopClick("Bin Flour");
            for(int i=0;i<160 && !owner.CanChangeOrder;i++) TickBakery(.05f);
            Need(s.InBowl==3 && s.Problem==BakeProblem.Funds,"Bad overfill");yield return null;
            Need(hud.Safe.Find("Storefront/Order").GetComponentsInChildren<Text>()
                .Any(t=>t.text.Contains("잔액 부족")),"Unpaid bowl marked ready");
            yield return "ui-shift-scoop-more";
            ShopClick("Order");RevealOrder();yield return null;
            Need(Says("다른 빵 보기") && !Says("반죽하기"),"Unpaid bowl offered for kneading");
            yield return "ui-shift-scoop-guest";
            ShopClick("Check other");yield return null;
            yield return "ui-shift-scoop-other";
            ShopClick("Close page");yield return null;
            Need(hud.ActivePage=="Customer" && s.Cash==6 && s.InBowl==3,"Lost customer on return");
            ShopClick("Close page");yield return null;
            ShopClick("Shop door");yield return null;
            Need(Says("반죽 후 잔액 1골드 · 밀가루 1개 돌려놓기"),"Hidden return");
            yield return "ui-shift-scoop-return";
            ShopClick("Gather other");yield return null;
            Need(s.InBowl==2 && s.Cash==6 && owner.Current==WorkPlace.Board,"Restarted pickup");
            yield return "ui-shift-scoop-board";
            for(int i=0;i<160 && s.Step!=BakeStep.Dough;i++) TickBakery(.05f);
            Need(s.Cash==1 && s.Materials==10 && s.Step==BakeStep.Dough,"Wrong cost");
            yield return null;
            yield return "ui-shift-scoop-dough";
            s=After(40,160);yield return null;
            ShopClick("Recipes");yield return null;
            yield return "ui-shift-scoop-high";
            ShopClick("Recipe Croissant");yield return null;
            Need(owner.Pending==3 && s.Portions==1 && s.Price(Bread.Croissant)==29 && s.Cash==45 &&
                !s.Automatic,"Manual order repriced a loaf");
            yield return "ui-shift-scoop-order";
        }

        IEnumerable<string> InspectSmallOffer(BakeryBusiness s)
        {
            Need(s.Cash==7 && owner.FirstOffer.Count==1 && Says("첫 판 -5"),"Wrong opening tray");
            var number=hud.Safe.Find("Storefront/Recipes").GetComponentsInChildren<Text>();
            Need(number.Any(t=>t.text.EndsWith(" · 1개")),"Tray count still shows the default");
            HoldTray();
            yield return null;
            PaperButton Key(int n) => hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name=="Quantity "+n);
            var three=Key(3);
            Need(Key(1).GetComponent<PaperSurface>().Chosen && !three.IsInteractable() &&
                !three.GetComponent<PaperSurface>().Chosen,"Wrong affordable amount");
            var cost=three.GetComponentsInChildren<Text>().Single(t=>t.text=="15골드");
            var touch=new PointerEventData(EventSystem.current)
                {pointerId=8,position=BoundsOf(cost).center,eligibleForClick=true};
            three.OnPointerDown(touch);
            Need(three.GetComponent<PaperSurface>().Pressed && Says("재료비 8골드가 더 필요해요"),
                "Missing reason for the blocked amount");
            three.OnPointerUp(touch);
            three.OnPointerClick(touch);
            TickBakery(0);
            Need(hud.Blocked && s.Portions==3 && s.Cash==7 && owner.Pending==0 && !s.Automatic,
                "A disabled amount changed the tray");
            ShopClick("Close page");
            yield return null;
            ShopClick("Recipes");
            yield return null;
            ShopClick("Recipe Cheese");
            Need(!s.Automatic && owner.Pending==2 && s.Portions==1 && s.Materials==0,
                "A bread card used the stored amount or enabled automation");
        }

        IEnumerable<string> InspectPreparation()
        {
            var s=new BakeryBusiness();
            s.StartService();
            owner=new ShopRun(s);
            hud.InspectBusiness(owner);
            TickBakery(0);
            yield return null;
            ShopClick("Recipes");
            Need(Says("15골드  3개  6초") && Says("14골드  2개  9초") && Says("수업 12,000골드"),
                "Missing per-tray prices or lesson fee");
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
            Need(!hud.Blocked && owner.Pending==3 && s.Portions==2 && s.Materials==0 && s.InBowl==0,
                "Wrong pickup plan or displayed count");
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
            HoldTray();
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
