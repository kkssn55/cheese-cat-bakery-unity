#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        bool Printed(string words) => hud.Safe.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(words));
        int Lit(string model) => bakery.Root.GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith(model));

        // Mix by hand in the rules, then bake, fetch and set down with real taps in the shop.
        IEnumerable<string> GoldenTray(Bread id,int count)
        {
            var s=owner.Store;
            Need(s.SetPlan(id),"Golden tray plan");
            var mix=BakeryMenu.Get(id).Ingredients;
            for(int i=0;i<3;i++)
                for(int n=ShopRun.Measure(mix,(Ingredient)i);n>0;n--) Need(s.Add((Ingredient)i),"Golden tray ingredient");
            Need(s.SetPortions(count),"Golden tray dough");
            Reach(WorkPlace.Board);
            foreach(var v in ShopWait(300,()=>s.Step==BakeStep.Dough)) yield return v;
            Reach(WorkPlace.Oven);
            foreach(var v in ShopWait(200,()=>s.Step==BakeStep.InOven)) yield return v;
            foreach(var v in ShopWait(420,()=>s.Oven(0).Golden)) yield return v;
            int row=floor.GoldenRow;
            Reach(WorkPlace.Oven);
            Need(owner.ClaimedGolden,"A tap in time is not kept");
            // The first step after the tap already answers it, wherever Cheese stands.
            ShopStep();
            Need(floor.Praise && Printed("황금 타이밍!"),"A tap in time has no answer");
            Need(floor.Calm || Lit("Twinkle")>=6,"No sparks at the oven");
            Need(s.Step!=BakeStep.OnTray || floor.GoldenRow==row+1,"The answer and the tray disagree");
        }

        // The answers of the shop floor. They must follow what really happened and leave every
        // sum, clock and touch target alone.
        IEnumerable<string> InspectJoy()
        {
            InspectShop(new ShopBook {day=3,cash=2000,opening=2000,regulars=2});
            yield return null;
            var s=owner.Store;
            var order=new int[BakeryMenu.Slots];
            order[(int)Bread.Pudding]=1;
            Need(s.Promote(Bread.Loaf) && s.Refill(Bread.Loaf,6) && s.Open(),"Joy supplies");
            TickBakery(0);

            // Three guests without bread: one at the counter and two behind, each a whole figure.
            foreach(var v in ShopWait(900,()=>floor.Line.At(1).Visit>=0 && floor.Line.At(1).Stride==0 &&
                floor.Line.At(0).Stride==0 && s.Customer==BuyerStep.Waiting)) yield return v;
            foreach(var v in ShopWait(24)) yield return v;
            // The renderer has to have seen them once.
            yield return null; yield return null;
            CheckLine();
            foreach(var v in Shot("134-waiting-line")) yield return v;

            foreach(var v in GoldenTray(Bread.Loaf,2)) yield return v;
            foreach(var v in ShopWait(5)) yield return v;
            Need(Lit("Twinkle")>=6 && s.OnDisplay==0,"No sparks at the oven");
            foreach(var v in Shot("135-golden-tap")) yield return v;
            foreach(var v in ShopWait(200,()=>s.Step==BakeStep.OnTray)) yield return v;
            Need(floor.GoldenRow==1 && s.TrayGolden,"First golden tray not counted");
            Reach(WorkPlace.Display);
            foreach(var v in ShopWait(240,()=>s.Step==BakeStep.Empty)) yield return v;
            // The guest is thanked with coins in the air. The money was booked before.
            foreach(var v in ShopWait(200,()=>s.Customer==BuyerStep.Leaving && s.LastSale==Bread.Loaf)) yield return v;
            int cash=s.Cash;
            foreach(var v in ShopWait(11)) yield return v;
            Need(Lit("Coin")>0 && s.Cash==cash && s.LastGolden,"No coins or a changed till");
            foreach(var v in Shot("136-thanks")) yield return v;

            for(int tray=2;tray<=3;tray++)
            {
                foreach(var v in GoldenTray(Bread.Loaf,2)) yield return v;
                foreach(var v in ShopWait(200,()=>s.Step==BakeStep.OnTray)) yield return v;
                foreach(var v in ShopWait(30,()=>!floor.Praise)) yield return v;
                Need(floor.GoldenRow==tray && Printed($"황금빵 {tray}판 연속!"),"Golden row "+floor.GoldenRow);
                if (tray==3) foreach(var v in Shot("137-golden-row")) yield return v;
                Reach(WorkPlace.Display);
                foreach(var v in ShopWait(240,()=>s.Step==BakeStep.Empty)) yield return v;
            }
            foreach(var v in ShopWait(17)) yield return v;
            Need(Lit("Medal")==1,"No medal for three golden trays");
            foreach(var v in Shot("138-medal")) yield return v;

            // A hidden recipe is announced once, by name and picture.
            InspectShop(new ShopBook {day=3,cash=2000,opening=2000});
            yield return null;
            s=owner.Store;
            Need(s.FollowHint(Bread.Pudding) && s.Buy(order) && s.Open(),"Joy trial");
            TickBakery(0);
            Need(floor.Found==Bread.None,"Restored shop repeats a discovery");
            Need(s.Add(Ingredient.Milk) && s.Add(Ingredient.Egg),"Joy trial bowl");
            Reach(WorkPlace.Board);
            foreach(var v in ShopWait(300,()=>s.Step==BakeStep.Kneading)) yield return v;
            foreach(var v in ShopWait(14)) yield return v;
            Need(floor.Found==Bread.Pudding && Printed("발견!") && Lit("New recipe")==1,"Silent discovery");
            foreach(var v in Shot("139-discovery")) yield return v;
            foreach(var v in ShopWait(90)) yield return v;
            Need(floor.Found==Bread.None && Lit("New recipe")==0,"Discovery stays");

            Reach(WorkPlace.Oven);

            // The evening: amber light, the oven is the bright place.
            foreach(var v in ShopWait(4400,()=>s.TimeLeft<=9000)) yield return v;
            foreach(var v in Shot("140-evening")) yield return v;

            // Less motion keeps the words and the star, and drops everything that flies.
            InspectShop(new ShopBook {day=3,cash=2000,opening=2000,regulars=2});
            yield return null;
            s=owner.Store;
            floor.Calm=true;
            Need(s.Promote(Bread.Loaf) && s.Refill(Bread.Loaf,3) && s.Open(),"Calm supplies");
            TickBakery(0);
            foreach(var v in ShopWait(120,()=>s.Customer==BuyerStep.Waiting)) yield return v;
            yield return null; yield return null;
            CheckLine();
            foreach(var v in GoldenTray(Bread.Loaf,3)) yield return v;
            foreach(var v in ShopWait(5)) yield return v;
            Need(Lit("Twinkle")==1,"Less motion must keep the star and drop the sparks "+Lit("Twinkle"));
            foreach(var v in ShopWait(200,()=>s.Step==BakeStep.OnTray)) yield return v;
            Reach(WorkPlace.Display);
            foreach(var v in ShopWait(240,()=>s.Step==BakeStep.Empty)) yield return v;
            foreach(var v in ShopWait(200,()=>s.Customer==BuyerStep.Leaving)) yield return v;
            foreach(var v in ShopWait(11)) yield return v;
            Need(Lit("Coin")==0,"Coins fly with less motion");
            foreach(var v in Shot("141-calm")) yield return v;
            floor.Calm=false;
            RoundTrip();
            Debug.Log($"Bakery season {Screen.width} joy row=3 found=Pudding calm=1");
        }

        // Where a posed guest really is on the screen, vertex by vertex. The mesh behind the coat is
        // switched off and the coat's own bounds are padded for its poses, so neither can tell.
        Rect Outline(Transform model,string name)
        {
            float xMin=float.MaxValue, yMin=float.MaxValue, xMax=float.MinValue, yMax=float.MinValue;
            float guide=ShopHud.EdgeGuide(Screen.dpi/160);
            void Add(Vector3 point)
            {
                var pixel=lens.WorldToScreenPoint(point);
                Need(pixel.z>0 && Safe.Contains(pixel),$"Clipped {name} {pixel}");
                Need(pixel.x>=guide && pixel.x<=Screen.width-guide,$"{name} past the edge guide {pixel}");
                xMin=Mathf.Min(xMin,pixel.x); xMax=Mathf.Max(xMax,pixel.x);
                yMin=Mathf.Min(yMin,pixel.y); yMax=Mathf.Max(yMax,pixel.y);
            }
            // The coat, and what is worn over it.
            var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>();
            Need(skins.Length>0,"No coat on "+name);
            foreach(var skin in skins)
            {
                var joints=skin.bones.Zip(skin.sharedMesh.bindposes,(bone,rest)=>bone.localToWorldMatrix*rest).ToArray();
                var weights=skin.sharedMesh.boneWeights;
                var points=skin.sharedMesh.vertices;
                for(int i=0;i<points.Length;i++)
                {
                    var w=weights[i];
                    Add(joints[w.boneIndex0].MultiplyPoint3x4(points[i])*w.weight0+joints[w.boneIndex1].MultiplyPoint3x4(points[i])*w.weight1+
                        joints[w.boneIndex2].MultiplyPoint3x4(points[i])*w.weight2+joints[w.boneIndex3].MultiplyPoint3x4(points[i])*w.weight3);
                }
            }
            foreach(var part in model.GetComponentsInChildren<Renderer>().Where(r=>r.enabled))
            {
                Need(part.isVisible,$"Not rendered {name} {part.name}");
                if (!skins.Contains(part))
                    foreach(var vertex in part.GetComponent<MeshFilter>().sharedMesh.vertices) Add(part.transform.TransformPoint(vertex));
            }
            return Rect.MinMaxRect(xMin,yMin,xMax,yMax);
        }

        // Everyone in line stands whole on the screen, apart from each other and from the bubble.
        void CheckLine()
        {
            var boxes=new List<(string name,Transform model,Rect box)>();
            for(int i=0;i<ShopCheer.Places;i++)
            {
                var g=floor.Line.At(i);
                if (g.Visit<0) continue;
                var model=bakery.Queue(i,SellingFloor.Look(BakeryBusiness.KindAt(g.Visit)));
                Need(model && model.gameObject.activeInHierarchy && model!=bakery.Visitor,"Guest in line not drawn "+i);
                string name=$"line guest {i}";
                boxes.Add((name,model,Outline(model,name)));
            }
            Need(boxes.Count>0,"Nobody in line");
            var target=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
            var read=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var lensTarget=lens.targetTexture;
            var report=new List<string>();
            try
            {
                lens.targetTexture=target;
                foreach(var (name,model,box) in boxes)
                {
                    float shown=Shown(model,target,read);
                    report.Add($"{name}={shown:F2} {box}");
                    Need(shown>=.6f,$"{name} hidden behind the shop {shown:F2}");
                    foreach(var button in hud.Safe.GetComponentsInChildren<Button>())
                        Need(!box.Overlaps(BoundsOf(button)),$"{button.name} covers {name} {box} {BoundsOf(button)}");
                }
            }
            finally
            {
                lens.targetTexture=lensTarget;
                Destroy(target);
                Destroy(read);
            }
            Debug.Log($"Bakery season {Screen.width} line {string.Join(" ",report)}");
        }
    }
}
#endif
