using System;

namespace CheeseCat
{
    public sealed partial class ShopRun
    {
        // Estimate a single hand-made loaf without steering the real cook.
        // Replay the same turns around the worktop only when the starting
        // pose or recipe changes. Kneading and oven upgrades are read live.
        ShopFloor previewWalk;
        struct WalkEstimate
        {
            internal float X, Z, Yaw;
            internal int Wing, Millis;
            internal Mix Bowl;
        }
        WalkEstimate[] estimates;
        const int PreviewTick=50;
        int WalkFor(Recipe recipe)
        {
            if (previewWalk==null)
            {
                previewWalk=new ShopFloor();
                estimates=new WalkEstimate[ShopMenu.Slots];
            }
            ref var walk=ref estimates[(int)recipe.Id];
            if (walk.Millis>0 && walk.X==Cook.X && walk.Z==Cook.Z &&
                walk.Yaw==Cook.Yaw && walk.Wing==Store.FloorLevel && walk.Bowl.Matches(Store.Bowl))
                return walk.Millis;
            previewWalk.Expand(Store.FloorLevel);
            previewWalk.Place(Cook.X,Cook.Z,Cook.Yaw);
            int elapsed=0;
            void Stop(WorkPlace place)
            {
                previewWalk.Approach(place);
                while (previewWalk.Active && elapsed<BakeryBusiness.Patience)
                {
                    previewWalk.Advance(PreviewTick*.001f);
                    elapsed+=PreviewTick;
                }
            }
            for (var bin=WorkPlace.Flour;bin<=WorkPlace.Egg;bin++)
            {
                int pickups=Measure(recipe.Ingredients,Type(bin))-Measure(Store.Bowl,Type(bin));
                for (int n=0;n<pickups;n++)
                {
                    Stop(bin);
                    elapsed+=TakeMs;
                }
            }
            Stop(WorkPlace.Board);
            Stop(WorkPlace.Oven);
            // The hand returns to the oven after baking, then to the shelf.
            elapsed+=ReachMs;
            Stop(WorkPlace.Display);
            walk=new WalkEstimate
            {
                X=Cook.X, Z=Cook.Z, Yaw=Cook.Yaw, Wing=Store.FloorLevel, Bowl=Store.Bowl, Millis=elapsed
            };
            return elapsed;
        }

        public int OrderTimeLeft => Math.Max(0,BakeryBusiness.Visit+BakeryBusiness.Patience-Store.VisitTime)/1000;

        public int PreparationSeconds(Bread bread)
        {
            if (!Store.Known(bread)) return 0;
            var recipe=ShopMenu.Get(bread);
            return Store.Seconds(recipe)+(Store.MixingTime+WalkFor(recipe)+999)/1000;
        }

        // Leave two seconds per remaining manual decision. A prepared bowl
        // goes straight to the board. Otherwise the player must also knead.
        // The counter pauses the clock after the tap to open the offer.
        public int OfferSeconds(Bread id,bool commission=false)
        {
            if (!Store.Known(id)) return 0;
            bool ready=Fits(ShopMenu.Get(id).Ingredients,Store.Bowl);
            const int secondsPerTap=2;
            return PreparationSeconds(id)+(commission ? 1 : ready ? 4 : 5)*secondsPerTap;
        }

        // A new loaf must fit this guest's price and the till at the same
        // time. Already displayed stock has its own offer/intro actions.
        public OpeningQuote Alternative(OpeningQuote shown,bool byHand=false)
        {
            if (shown.MissingGold==0 || Store.OnDisplay>0 || !shown.Matches(BatchOffer)) return default;
            int left=OrderTimeLeft;
            Bread other=Bread.None;
            int margin=0;
            for(int i=0;i<ShopMenu.All.Count;i++)
            {
                var r=ShopMenu.All[i];
                if (r.Id==shown.Id || !Store.Known(r.Id) || Store.Reserved(r.Id)>0) continue;
                int price=Store.Price(r.Id), cost=Store.BatchCost(r,1);
                if (price>shown.Limit || cost>Store.Cash || price-cost<=margin ||
                    !Store.CanTakePayment(price) || left<OfferSeconds(r.Id,!byHand)) continue;
                other=r.Id;
                margin=price-cost;
            }
            return other==Bread.None ? default : new OpeningQuote(Store,new RefillPlan(other,1),true);
        }

        // Keep the slower high-margin option available. Offer a second
        // quote when a different loaf leaves enough time for manual work.
        bool CurrentAlternative(OpeningQuote shown,OpeningQuote other) =>
            other.Count==1 && (other.Matches(Alternative(shown)) || other.Matches(Alternative(shown,true)));

        // A displayed replacement may sell directly from the thumb key.
        // Bind it to both prices and this guest, even at an identical total.
        public OpeningQuote ShelfOffer(OpeningQuote shown)
        {
            if (shown.MissingGold==0 || Store.OnDisplay==0 || !shown.Matches(BatchOffer)) return default;
            var substitute=Store.Substitute;
            return substitute==Bread.None ? default :
                new OpeningQuote(Store,new RefillPlan(substitute,1),true);
        }

        public bool OfferFromShelf(OpeningQuote shown,OpeningQuote loaf) =>
            loaf.Count==1 && loaf.Matches(ShelfOffer(shown)) && Store.Offer(loaf.Id);

        // The requested bread remains on the customer's ticket. While a
        // substitute is in the kitchen, show what is being prepared for
        // this same visitor, even after the owner took over the paid tray.
        public Bread Replacement
        {
            get
            {
                var id=commissionedLoaf.Id;
                if (id==Bread.None || !commissionedOrder.ForGuest(Store) || id==Store.Wanted ||
                    Store.Stock(Store.Wanted)!=0 || Store.Price(id)>Store.Limit ||
                    !Store.CanTakePayment(Store.Price(id)) || Store.Automatic) return Bread.None;
                if (Commission==id || Store.Batch?.Id==id || Store.Delivery.Pieces(id)>0) return id;
                return Store.Step==BakeStep.Empty && Store.Pinned?.Id==id &&
                    ShopMenu.Get(id).Ingredients.Matches(Plan) ? id : Bread.None;
            }
        }

        void RememberReplacement(OpeningQuote order,OpeningQuote loaf)
        {
            commissionedOrder=order;
            commissionedLoaf=loaf;
        }

        // A single explicit commission is local to this visit. It never
        // changes a target, enables refill or lets the cook accept payment.
        public Bread Commission { get; private set; }
        OpeningQuote commissionedOrder, commissionedLoaf;
        public int CommissionCost => Commission==Bread.None ? 0 : commissionedLoaf.Cost;
        bool PaidCommission => Commission!=Bread.None && Store.Batch?.Id==Commission && Store.Count==1;

        public bool BakeAlternative(OpeningQuote shown,OpeningQuote other)
        {
            if (!CurrentAlternative(shown,other) ||
                !Prepare(other.Id,other.Id,1) || !Queue(WorkPlace.Board)) return false;
            Commission=other.Id;
            RememberReplacement(shown,other);
            return true;
        }

        // Before payment the customer or price can change on the way.
        // Afterwards a cancellation must leave the real dough, oven or
        // tray available for a manual finish. No refund and no extra bake.
        public void TakeOver()
        {
            if (Commission==Bread.None) return;
            StopRoute();
            Suggest();
        }

        void ContinueCommission()
        {
            if (Commission==Bread.None || Pending!=0 || Cook.Active) return;
            if (!PaidCommission)
            {
                Commission=Bread.None;
                return;
            }
            if (Store.Step==BakeStep.Dough || Store.Step==BakeStep.Ready)
            {
                pending.Enqueue(WorkPlace.Oven);
                Store.Collecting=true;
            }
            else if (Store.Step==BakeStep.OnTray) pending.Enqueue(WorkPlace.Display);
        }

        bool SameCommission()
        {
            // The bowl has filled since the original quote. Compare the
            // guest, terms and intended loaf, not the old empty bowl.
            if (Store.Step!=BakeStep.Empty || Store.Portions!=1 || Store.Trial!=null ||
                Store.MixResult?.Id!=Commission || Store.Pinned.Id!=Commission ||
                Store.Bill!=commissionedLoaf.Cost || Store.Price(Commission)!=commissionedLoaf.UnitPrice ||
                Store.Problem!=BakeProblem.None || Store.Reserved(Commission)>0) return false;
            var ticket=Store.CounterBatch();
            return commissionedOrder.SameTerms(ticket) && Store.CanTakePayment(commissionedLoaf.UnitPrice);
        }

        public bool PrepareAlternative(OpeningQuote shown,OpeningQuote other)
        {
            if (!CurrentAlternative(shown,other) ||
                OrderTimeLeft<OfferSeconds(other.Id) || !Prepare(other.Id,other.Id,1)) return false;
            // An exact or overfilled bowl already has all the ingredients.
            // Only the explicit "knead" confirmation can send it to the board.
            if (Pending==0 && !Queue(WorkPlace.Board)) return false;
            RememberReplacement(shown,other);
            return true;
        }
    }
}
