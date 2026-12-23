using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // Taps mark real stops. Only reaching the correct counter can change ingredients or bread.
    // A floor tap replaces unstarted stops. A queued pickup is a plan, not paid stock.
    public sealed class ShopRun
    {
        // Four flour, three milk and three eggs may be ordered before the first step.
        // Leave room to tap the board and oven during that walk.
        const int MaxStops = 4 + 3 + 3 + 2;
        readonly Queue<WorkPlace> pending = new Queue<WorkPlace>(MaxStops);
        public readonly BakeryBusiness Store;
        public readonly ShopFloor Cook = new ShopFloor();
        public WorkPlace Reached { get; private set; }
        public WorkPlace Star { get; private set; }
        public float ReachTime { get; private set; }
        public int Pending => pending.Count;
        internal bool OnlyMixStops
        {
            get
            {
                bool board=false;
                foreach (var stop in pending)
                {
                    if (stop==WorkPlace.Board) board=true;
                    else if (!Pantry(stop) && !(board && stop==WorkPlace.Oven)) return false;
                }
                return true;
            }
        }
        public bool IsWorking => ReachTime > 0 || Store.Step == BakeStep.Kneading;
        public bool CanRoute => Store.Hours != ShopHours.Closed;
        public bool CanChangeOrder => Pending == 0 && !Cook.Active && !IsWorking;
        public WorkPlace Current => pending.Count != 0 ? pending.Peek() : WorkPlace.Floor;
        public string Notice { get; private set; }

        public int Actions { get; private set; }
        public int LastOven { get; private set; }
        public bool CanCollect => Store.Hours==ShopHours.Open && Store.Step==BakeStep.Ready && !pending.Contains(WorkPlace.Oven)
            && !pending.Contains(WorkPlace.Board) && !Service(Current);
        // The finished tray already asked for, and whether the tap came in its golden time.
        // Both follow the queue, so a detour gives the tray back.
        public int Claimed => selectedOven>=0 && Store.Step==BakeStep.Ready && pending.Contains(WorkPlace.Oven) ? selectedOven : -1;
        public bool ClaimedGolden => pickedGolden && Claimed>=0;
        // The oven whose golden tray was asked for in time, for the one step that answers the tap.
        // Cheese often stands at the oven already and has the tray in the paws in that same step,
        // so a claim alone is not enough to see it.
        public int GoldenTap { get; private set; } = -1;
        public ShopRun(BakeryBusiness store) { Store = store; Cook.Expand(store.FloorLevel); Suggest(); }

        public static bool Service(WorkPlace station) => station==WorkPlace.Stockroom || station==WorkPlace.Dispatch;
        public static Ingredient Type(WorkPlace place) => (Ingredient)((int)place - 1);
        public static int Measure(Mix needed, Ingredient type) => type == Ingredient.Flour ?
            needed.flour : type == Ingredient.Milk ? needed.milk : needed.egg;
        public static bool Pantry(WorkPlace p) => p == WorkPlace.Flour || p == WorkPlace.Milk || p == WorkPlace.Egg;

        public Mix Plan
        {
            get
            {
                Mix mix = Store.Bowl;
                foreach (var job in pending)
                    if (Pantry(job)) mix.Change(Type(job),1);
                return mix;
            }
        }

        static bool Fits(Mix held,Mix goal) => held.flour<=goal.flour &&
            held.milk<=goal.milk && held.egg<=goal.egg;

        // Respect the owner's chosen recipe (a croissant can begin like a cheese roll).
        // After a detour only guide to a compatible, known recipe. Do not expose a
        // secret from one ingredient, or price an impossible mixture as a cheese roll.
        public Recipe Guide
        {
            get
            {
                var held=Plan;
                var target=Store.Target;
                if (Fits(held,target.Ingredients)) return target;
                if (Store.Trial!=null) return null;
                var match=BakeryMenu.Match(held);
                if (match!=null) return match;
                for(int i=0; i<BakeryMenu.All.Count; i++)
                {
                    var r=BakeryMenu.All[i];
                    if (Store.Known(r.Id) && Fits(held,r.Ingredients)) return r;
                }
                return null;
            }
        }

        public WorkPlace Suggest()
        {
            Star = WorkPlace.Floor;
            if (!CanRoute || Store.Step==BakeStep.Kneading || Store.OnDisplay==Store.Capacity) return Star;
            var b = Store;
            if (b.TableRun>=0) return Star=b.PickingUp ? WorkPlace.PickUp : WorkPlace.Window+b.TableRun;
            if (b.Step == BakeStep.OnTray) return Star = WorkPlace.Display;
            if (b.Step == BakeStep.Dough || b.Step == BakeStep.Ready) return Star = WorkPlace.Oven;
            if (!b.Serving || b.Space <= 0 ||
                b.InBowl==0 && Pending==0 && b.Trial==null && b.NextBake()==null) return Star;
            var goal=Guide;
            if (goal==null || !b.Supplied(goal.Id,b.Portions)) return Star;
            var chosen=Plan;
            Mix recipe=goal.Ingredients;
            if (recipe.Matches(chosen))
                return Star = b.HandsFree && b.FreeOven>=0 ? WorkPlace.Board : WorkPlace.Floor;
            if (chosen.flour < recipe.flour) return Star = WorkPlace.Flour;
            if (chosen.milk < recipe.milk) return Star = WorkPlace.Milk;
            if (chosen.egg < recipe.egg) return Star = WorkPlace.Egg;
            return Star;
        }

        // Return a planned pickup first, or an unpaid ingredient already in the bowl.
        // An edit invalidates any kneading instruction for that mixture. A baking
        // tray and the hops needed to take it to the counter are independent.
        public bool PutBack(Ingredient type)
        {
            if ((uint)type > 2 || Measure(Plan,type)==0) return false;
            int skip=-1, i=0;
            foreach (var job in pending)
            {
                if (Pantry(job) && Type(job)==type) skip=i;
                i++;
            }
            if (skip<0 && !Store.ReturnOne(type)) return false;
            bool mixing=pending.Contains(WorkPlace.Board);
            var prior=Current;
            int size=Pending;
            for (i=0;i<size;i++)
            {
                var job=pending.Dequeue();
                if (i!=skip && (!mixing || Pantry(job))) pending.Enqueue(job);
            }
            if (Current!=prior)
            {
                Cook.Stop();
                waiting=false;
            }
            Suggest();
            return true;
        }

        public void Cancel()
        {
            Store.Collecting=-1;
            pending.Clear();
            waiting = false;
            Cook.Stop();
            Suggest();
        }
        public void Walk(float x, float z)
        {
            if (!CanRoute || IsWorking) return;
            Store.Collecting=-1;
            pending.Clear();
            waiting = false;
            Cook.Walk(x,z);
        }

        // Only the ingredient under the finger, up to the visible recipe.
        // A selected clue lists its ingredients. Never infer the ratios of unselected secrets.
        public int Missing(WorkPlace bin)
        {
            if (!Pantry(bin) || !Store.CanMix) return 0;
            var recipe = Guide;
            if (recipe==null || (recipe!=Store.Trial && !Store.Known(recipe.Id))) return 0;
            var ingredient = Type(bin);
            return Math.Max(0, Measure(recipe.Ingredients,ingredient) - Measure(Plan,ingredient));
        }

        public bool MeasureBin(WorkPlace bin)
        {
            if (!Pantry(bin) || !CanRoute) return false;
            if (!Store.CanMix) return Queue(bin); // Reuse the current oven or tray prompt.
            int amount = Missing(bin);
            if (amount==0) return Deny("다른 조합은 짧게 눌러요");
            if (Pending+amount>MaxStops) return Deny("가는 길에 다시 담아요");
            for (int i=0; i<amount; i++)
                if (!Queue(bin)) return false;
            return true;
        }

        // While the oven is busy, get just the next ingredients. The owner
        // decides when to spend a pack by starting the kneading step.
        public bool CanGather
        {
            get
            {
                if (!Store.Serving || Pending!=0 || !Store.HandsFree || Store.Space<Store.Portions) return false;
                var recipe=Guide;
                return recipe!=null && (Store.Known(recipe.Id) || recipe==Store.Trial) &&
                    Store.Supplied(recipe.Id,Store.Portions) && !recipe.Ingredients.Matches(Store.Bowl);
            }
        }

        public bool Gather()
        {
            if (!CanGather) return false;
            for(var bin=WorkPlace.Flour;bin<=WorkPlace.Egg;bin++)
                if (Missing(bin)>0 && !MeasureBin(bin)) { Cancel(); return false; }
            return true;
        }

        // A single thumb command schedules the same physical pickups as hand mixing.
        public bool PrepareBatch()
        {
            var recipe=Guide;
            if (!Store.Serving || Pending!=0 || !Store.HandsFree || Store.FreeOven<0 || recipe==null ||
                Store.Space<Store.Portions || !Store.Supplied(recipe.Id,Store.Portions) ||
                !Store.Known(recipe.Id) && recipe!=Store.Trial) return false;
            if (!Store.Bowl.Matches(recipe.Ingredients) && !Gather()) return false;
            if (Queue(WorkPlace.Board) && Queue(WorkPlace.Oven)) return true;
            Cancel();
            return false;
        }

        public static bool TableStop(WorkPlace job) => job>=WorkPlace.Window && job<=WorkPlace.Corner;

        public bool DeliverTo(int table,bool snack)
        {
            if (Pending!=0 || !Store.SetAside(table,snack)) return false;
            return ResumeTable();
        }

        public bool ResumeTable()
        {
            if (Pending!=0 || Store.TableRun<0) return false;
            Cook.Stop();
            if (Store.PickingUp) pending.Enqueue(WorkPlace.PickUp);
            pending.Enqueue(WorkPlace.Window+Store.TableRun);
            Suggest();
            return true;
        }

        public bool Queue(WorkPlace job,int oven=-1)
        {
            Notice = null;
            if (!CanRoute || job == WorkPlace.Floor || pending.Count >= MaxStops) return false;
            if (Store.TableRun>=0) return Deny("먼저 자리에 빵을 가져다줘요");
            if (Service(job))
            {
                if (Store.FloorLevel<(job==WorkPlace.Stockroom ? 1 : 2)) return false;
                if (IsWorking || Pending!=0) return Deny("먼저 하던 일을 마쳐요");
                Cook.Stop();
                pending.Enqueue(job);
                return true;
            }
            if (Store.Hours==ShopHours.Preparing) return Deny("먼저 영업을 시작해요");
            if (Service(Current)) Cancel();
            if (Pantry(job))
            {
                if (waiting || Store.Step == BakeStep.InOven && pending.Contains(WorkPlace.Oven)
                    && !pending.Contains(WorkPlace.Display)) Cancel();
                if (!Store.CanMix) return Deny(Store.Step==BakeStep.Kneading ? "반죽하는 중이에요" :
                    Store.Step==BakeStep.Dough ? "반죽을 오븐에 넣어요" : "먼저 빵을 진열해요");
                var mix = Plan;
                if (!mix.Change(Type(job),1)) return Deny("이 재료는 충분해요");
                if (pending.Contains(WorkPlace.Board)) return Deny("반죽부터 마칠게요");
            }
            else if (job == WorkPlace.Board)
            {
                if (!Store.Serving) return Deny("오늘 주문은 모두 마쳤어요");
                if (!Store.HandsFree || Store.FreeOven<0) return Deny("오븐의 빵부터 꺼내요");
                if (pending.Contains(WorkPlace.Board)) return false;
                if (Store.Trial!=null && !Store.Trial.Ingredients.Matches(Plan))
                    return Deny("숨은 조합의 재료를 확인해요");
                if (BakeryMenu.Match(Plan) == null) return Deny("레시피 노트에서 재료를 확인해요");
            }
            else if (job == WorkPlace.Oven)
            {
                if (Store.Step != BakeStep.Dough && Store.Step != BakeStep.Ready &&
                    Store.Step != BakeStep.Kneading && Store.Step != BakeStep.InOven &&
                    !pending.Contains(WorkPlace.Board)) return Deny("먼저 반죽을 만들어요");
                if (pending.Contains(WorkPlace.Oven)) return false;
                // A tap in the golden window counts even across the room. The
                // queued pickup is lost on a detour, as are all other commands.
                if (oven>=0 && (oven>=Store.OvenCount || !Store.Oven(oven).Ready ||
                    Store.Step!=BakeStep.Ready || pending.Contains(WorkPlace.Board))) return false;
                selectedOven=Store.Step==BakeStep.Ready && !pending.Contains(WorkPlace.Board) ?
                    (oven>=0 ? oven : Store.Focus) : -1;
                pickedAt=selectedOven>=0 ? Store.Elapsed : -1;
                pickedGolden=unanswered=selectedOven>=0 && Store.Oven(selectedOven).Golden;
                Store.Collecting=selectedOven;
            }
            else if (job == WorkPlace.Display)
            {
                if (Store.Step != BakeStep.OnTray && !(pending.Contains(WorkPlace.Oven) &&
                    (Store.Step == BakeStep.Ready || Store.Step == BakeStep.InOven))) return false;
                if (pending.Contains(WorkPlace.Display)) return false;
            }
            else return false;

            if (pending.Count == 0) Cook.Stop();
            pending.Enqueue(job);
            Suggest();
            return true;
        }
        bool Deny(string reason) { Notice = reason; return false; }

        public static string Explain(BakeProblem problem)
        {
            switch (problem)
            {
                case BakeProblem.Locked: return "레시피를 먼저 배워요";
                case BakeProblem.NoRecipe: return "재료의 양을 다시 확인해요";
                case BakeProblem.Supplies: return "재료를 먼저 사 주세요";
                case BakeProblem.Full: return "진열할 자리가 모자라요";
                default: return "먼저 굽던 빵을 진열해요";
            }
        }

        public void Tick(float seconds)
        {
            Cook.Expand(Store.FloorLevel);
            Reached = WorkPlace.Floor;
            Notice = null;
            GoldenTap = -1;
            if (seconds <= 0) return;
            if (unanswered && ClaimedGolden) GoldenTap = Claimed;
            unanswered = false;
            if (!CanRoute)
            {
                if (Cook.Active || Pending > 0) Cancel();
                ReachTime = 0;
                return;
            }
            if (IsWorking)
            {
                ReachTime = Math.Max(0, ReachTime - seconds);
                return;
            }
            if (waiting)
            {
                if (Store.Step == BakeStep.InOven) return;
                waiting = false;
                if (Current == WorkPlace.Oven) Perform(Current);
                return;
            }
            if (Pending > 0 && !Cook.Active) Cook.Approach(Current);
            if (!Cook.Active) return;
            WorkPlace p = Cook.Advance(seconds);
            if (p == WorkPlace.Floor) return;
            if (Pending == 0 || p != Current) { Cancel(); return; }
            if (p == WorkPlace.Oven && Store.Step == BakeStep.InOven)
            {
                // Park at the hearth until done, but don't make a new path on every frame.
                waiting = true;
                return;
            }
            Perform(p);
        }

        bool waiting;
        int selectedOven=-1, pickedAt=-1;
        bool pickedGolden, unanswered;
        void Perform(WorkPlace p)
        {
            pending.Dequeue();
            bool ok;
            if (p==WorkPlace.PickUp) ok=Store.PickUpPlate();
            else if (TableStop(p)) ok=Store.ServePlate(p-WorkPlace.Window);
            else if (Service(p)) ok=true;
            else if (Pantry(p)) ok = Store.Add(Type(p));
            else if (p == WorkPlace.Board) ok = Store.Knead();
            else if (p == WorkPlace.Oven)
            {
                Store.Collecting=-1;
                LastOven=Store.Step==BakeStep.Dough ? Store.FreeOven : selectedOven>=0 ? selectedOven : Store.Focus;
                ok=Store.UseOven(selectedOven,pickedAt);
            }
            else ok = p == WorkPlace.Display && Store.Display();
            if (!ok)
            {
                Deny(p == WorkPlace.Board ? Explain(Store.Problem) : "다시 골라 주세요");
                Cancel();
                return;
            }
            Reached = p;
            Actions++;
            ReachTime = Pantry(p) ? .27f : .36f;
            Suggest();
        }
    }
}
