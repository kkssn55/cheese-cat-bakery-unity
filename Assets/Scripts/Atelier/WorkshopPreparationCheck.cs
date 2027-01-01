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
            ShopClick("Batch");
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
            ShopClick("Batch");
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

        IEnumerable<string> InspectSmallOffer(BakeryBusiness s)
        {
            Need(s.Cash==7 && owner.FirstOffer.Count==1 && Says("첫 판 -5"),"Wrong opening tray");
            var number=hud.Safe.Find("Storefront/Batch").GetComponentsInChildren<Text>();
            Need(number.Any(t=>t.text=="1개"),"Tray count still shows the default");
            ShopClick("Batch");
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
