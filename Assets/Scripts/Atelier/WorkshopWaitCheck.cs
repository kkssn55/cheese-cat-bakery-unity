#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // A day on which the line waits for bread, from the first quiet minute to the receipt: what the
    // guests in line do with their joints has to follow the clock that also takes points off the
    // visit, costs the sale and the town's opinion.
    public sealed partial class WorkshopEntry
    {
        // Runs after every step of the shop.
        Action watched;

        // How the guest of one visit held themselves on average: how far the ears hang out, the pitch of the
        // head (more is lower), its height above the floor and how often they stepped on the spot or
        // looked round to the door.
        struct Bearing { public float ears, pitch, height, steps, door; }
        Bearing holds;
        IEnumerable<string> Observe(int visit,int steps)
        {
            var sum=new Bearing();
            int place=floor.Line.At(0).Visit==visit ? 0 : 1, seen=0;
            var rig=bakery.GuestRig(SellingFloor.Look(Who(visit)));
            var head=rig.Body.Find("Look");
            Need(head,"No head on "+rig.Body.name);
            foreach(var v in ShopWait(steps,()=>
            {
                Need(floor.Line.At(place).Visit==visit && floor.Line.At(place).Stride==0,"The guest does not stay for the measurement");
                sum.ears+=rig.Soft.Where(one=>one.Part.Kind==SoftKind.Ear).Average(one=>one.Out);
                sum.pitch+=Mathf.DeltaAngle(0,head.localEulerAngles.x);
                sum.height+=head.position.y;
                if (floor.Restless(place)) sum.steps++;
                if (floor.Farewell(place)) sum.door++;
                return ++seen>steps-1;
            })) yield return v;
            holds=new Bearing { ears=sum.ears/seen, pitch=sum.pitch/seen, height=sum.height/seen, steps=sum.steps/seen, door=sum.door/seen };
        }

        // Everybody on the floor, whole on the screen, while somebody walks out past the others.
        void NeedRoom(float apart,ref float nearest)
        {
            var on=new List<(string name,Transform body)>();
            void Add(string name,ShopLine.Guest g)
            {
                if (g.Visit>=0) on.Add((name,Drawn(g.Visit)));
            }
            Add("leaver",floor.Line.Away);
            Add("counter",floor.Line.Counter);
            for(int i=0;i<ShopCheer.Places;i++) Add("place "+i,floor.Line.At(i));
            Need(on.Select(one=>one.body).Distinct().Count()==on.Count,"One figure for two guests");
            foreach(var one in on) Need(one.body.gameObject.activeInHierarchy,"Not drawn: "+one.name);
            for(int i=0;i<on.Count;i++)
                for(int k=i+1;k<on.Count;k++)
                {
                    var gap=on[i].body.position-on[k].body.position;
                    gap.y=0;
                    nearest=Mathf.Min(nearest,gap.magnitude);
                    Need(gap.magnitude>=apart,$"{on[i].name} walks into {on[k].name}: {gap.magnitude:F2}");
                }
        }

        // The head of every guest goes on from where it was a step ago: from the line to the counter, from the
        // shelf to the door and when a tray comes out of the oven.
        readonly Dictionary<Transform,(Quaternion turn,int step)> heads=new Dictionary<Transform,(Quaternion,int)>();
        float headTurn;
        int headStep;
        void NeedSmoothHeads()
        {
            headStep++;
            void Look(ShopLine.Guest g)
            {
                if (g.Visit<0) return;
                var head=Drawn(g.Visit).Find("Look");
                if (heads.TryGetValue(head,out var was) && was.step==headStep-1)
                {
                    float turn=Quaternion.Angle(was.turn,head.localRotation);
                    headTurn=Mathf.Max(headTurn,turn);
                    Need(turn<=20,$"The head of guest {g.Visit+1} jumps by {turn:F1} at {owner.Store.Elapsed}");
                }
                heads[head]=(head.localRotation,headStep);
            }
            Look(floor.Line.Away);
            Look(floor.Line.Counter);
            for(int i=0;i<ShopCheer.Places;i++) Look(floor.Line.At(i));
        }

        IEnumerable<string> InspectWait()
        {
            InspectShop(new ShopBook {day=3,cash=2000,opening=2000,regulars=2});
            yield return null;
            var s=owner.Store;
            const string weary="줄 손님이 지쳤어요", left="기다리던 손님이 갔어요";
            bool Stands(int place) => floor.Line.At(place).Visit>=0 && floor.Line.At(place).Stride==0;
            Need(s.Promote(Bread.Loaf) && s.Refill(Bread.Loaf,6) && s.Open(),"Waiting supplies");
            TickBakery(0);
            heads.Clear();
            headTurn=0;
            watched=NeedSmoothHeads;

            // Two guests who have just come.
            foreach(var v in ShopWait(600,()=>Stands(0) && Stands(1) && s.Customer==BuyerStep.Waiting)) yield return v;
            int first=floor.Line.At(0).Visit, second=floor.Line.At(1).Visit;
            Need(!s.Tired(0) && !s.Tired(1) && !Printed(weary),"Tired at once");
            foreach(var v in Observe(first,60)) yield return v;
            var fresh=holds;
            yield return null; yield return null;
            CheckLine();
            foreach(var v in Shot("162-line-fresh")) yield return v;
            foreach(var v in Film("wait-fresh",Drawn(first),6)) yield return v;

            // Half of the time they have is gone: the shop says so while bread still helps.
            foreach(var v in ShopWait(900,()=>s.Tired(0))) yield return v;
            ShopStep();
            Need(Printed(weary) && s.LeftLine==0,"The owner is not told in time");
            // From here a tray by hand takes 13 seconds, as below.
            Need(s.LineLimit(first)-s.LineWait(0)>=20000,"Too late to bake for them");
            foreach(var v in ShopWait(1200,()=>s.Weariness(0)>=.78f)) yield return v;
            foreach(var v in Observe(first,180)) yield return v;
            var worn=holds;
            Debug.Log($"Bakery wait {Screen.width} bearing {Who(first)} ears={fresh.ears:F1}/{worn.ears:F1} pitch={fresh.pitch:F1}/{worn.pitch:F1} " +
                $"height={fresh.height:F3}/{worn.height:F3} steps={fresh.steps:F2}/{worn.steps:F2} door={fresh.door:F2}/{worn.door:F2}");
            Need(worn.ears>=fresh.ears+10,"The ears do not sink");
            Need(worn.pitch>=fresh.pitch+10 && worn.height<=fresh.height-.01f,"The head does not sink");
            Need(fresh.steps==0 && fresh.door==0 && worn.steps>=.3f && worn.door>0,"The wait is not seen in their steps");
            yield return null; yield return null;
            CheckLine();
            foreach(var v in Shot("163-line-tired")) yield return v;
            foreach(var v in Film("wait-tired",Drawn(first),6)) yield return v;

            // Nobody bakes. The first one goes home past the others and tells the town.
            int opinions=s.Opinions, missed=s.Missed, sales=s.Sales;
            float nearest=float.PositiveInfinity, turned=0;
            Vector3 before=Vector3.zero;
            int walked=0;
            void Follow()
            {
                NeedSmoothHeads();
                NeedRoom(.72f,ref nearest);
                if (floor.Line.Away.Visit<0) { walked=0; return; }
                var body=Drawn(floor.Line.Away.Visit);
                var step=body.position-before;
                step.y=0;
                if (walked++>0 && step.sqrMagnitude>1e-8f)
                {
                    Need(step.magnitude<.12f,$"The leaver jumps {step.magnitude:F2}");
                    turned=Mathf.Max(turned,Vector3.Angle(step,body.forward));
                    Need(Acceptance.HeadingMatches(turned),$"The leaver walks off by {turned:F1}");
                }
                before=body.position;
            }
            foreach(var v in ShopWait(600,()=>s.LeftLine==1)) yield return v;
            Need(s.Gone(first) && floor.Line.Away.Visit==first && Printed(left),"Somebody is gone without a word");
            Need(s.Opinions==opinions+1 && s.Missed==missed && s.Sales==sales && s.Satisfaction<50 && s.InLine(0)==second,"What the town hears");
            RoundTrip();
            watched=Follow;
            foreach(var v in Film("wait-gone",Drawn(first),6)) yield return v;
            foreach(var v in ShopWait(120,()=>floor.Line.Away.Visit<0)) yield return v;
            watched=NeedSmoothHeads;

            // The next one goes too, and whoever stands behind lets them by.
            foreach(var v in ShopWait(900,()=>s.LeftLine==2)) yield return v;
            int next=floor.Line.Away.Visit;
            watched=Follow;
            foreach(var v in ShopWait(60,()=>floor.Line.Away.Z<.9f)) yield return v;
            Need(next==second && Stands(0) && Printed(left),"Nobody lets them by");
            yield return null; yield return null;
            Outline(Drawn(next),"leaver");
            Outline(Drawn(floor.Line.At(0).Visit),"guest who steps aside");
            foreach(var v in Shot("164-gives-up")) yield return v;
            foreach(var v in ShopWait(120,()=>floor.Line.Away.Visit<0)) yield return v;
            watched=NeedSmoothHeads;
            Debug.Log($"Bakery wait {Screen.width} way out left={s.LeftLine} apart={nearest:F2} heading={turned:F1} opinion={s.Satisfaction}");

            // Bread at last. It turns the heads in line, and the next guest pays for it, but does not forget.
            foreach(var v in GoldenTray(Bread.Loaf,3)) yield return v;
            foreach(var v in ShopWait(200,()=>s.Step==BakeStep.OnTray)) yield return v;
            Reach(WorkPlace.Display);
            foreach(var v in ShopWait(240,()=>s.Step==BakeStep.Empty)) yield return v;
            int served=s.Served;
            foreach(var v in ShopWait(300,()=>s.Served>served && s.Customer==BuyerStep.Looking && s.Stood>0)) yield return v;
            int guest=s.Completed, cost=BakeryBusiness.LineCost(s.Stood,s.LineLimit(guest));
            // The same shop, had this guest just come in at the door.
            var book=s.Snapshot();
            book.ledger.stood=0;
            Need(BakeryBusiness.TryRestore(book,out var twin),"The same shop without the wait");
            served=s.Served;
            foreach(var v in ShopWait(200,()=>s.Served>served)) yield return v;
            for(int i=0;i<200 && twin.Served==served;i++) twin.Advance(33);
            Need(cost>=4 && twin.Served==s.Served && twin.Sales==s.Sales && twin.LastScore-s.LastScore==cost,
                $"The wait costs {twin.LastScore}-{s.LastScore}, not {cost}");
            Debug.Log($"Bakery wait {Screen.width} sale guest={guest+1} stood={s.LastScore}/{twin.LastScore} cost={cost}");
            RoundTrip();

            watched=null;
            Debug.Log($"Bakery wait {Screen.width} heads turn={headTurn:F1}");

            // The evening: who went home is on the receipt, and the town's opinion has moved.
            s.Advance(s.TimeLeft-1);
            ShopStep(); yield return null;
            Need(s.Hours==ShopHours.Closed && s.LeftLine>=2 && Printed($"기다리다 간 손님 {s.LeftLine}명"),"The receipt forgets them");
            Need(s.Opinions==s.LeftLine+s.Served+s.Missed,"An opinion is lost");
            foreach(var v in Shot("165-wait-receipt")) yield return v;
            RoundTrip();
            Debug.Log($"Bakery wait {Screen.width} receipt left={s.LeftLine} served={s.Served} sales={s.Sales} opinion={s.Satisfaction} " +
                $"reputation={s.OpeningRating}/{s.Reputation}");

            // Less motion: the same clock and the same bearing, without steps, turned heads or a walk out.
            InspectShop(new ShopBook {day=3,cash=2000,opening=2000,regulars=2});
            yield return null;
            s=owner.Store;
            floor.Calm=true;
            Need(s.Promote(Bread.Loaf) && s.Refill(Bread.Loaf,1) && s.Open(),"Calm supplies");
            TickBakery(0);
            watched=()=>Need(floor.Line.Away.Visit<0 && !floor.Restless(0) && !floor.Restless(1) && !floor.Farewell(0) && !floor.Farewell(1),
                "Less motion still fidgets");
            foreach(var v in ShopWait(1500,()=>s.Weariness(0)>=.8f)) yield return v;
            foreach(var v in Observe(floor.Line.At(0).Visit,30)) yield return v;
            Need(holds.pitch>=fresh.pitch+8,"Less motion hides the wait");
            foreach(var v in ShopWait(600,()=>s.LeftLine==1)) yield return v;
            ShopStep();
            watched=null;
            floor.Calm=false;
            RoundTrip();
            Debug.Log($"Bakery wait {Screen.width} complete shots=4 strips=3 calm={holds.steps+holds.door:F1}");
        }
    }
}
#endif
