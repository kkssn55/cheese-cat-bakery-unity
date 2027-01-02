#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // The guests behind the one at the till of the open shop: three real visits in the exported player.
    public sealed partial class WorkshopEntry
    {
        Image Card(int place) => hud.Safe.GetComponentsInChildren<Image>().SingleOrDefault(i=>i.name=="Next order "+place);

        // The picture is the card's own child. A tick means that loaf is in the case for them.
        void CheckCard(int place)
        {
            var card=Card(place);
            Need(card,"No order card at place "+place);
            var id=owner.Store.Upcoming(place);
            Need(card.GetComponentsInChildren<Image>().Any(i=>i!=card && i.sprite==art.RecipePicture(id)),
                $"Card {place} does not show {id}");
            Need(card.GetComponentsInChildren<Image>().Any(i=>i.sprite==art.Tool("check"))==owner.Store.InCase(place),
                "Wrong tick on card "+place);
        }

        // On every screen with the shop in front, also after both extensions.
        void CheckCards()
        {
            float guide=ShopHud.EdgeGuide(hud.PixelDensity);
            var boxes=new List<Rect>();
            for (int place=1; place<GuestLine.Places; place++)
            {
                var card=Card(place);
                if (!card) continue;
                var box=BoundsOf(card);
                Need(box.xMin>=Safe.xMin && box.xMax<=Safe.xMax && box.yMin>=Safe.yMin && box.yMax<=Safe.yMax &&
                    box.xMin>=guide && box.xMax<=Screen.width-guide,$"Clipped order card {place} box={box} safe={Safe} guard={guide}");
                foreach (var button in hud.Safe.GetComponentsInChildren<Selectable>())
                    Need(!BoundsOf(button).Overlaps(box),$"Order card {place} under {button.name}");
                Need(!boxes.Any(other=>other.Overlaps(box)),"Order cards cover each other");
                boxes.Add(box);
            }
        }

        IEnumerable<string> ReachTill()
        {
            foreach (var v in ShopWait(500,()=>owner.Store.Customer==BuyerStep.Waiting)) yield return v;
        }

        // Open shop, active order, all expansion levels. A key can claim a
        // finger that was meant for the oven even if the paper looks clear.
        IEnumerable<string> InspectOpenCounter()
        {
            var sample=new BakeryBusiness();
            sample.StartService();
            for (int level=0;level<=2;level++)
            {
                var book=sample.Snapshot();
                book.day=12;
                book.cash=book.opening=2000;
                book.equipment=7;
                book.floor=level;
                Need(BakeryBusiness.TryRestore(book,out var store),"Cannot prepare open shop "+level);
                owner=new ShopRun(store);
                CameraPlan.Home();
                hud.InspectBusiness(owner);
                TickBakery(0);
                var framing=lens.transform.position;
                store.Advance(BakeryBusiness.Visit+100);
                TickBakery(0);
                yield return null;
                var ticket=hud.Safe.Find("Storefront/Order");
                Need(store.Customer==BuyerStep.Waiting && ticket && ticket.gameObject.activeInHierarchy &&
                    Vector3.Distance(framing,lens.transform.position)<.001f,"Arrival moved the worktop");
                float half=art.theme.touch*hud.PixelDensity*.5f;
                for (var place=WorkPlace.Flour;place<=WorkPlace.Display;place++)
                {
                    Vector2 centre=lens.WorldToScreenPoint(BakehouseView.Centre(place));
                    Need(CounterAt(centre)==place && !GuestAt(centre),"Unreachable "+place+" on floor "+level);
                    for (int x=-1;x<=1;x++)
                    for (int y=-1;y<=1;y++)
                    {
                        var at=centre+new Vector2(x,y)*half;
                        Need(Safe.Contains(at) && !HitsHud(at),
                            $"Control hides {place} at {at} on floor {level}");
                    }
                }
                for (int i=0;i<4;i++)
                    Need(!HitsHud(bakery.SeatPoint(i)),"Table covered by order "+i);
                var shelf=(Vector2)lens.WorldToScreenPoint(BakehouseView.Centre(WorkPlace.Display));
                var guest=(Vector2)lens.WorldToScreenPoint(bakery.Visitor.position+Vector3.up*.45f);
                Need(!GuestAt(Vector2.Lerp(shelf,guest,.4f)) && GuestAt(guest),"Shelf and customer share the same action");
                Need(SlipSays("치즈빵 품절\n2명 대기 · 30초","품절\n2명 30초"),"Missing wait or status");
                if (uiReview)
                    foreach (var v in HoldOrder("치즈빵 품절 · 2명 대기 · 30초",true)) yield return v;
                InspectJarEdges(level);
                InspectTray(level,shelf,guest);
                if (uiReview)
                {
                    Need(BakeryBusiness.TryRestore(book,out store),"Restore countdown shop");
                    owner=new ShopRun(store);
                    hud.InspectBusiness(owner);
                    store.Advance(BakeryBusiness.Visit+100);
                    TickBakery(0);
                    yield return null;
                    ticket=hud.Safe.Find("Storefront/Order");
                    var origin=BoundsOf(ticket);
                    var paper=ticket.GetComponent<PaperSurface>();
                    for (int left=29;left>0;left--)
                    {
                        store.Advance(1000);
                        TickBakery(0);
                        Canvas.ForceUpdateCanvases();
                        var words=ticket.GetComponentsInChildren<Text>();
                        string line="2명 대기 · "+left+"초";
                        Need(paper.Hint=="치즈빵 품절 · "+line &&
                            SlipSays("치즈빵 품절\n"+line,"품절\n2명 "+left+"초") &&
                            BoundsOf(ticket)==origin,"Unstable order or countdown at "+left);
                        foreach (var word in words) CheckRoundedInk(paper,word,PrintedQuads(word));
                    }
                }
            }
        }

        // The counter and visitor share a narrow edge. A 4 px drift from
        // the shelf must not open a different action over a carried tray.
        void InspectTray(int level,Vector2 shelf,Vector2 guest)
        {
            var store=owner.Store;
            Need(store.SetPortions(1) && store.Add(Ingredient.Flour) && store.Add(Ingredient.Milk) &&
                store.Knead(),"Tray fixture could not prepare one loaf");
            store.Advance(store.Remaining);
            Need(store.UseOven(),"Tray fixture could not bake");
            store.Advance(store.Remaining);
            Need(store.UseOven() && store.Customer==BuyerStep.Waiting,"Visitor left before the tray");
            var towards=(guest-shelf).normalized;
            var edge=(guest+shelf)*.5f;
            var a=edge-towards*2;
            var b=edge+towards*2;
            int sales=store.Sales;
            void Tap(Vector2 down,Vector2 up)
            {
                bakeryInput.Pointer(down,true,false,Safe,HitsHud);
                bakeryInput.Pointer(up,false,true,Safe,HitsHud);
                Need(!hud.Blocked && store.Sales==sales && store.Step==BakeStep.OnTray,
                    "A shelf tap changed the order on floor "+level);
            }
            if (CounterAt(a)==WorkPlace.Display && !GuestAt(a) && GuestAt(b))
            {
                Tap(b,a);
                Need(owner.Pending==0,"Moving off a guest selected a shelf");
                Tap(a,b);
                Need(owner.Pending==1 && owner.Current==WorkPlace.Display,
                    "Lost the tray at the visitor boundary on floor "+level);
                owner.Cancel();
            }
            Tap(shelf,shelf);
            Need(owner.Pending==1 && owner.Current==WorkPlace.Display,"Tray target unreachable");
            owner.Cancel();

            // Service can finish while the finger is still down. Release
            // must not turn that same tap into a customer interaction.
            bakeryInput.Pointer(shelf,true,false,Safe,HitsHud);
            Need(store.Display(),"Could not clear the tray");
            bakeryInput.Pointer(shelf,false,true,Safe,HitsHud);
            Need(owner.Pending==0 && !hud.Blocked && store.Sales==sales && store.Stock(Bread.Cheese)==1,
                "Shelf release followed another action");
        }

        void InspectJarEdges(int level)
        {
            var timer=bakeryInput.Seconds;
            float clock=0;
            bakeryInput.Seconds=()=>clock;
            try
            {
                for (var bin=WorkPlace.Flour;bin<WorkPlace.Egg;bin++)
                {
                    Vector2 a=lens.WorldToScreenPoint(BakehouseView.Centre(bin));
                    Vector2 b=lens.WorldToScreenPoint(BakehouseView.Centre(bin+1));
                    for (int i=0;i<2;i++)
                    {
                        var target=i==0 ? bin : bin+1;
                        // Probe both sides of the actual edge. On wide phones
                        // the middle of the pair can be bare counter, so a
                        // midpoint-only test silently skips every jar.
                        Vector2 inside=i==0 ? a : b, outside=i==0 ? b : a;
                        for (int n=0;n<12;n++)
                        {
                            var mid=(inside+outside)*.5f;
                            if (CounterAt(mid)==target) inside=mid;
                            else outside=mid;
                        }
                        var drift=Vector2.right*(i==0 ? 2 : -2);
                        var down=inside-drift;
                        var up=inside+drift;
                        Need(CounterAt(down)==target && CounterAt(up)!=target,"Could not reach the jar edge");
                        bakeryInput.Pointer(down,true,false,Safe,HitsHud);
                        bakeryInput.Pointer(up,false,true,Safe,HitsHud);
                        Need(owner.Pending==1 && owner.Current==target,"Drift into the next jar on floor "+level);
                        owner.Cancel();
                        int needed=owner.Missing(target);
                        bakeryInput.Pointer(down,true,false,Safe,HitsHud);
                        clock+=PantryButton.HoldSeconds+.05f;
                        bakeryInput.Pointer(up,false,true,Safe,HitsHud);
                        Need(owner.Pending==needed && (needed==0 || owner.Current==target),
                            "A long press measured the wrong ingredient");
                        owner.Cancel();
                        bakeryInput.Pointer(down,true,false,Safe,HitsHud);
                        bakeryInput.Release();
                        bakeryInput.Pointer(up,false,true,Safe,HitsHud);
                        Need(owner.Pending==0,"Cancelled jar added an ingredient");
                        if (CounterAt(up)!=WorkPlace.Floor) continue;
                        bakeryInput.Pointer(up,true,false,Safe,HitsHud);
                        bakeryInput.Pointer(down,false,true,Safe,HitsHud);
                        Need(owner.Pending==0,"Starting outside the jar added an ingredient");
                    }
                }
            }
            finally
            {
                bakeryInput.Release();
                bakeryInput.Seconds=timer;
            }
        }

        IEnumerable<string> InspectLine()
        {
            Need(art.sounds.Length==System.Enum.GetValues(typeof(Foley)).Length &&
                art.sounds.All(c=>c && c.length>.08f && c.length<(c==art.sounds[(int)Foley.Purring] ? 2.5f : 1.2f) && c.channels==1),"Missing shop recordings");
            // The day goes on afterwards with the shop that was open.
            var open=owner;
            foreach (var v in InspectOpenCounter()) yield return v;
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.day=3;
            book.cash=book.opening=300;
            Need(BakeryBusiness.TryRestore(book,out var s),"Bad line fixture");
            owner=new ShopRun(s);
            hud.InspectBusiness(owner);
            TickBakery(0);
            yield return null;
            float closest=float.MaxValue;
            for (int visit=0; visit<4; visit++)
            {
                foreach (var v in ReachTill()) yield return v;
                var line=Enumerable.Range(0,bakery.Looks).Select(bakery.Shopper).ToArray();
                Need(line.All(g=>g.gameObject.activeSelf),"An empty place in line on visit "+visit);
                var next=line.Single(g=>Mathf.Abs(-g.position.x-GuestLine.NextX)<.001f && Mathf.Abs(g.position.z-GuestLine.NextZ)<.001f);
                var last=line.Single(g=>Mathf.Abs(-g.position.x-GuestLine.LastX)<.001f && Mathf.Abs(g.position.z-GuestLine.LastZ)<.001f);
                Need(next!=bakery.Visitor && last!=bakery.Visitor,"The guest at the till is also in line");
                CheckCard(1);
                CheckCard(2);
                if (visit==0)
                    foreach (var v in Shot("return-line")) yield return v;
                Bread first=s.Upcoming(1), second=s.Upcoming(2);
                Need(s.LetGo(),"Guest would not leave");
                TickBakery(0);
                Need(Card(1) && Card(2) && s.Upcoming(1)==first && s.Upcoming(2)==second,"The line changed its mind");
                for (int i=0; i<200 && s.Customer!=BuyerStep.Looking; i++)
                {
                    ShopStep();
                    if (recordStore) yield return null;
                    var here=line.Where(g=>g.gameObject.activeSelf).Select(g=>g.position).ToArray();
                    for (int a=0;a<here.Length;a++)
                    for (int b=0;b<a;b++) closest=Mathf.Min(closest,Vector3.Distance(here[a],here[b]));
                }
                Need(bakery.Visitor==next && s.Wanted==first,"Somebody jumped the line");
            }
            Need(closest>.7f,$"Guests walk through each other {closest:F2}");

            // Too dear: the big button settles it in one tap, and the tag stays.
            // It is also the last sale of the goal.
            book=s.Snapshot();
            book.missionProgress=s.Mission.Target-1;
            Need(BakeryBusiness.TryRestore(book,out s) && s.Mission.Kind==MissionKind.Sell && s.Promote(Bread.Cheese),"Bad price fixture");
            owner=new ShopRun(s);
            hud.InspectBusiness(owner);
            TickBakery(0);
            Need(s.SetPortions(3) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead(),"No dough for the price check");
            s.Advance(s.Remaining);
            Need(s.UseOven(),"No oven for the price check");
            s.Advance(s.Remaining);
            Need(s.UseOven() && s.Display() && s.SetPrice(Bread.Cheese,1),"No loaves for the price check");
            for (int i=0; i<4000 && s.Deal==0; i++)
            {
                if (s.Customer==BuyerStep.Waiting) s.LetGo();
                TickBakery(.05f);
            }
            int deal=s.Deal, tag=s.Price(Bread.Cheese), cash=s.Cash, stock=s.Stock(Bread.Cheese);
            Need(deal>0 && deal<tag,"Nobody found the bread too dear");
            TickBakery(.05f);
            Need(GateSays("할인해 팔기",deal) && hud.Safe.GetComponentsInChildren<Text>()
                .Any(t=>t.text.Replace("\n"," · ")==$"가격표 {tag} · 이번만 {deal}"),
                "Missing the regular price or the one-off offer");
            foreach (var v in Shot("return-haggle")) yield return v;
            ShopClick("Shop door");
            Need(!hud.Blocked && s.Cash==cash+deal && s.Stock(Bread.Cheese)==stock-1 && s.Price(Bread.Cheese)==tag &&
                s.Customer==BuyerStep.Leaving && s.LastPrice==deal,"One tap did not settle the price");
            Need(s.Mission.Ready && Says($"목표 달성 · {s.Mission.Reward}골드 받기"),"The goal passed without a word");
            Need(SlipSays($"+{deal}골드\n다음 가격 {tag}골드",$"+{deal}\n다음 {tag}"),
                "The goal hid the one-off price");
            // The second tap of a double tap changes nothing.
            int pending=owner.Pending;
            bool automatic=s.Automatic;
            ShopClick("Shop door");
            Need(!hud.Blocked && owner.Pending==pending && s.Automatic==automatic && s.Cash==cash+deal,"A second tap on the price did something else");
            RoundTrip();
            for (int i=0; i<4000 && s.PriceLosses==0; i++)
            {
                if (s.Customer==BuyerStep.Waiting && s.Deal==0) s.LetGo();
                TickBakery(.05f);
            }
            Need(s.PriceLosses==1 && Says("비싸서 그냥 갔어요"),"A lost sale went unnoticed");
            Debug.Log($"Bakery line {Screen.width} visits=4 closest={closest:F2} deal={deal}/{tag}");
            owner=open;
            hud.InspectBusiness(owner);
            TickBakery(0);
            yield return null;
        }

        bool CalendarSays(string words) =>
            hud.Safe.Find("Storefront/Calendar").GetComponentsInChildren<Text>()
                .Any(t=>t.text.Replace('\n',' ')==words);

        bool Says(string words) => hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text==words);
    }
}
#endif
