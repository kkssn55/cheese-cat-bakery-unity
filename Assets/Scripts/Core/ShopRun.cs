using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // Taps mark real stops. Only reaching the correct counter can change ingredients or bread.
    // A floor tap replaces unstarted stops. A queued pickup is a plan, not paid stock.
    public sealed class ShopRun
    {
        readonly Queue<WorkPlace> pending = new Queue<WorkPlace>(12);
        public readonly BakeryBusiness Store;
        public readonly ShopFloor Cook = new ShopFloor();
        public WorkPlace Reached { get; private set; }
        public WorkPlace Star { get; private set; }
        public float ReachTime { get; private set; }
        public int Pending => pending.Count;
        public bool IsWorking => ReachTime > 0 || Store.Step == BakeStep.Kneading;
        public bool CanRoute => Store.Hours != ShopHours.Closed && !Store.CanClose;
        public bool CanChangeOrder => Pending == 0 && !Cook.Active && !IsWorking;
        public WorkPlace Current => pending.Count != 0 ? pending.Peek() : WorkPlace.Floor;
        public string Notice { get; private set; }

        public int Actions { get; private set; }
        public ShopRun(BakeryBusiness store) { Store = store; Suggest(); }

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

        public WorkPlace Suggest()
        {
            Star = WorkPlace.Floor;
            if (!CanRoute || IsWorking || Store.OnDisplay == Store.Capacity) return Star;
            var b = Store;
            if (b.Step == BakeStep.OnTray) return Star = WorkPlace.Display;
            if (b.Step == BakeStep.Dough || b.Step == BakeStep.Ready) return Star = WorkPlace.Oven;
            if (!b.Serving || b.NextBake() == null || b.Count > 0 && b.OnDisplay + b.Count >= b.Capacity)
                return Star;
            var chosen = Plan;
            var match = Recipe.Match(chosen);
            Mix recipe = b.Pinned.Ingredients;
            if (match != null && (recipe.Matches(chosen) || chosen.flour > recipe.flour ||
                chosen.egg > recipe.egg || chosen.milk > recipe.milk))
                return Star = b.Step == BakeStep.Empty ? WorkPlace.Board : WorkPlace.Floor;
            if (chosen.flour < recipe.flour) return Star = WorkPlace.Flour;
            if (chosen.milk < recipe.milk) return Star = WorkPlace.Milk;
            if (chosen.egg < recipe.egg) return Star = WorkPlace.Egg;
            return Star;
        }

        public void Cancel()
        {
            pending.Clear();
            waiting = false;
            Cook.Stop();
            Suggest();
        }
        public void Walk(float x, float z)
        {
            if (!CanRoute || IsWorking) return;
            pending.Clear();
            waiting = false;
            Cook.Walk(x,z);
        }

        public bool Queue(WorkPlace job)
        {
            Notice = null;
            if (!CanRoute || job == WorkPlace.Floor || pending.Count >= 11) return false;
            if (Pantry(job))
            {
                if (waiting) Cancel();
                if (!Store.CanMix) return Deny("먼저 손에 든 쟁반을 놓아요");
                var mix = Plan;
                if (!mix.Change(Type(job),1)) return Deny("이 재료는 충분해요");
                if (pending.Contains(WorkPlace.Board)) return Deny("반죽부터 마칠게요");
            }
            else if (job == WorkPlace.Board)
            {
                if (!Store.Serving) return Deny("오늘 주문은 모두 마쳤어요");
                if (Store.Step != BakeStep.Empty) return Deny("화덕의 빵부터 진열해요");
                if (pending.Contains(WorkPlace.Board)) return false;
                if (Recipe.Match(Plan) == null) return Deny("레시피 노트에서 재료를 확인해요");
            }
            else if (job == WorkPlace.Oven)
            {
                if (Store.Step != BakeStep.Dough && Store.Step != BakeStep.Ready &&
                    Store.Step != BakeStep.Kneading && Store.Step != BakeStep.InOven &&
                    !pending.Contains(WorkPlace.Board)) return Deny("먼저 반죽을 만들어요");
                if (pending.Contains(WorkPlace.Oven)) return false;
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
                case BakeProblem.Funds: return "재료비가 모자라요";
                case BakeProblem.Full: return "진열할 자리가 모자라요";
                default: return "먼저 굽던 빵을 진열해요";
            }
        }

        public void Tick(float seconds)
        {
            Reached = WorkPlace.Floor;
            Notice = null;
            if (seconds <= 0) return;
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
        void Perform(WorkPlace p)
        {
            pending.Dequeue();
            bool ok;
            if (Pantry(p)) ok = Store.Add(Type(p));
            else if (p == WorkPlace.Board) ok = Store.Knead();
            else if (p == WorkPlace.Oven) ok = Store.UseOven();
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
