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

        IEnumerable<string> InspectLine()
        {
            Need(art.sounds.Length==System.Enum.GetValues(typeof(Foley)).Length &&
                art.sounds.All(c=>c && c.length>.08f && c.length<(c==art.sounds[(int)Foley.Purring] ? 2.5f : 1.2f) && c.channels==1),"Missing shop recordings");
            // The day goes on afterwards with the shop that was open.
            var open=owner;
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
            Need(Says("깎아 팔기") && (Says(tag+"골드는 비싸대요") || Says(tag+"골드는\n비싸대요")),"No way out of a high price on screen");
            foreach (var v in Shot("return-haggle")) yield return v;
            ShopClick("Shop door");
            Need(!hud.Blocked && s.Cash==cash+deal && s.Stock(Bread.Cheese)==stock-1 && s.Price(Bread.Cheese)==tag &&
                s.Customer==BuyerStep.Leaving && s.LastPrice==deal,"One tap did not settle the price");
            Need(s.Mission.Ready && Says($"목표 달성 · {s.Mission.Reward}골드 받기"),"The goal passed without a word");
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
