#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        // Whoever has no bread yet is sent away, up to the guest this check wants to meet.
        IEnumerable<string> MeetGuest(int visit)
        {
            var s=owner.Store;
            while (s.Completed<visit)
            {
                foreach(var v in ShopWait(700,()=>s.Customer==BuyerStep.Waiting)) yield return v;
                // The wait runs inside one frame. Nobody can tap a bubble that has not been drawn yet.
                yield return null;
                ShopClick("Order"); yield return null;
                ShopClick("Goodbye"); yield return null;
            }
            foreach(var v in ShopWait(1300,()=>s.Customer==BuyerStep.Waiting && s.Completed==visit)) yield return v;
        }

        // Preparing, trading, settling and growing on the calendar, with the ordinary buttons.
        IEnumerable<string> InspectSeason()
        {
            var book=new ShopBook {day=12,cash=3000,opening=3000,regulars=2};
            book.ledger.reputation=70;
            InspectShop(book);
            yield return null;
            var s=owner.Store;

            // The morning desk: what is special today is there to be chosen, not only to be read.
            Need(Printed("단체 주문이 왔어요"),"The shop floor hides today's news");
            ShopClick("Management"); yield return null;
            Need(s.PartyOffered && s.PartyState==PartyOrder.None && Printed("단체 주문 받기"),"Party order not offered");
            foreach(var v in Shot("142-morning-desk")) yield return v;
            ShopClick("Book party"); yield return null;
            Need(s.PartyState==PartyOrder.Booked && Printed("단체 주문 취소하기"),"Party order not booked");
            ShopClick("Calendar"); yield return null;
            Need(hud.Safe.GetComponentsInChildren<Image>().Count(i=>i.name=="Day card")==7,"A week has seven days");
            foreach(var v in Shot("143-week")) yield return v;
            ShopClick("Other week"); yield return null;
            foreach(var v in Shot("144-next-week")) yield return v;
            ShopClick("Season book"); yield return null;
            Need(Printed("이대로면") && Printed("비평가 호평"),"Season goals missing");
            foreach(var v in Shot("145-season")) yield return v;
            ShopClick("Close page"); yield return null;

            // Prices: three tags side by side, each with the buyers the rules will really send.
            ShopClick("Next step"); yield return null;
            foreach(var v in Shot("146-prices")) yield return v;
            ShopClick("Details Croissant"); yield return null;
            for(int tier=-1;tier<=1;tier++)
                Need(Printed($"{s.Takings(Bread.Croissant,tier,out _)}/{s.Orders(Bread.Croissant,tier)}개 팔려요"),"Price forecast "+tier);
            Need(s.Buyers(Bread.Croissant,1)<s.Buyers(Bread.Croissant,-1),"A dearer tag loses nobody");
            foreach(var v in Shot("147-three-tags")) yield return v;
            ShopClick("Supplies"); yield return null;
            foreach(var v in Shot("148-supplies")) yield return v;
            ShopClick("Visitors"); yield return null;
            ShopClick("Patron types"); yield return null;
            Need(s.PatronCount(Patron.Regular)==2 && s.PatronCount(Patron.Vip)>0 && s.PatronCount(Patron.Party)==1,"Guest types");
            foreach(var v in Shot("149-guest-types")) yield return v;
            ShopClick("Milestones"); yield return null;
            ShopClick("Other goals"); yield return null;
            ShopClick("Other goals"); yield return null;
            Need(Printed("도전 과제 1/2"),"Achievements missing");
            foreach(var v in Shot("150-badges")) yield return v;
            ShopClick("Close page"); yield return null;
            ShopClick("Close page"); yield return null;

            // The party of the day: three equal loaves on one ticket.
            Need(s.Refill(s.PartyBread,3) && s.Open(),"Party supplies");
            TickBakery(0);
            foreach(var v in MeetGuest(5)) yield return v;
            Need(s.PatronAt(5)==Patron.Party && s.OrderSize(5)==3 && s.WillLeave,"Party guest");
            foreach(var v in Shot("151-party-guest")) yield return v;
            ShopClick("Order"); yield return null;
            Need(Printed("3개 주세요") && Printed("떠나기까지"),"Party order not explained");
            foreach(var v in Shot("152-party-order")) yield return v;
            ShopClick("Close page"); yield return null;
            int before=s.Sales, price=s.Price(s.PartyBread);
            foreach(var v in GoldenTray(s.PartyBread,3)) yield return v;
            foreach(var v in ShopWait(200,()=>s.Step==BakeStep.OnTray)) yield return v;
            Reach(WorkPlace.Display);
            foreach(var v in ShopWait(400,()=>s.PartyState==PartyOrder.Served)) yield return v;
            Need(s.Sales>=before+3*price && s.OnDisplay==0,"Party paid "+(s.Sales-before));
            RoundTrip();
            s.Advance(s.TimeLeft-1);
            ShopStep(); yield return null;
            Need(s.Hours==ShopHours.Closed && Printed("단체 주문 완료"),"The receipt forgets the party");
            foreach(var v in Shot("153-party-receipt")) yield return v;
            ShopClick("Audit"); yield return null;
            Need(s.Opening+s.Sales+s.Collected+s.FarmCredit-s.Ordered-s.MarketGap-s.Wages-s.Purchases-s.RepairPaid-s.RentPaid==s.Cash,
                "The books do not add up to the till");
            foreach(var v in Shot("154-books")) yield return v;

            // A broken oven is dear to ignore and paid for at the desk.
            InspectShop(new ShopBook {day=13,cash=900,opening=900});
            yield return null;
            s=owner.Store;
            ShopClick("Management"); yield return null;
            Need(s.OvenTrouble && Printed("오븐 고치기"),"Accident without a choice");
            foreach(var v in Shot("155-broken-oven")) yield return v;
            ShopClick("Repair oven"); yield return null;
            Need(!s.OvenTrouble && s.RepairPaid>0 && s.Cash==900-s.RepairPaid && !Printed("오븐 고치기"),"Repair");
            RoundTrip();

            // The critic is the fifth guest of every tenth day.
            book=new ShopBook {day=10,cash=900,opening=900};
            book.ledger.reputation=70;
            InspectShop(book);
            yield return null;
            s=owner.Store;
            Need(s.CriticDay && s.Refill(Bread.Loaf,1) && s.Open(),"Critic supplies");
            TickBakery(0);
            foreach(var v in MeetGuest(4)) yield return v;
            foreach(var v in Shot("156-critic")) yield return v;
            ShopClick("Order"); yield return null;
            Need(s.PatronAt(4)==Patron.Picky && Printed("비평가") && Printed("황금빵"),"Critic not named");
            foreach(var v in Shot("157-critic-order")) yield return v;
            ShopClick("Close page"); yield return null;

            // The thirtieth evening: rent, the season's grade and the door to the next one.
            // Nobody is served on it: three guests give up in line, and the 3 points this costs are on top of 80.
            book=new ShopBook {day=30,cash=5000,opening=5000};
            book.ledger.reputation=83;
            book.ledger.season.sales=book.ledger.history.income=26400;
            book.ledger.season.best=1240;
            book.ledger.season.guests=book.ledger.history.served=364;
            book.ledger.season.profit=10000;
            book.ledger.season.days=29;
            InspectShop(book);
            yield return null;
            s=owner.Store;
            Need(s.Refill(Bread.Loaf,1) && s.Open(),"Last morning");
            s.Advance(s.TimeLeft-1);
            ShopStep(); yield return null;
            int rent=s.RentPaid;
            Need(s.Hours==ShopHours.Closed && rent==2400 && s.Arrears==0 && Printed("임대료 2400G 냈어요"),"Rent not booked "+rent);
            Need(s.LeftLine==3 && s.Reputation==80 && Printed("기다리다 간 손님 3명"),$"The receipt hides who went home {s.LeftLine} {s.Reputation}");
            foreach(var v in Shot("158-rent-day")) yield return v;
            ShopClick("Season finale"); yield return null;
            Need(s.SeasonBook.grade==BakeryBusiness.GradeA && Printed("1시즌 결산") && Printed("무한 모드"),"Season grade "+s.SeasonBook.grade);
            foreach(var v in Shot("159-season-end")) yield return v;
            // The evening is not over: rewards and the refit are still waiting on the receipt.
            ShopClick("Back to receipt"); yield return null;
            ShopClick("Expand"); yield return null;
            Need(s.Day==30 && s.CanImprove(FitOut.Floor),"The season's end took the evening's refit");
            ShopClick("Close page"); yield return null;
            ShopClick("Season finale"); yield return null;
            ShopClick("Tomorrow"); yield return null;
            Need(s.Day==31 && s.Season==2 && s.SeasonDay==1 && s.Endless && s.Hours==ShopHours.Preparing,"Second season");
            RoundTrip();
            ShopClick("Management"); yield return null;
            ShopClick("Season book"); yield return null;
            Need(Printed("무한 모드"),"Endless mode not named");
            foreach(var v in Shot("160-second-season")) yield return v;
            ShopClick("Close page"); yield return null;
            ShopClick("Close page"); yield return null;

            // Someone who has been away is greeted with a present, paid at closing like every reward.
            const long left=1700000000;
            Need(s.Stamp(left,true) && s.ReturnAt(left+3*86400),"Three days away");
            InspectShop(s.Snapshot());
            yield return null;
            s=owner.Store;
            int gift=s.ReturnNote.gift;
            Need(hud.Blocked && gift>0 && s.Rewards>=gift && Printed("복귀 선물") && Printed("사흘 넘게"),"No present after three days");
            foreach(var v in Shot("161-welcome-gift")) yield return v;
            ShopClick("Acknowledge"); yield return null;
            Need(!hud.Blocked && !s.ReturnNote.Pending,"The present is offered twice");
            RoundTrip();
            Debug.Log($"Bakery season {Screen.width} year day={s.Day} grade=A party=1 rent={rent} gift={gift}");
        }
    }
}
#endif
