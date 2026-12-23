#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // The way from the icon to the first guests, as a player goes it. The other checks set up a shop of
    // their own and step it by hand. Here nothing is set up: Awake takes the way it takes on a phone,
    // the book comes from PlayerPrefs, Update runs the shop, and the check only looks at the frame that
    // was drawn and presses the buttons a player sees. Tools/CI/check_player.sh starts the game twice
    // with one empty home folder: -bakery-first-visit has no save, -bakery-return-visit finds its save.
    public sealed partial class WorkshopEntry
    {
        const int VisitRate=30;
        bool visiting, returning, savedBefore;
        int visitShots, visitTaps;

        // isolated stays false, so everything after this is the start of the ordinary game.
        void PrepareVisit(string[] args)
        {
            returning=args.Contains("-bakery-return-visit");
            visiting=returning || args.Contains("-bakery-first-visit");
            if (!visiting) return;
            savedBefore=PlayerPrefs.HasKey(StoreKey) || PlayerPrefs.HasKey(StoreBackup);
            // A window has no cutouts. It reports those of the phone, the same as in the other checks.
            float inset=Screen.width==Acceptance.CompactWidth ? Acceptance.CompactCutout : Acceptance.WideCutout;
            testSafe=new Rect(inset,Acceptance.BottomInset,Screen.width-2*inset,Screen.height-Acceptance.BottomInset);
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            Application.runInBackground=true;
            // The software renderer of the build machine is slow. Every frame still counts as a thirtieth
            // of a second, and Update gets it from Unity as always.
            Time.captureDeltaTime=1f/VisitRate;
            captures=Environment.GetEnvironmentVariable("BAKERY_FRAMES");
            Directory.CreateDirectory(Path.Combine(captures,"visit"));
            Directory.CreateDirectory(Path.Combine(captures,"review"));
        }

        // One step for each frame of the running game, after it has been drawn.
        IEnumerator Visit()
        {
            var steps=(returning ? ReturnVisit() : FirstVisit()).GetEnumerator();
            var drawn=new WaitForEndOfFrame();
            frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            for(;;)
            {
                yield return drawn;
                bool more;
                try
                {
                    if (swaying!=null) MeasureSway();
                    more=steps.MoveNext();
                }
                catch (Exception e)
                {
                    Debug.LogError("Bakery check failed "+e);
                    Application.Quit(1);
                    yield break;
                }
                if (more) continue;
                Application.Quit(0);
                yield break;
            }
        }

        IEnumerable<string> Until(string what,int frames,Func<bool> there)
        {
            for(int i=0;i<frames && !there();i++) yield return null;
            Need(there(),$"{what} does not happen within {frames} frames: {owner.Store.Hours}, {owner.Store.Step}, " +
                $"{owner.Store.Customer}, line {floor.Line.At(0).Visit} {floor.Line.At(1).Visit}");
        }

        // A finger on the middle of a button. It has to say what the player is looking for, and nothing
        // may lie on top of it.
        void Touch(string id,params string[] words)
        {
            var button=hud.Safe.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name==id);
            Need(button && button.IsInteractable(),"No button to press: "+id);
            Need(button.GetComponentsInChildren<Text>().Any(t=>words.Contains(t.text)),$"{id} does not say {string.Join(" or ",words)}");
            var finger=new PointerEventData(EventSystem.current) { position=BoundsOf(button).center };
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(finger,hits);
            Need(hits.Count>0 && hits[0].gameObject==button.gameObject,"Something covers "+id);
            ExecuteEvents.Execute(button.gameObject,finger,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject,finger,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject,finger,ExecuteEvents.pointerClickHandler);
            visitTaps++;
        }

        void Photo(string name)
        {
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            var pixels=frame.GetPixels32();
            Need(pixels.Count(c=>c.r>248 && c.b>248 && c.g<10)<=Acceptance.MaxMissingShaderPixels,"Missing shader "+name);
            Need(pixels.Where((c,i)=>i%149==0).Select(c=>c.r).Distinct().Count()>=Acceptance.MinRedLevels,"Blank "+name);
            CheckLayout();
            File.WriteAllBytes(Path.Combine(captures,"visit",name+".png"),frame.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(captures,"review",name+".jpg"),frame.EncodeToJPG(88));
            visitShots++;
        }

        static CustomerKind Who(int visit) => BakeryBusiness.KindAt(visit);
        Transform Drawn(int visit) => bakery.GuestRig(SellingFloor.Look(Who(visit))).Body;
        static SwayTrace[] Watch() => Enum.GetValues(typeof(CustomerKind)).Cast<object>().Select(k=>new SwayTrace()).ToArray();

        // These two stand in line: drawn, on the screen, not behind the furniture and under no button.
        bool InLine(int first,int second) =>
            floor.Line.At(0).Visit==first && floor.Line.At(0).Stride==0 &&
            floor.Line.At(1).Visit==second && floor.Line.At(1).Stride==0;
        void NeedLine(int first,int second)
        {
            Need(InLine(first,second),$"Expected guests {first+1} and {second+1} in line, not " +
                $"{floor.Line.At(0).Visit+1} and {floor.Line.At(1).Visit+1}");
            Need(Who(first)!=Who(second) && Drawn(first)!=Drawn(second),"One figure for two guests");
            CheckLine();
        }

        // Ears, clothes and what they carry, while they came in and while they stood. The limits are
        // those of the checks in WorkshopSwayCheck.
        void NeedSway(int visit)
        {
            var kind=Who(visit);
            var t=swaying[(int)kind];
            bool dressed=bakery.GuestRig(SellingFloor.Look(kind)).Soft.Any(one=>one.Part.Kind==SoftKind.Cloth);
            Debug.Log($"Bakery visit {Screen.width} guest={visit+1} {kind} ear={t.ear:F1} cloth={t.cloth:F1} kept={t.kept:F1} " +
                $"standing={t.idle:F1} rest={t.rest:F2} steps={t.steps}");
            Need(t.ear>=5,$"The ears of {kind} are stiff {t.ear:F1}");
            Need(t.kept>=2,$"What {kind} carries is stiff {t.kept:F1}");
            Need(!dressed || t.cloth>=4,$"The clothes of {kind} are stiff {t.cloth:F1}");
            Need(t.idle>=5,$"{kind} stands in line like a statue {t.idle:F1}");
            Need(t.rest<=3,$"{kind} never comes to rest {t.rest:F1}");
        }

        // The practice rounds belong to the ordinary check alone. A player gets their guests from the shop.
        void NeedShop()
        {
            Need(!isolated && managing && !readOnlyBook,"Not the start of the game");
            Need(view==null && counter==null,"The practice rounds are open");
            Need(!floor.Calm,"The device asks for less motion");
        }

        IEnumerable<string> FirstVisit()
        {
            var s=owner.Store;
            NeedShop();
            Need(!savedBefore,"The first visit found a save");
            Need(s.Day==1 && s.Cash==500 && s.TotalPacks==0 && s.Hours==ShopHours.Preparing && !hud.Blocked,"Not a new shop");
            swaying=Watch();

            // Nothing has been pressed. The second guest is filmed on the way in.
            var second=floor.Line.At(1);
            foreach(var v in Until("The second guest at the door",90,()=>second.Visit==1 && second.Stride>.6f)) yield return v;
            Photo("visit-1-start");
            foreach(var v in Film("visit-film-second",Drawn(1),3)) yield return v;
            foreach(var v in Until("Two guests before opening",150,()=>InLine(0,1))) yield return v;
            NeedLine(0,1);
            Need(Printed("손님 둘이 기다려요") && bakery.Visitor==null && s.Elapsed==0,"The morning does not wait");
            Debug.Log($"Bakery visit {Screen.width} start taps={visitTaps} line={Who(0)},{Who(1)}");
            foreach(var v in Until("Both guests twitch an ear",600,()=>swaying[(int)Who(0)].idle>=5 && swaying[(int)Who(1)].idle>=5)) yield return v;
            NeedSway(0);
            NeedSway(1);
            Photo("visit-2-morning");

            // The big button at the lower right leads through the first purchase and the opening.
            Touch("Shop door","재료 사기"); yield return null; yield return null;
            Need(hud.Blocked && s.Cash==500,"The first basket");
            Touch("Buy packs","195G 구입"); yield return null; yield return null;
            Need(!hud.Blocked && s.CanOpen && s.Cash==305,"The first purchase");
            Touch("Shop door","영업 시작");
            Need(s.Hours==ShopHours.Open,"The door stays closed");
            int opened=visitTaps;
            // The guest who was second stays in line. Whatever moved before is forgotten.
            swaying=Watch();
            yield return null;
            Touch("Shop door","한 판 준비");

            // The first guest goes to the counter, the second moves up, the third comes in and is filmed.
            var third=floor.Line.At(1);
            foreach(var v in Until("The third guest at the door",150,()=>(third=floor.Line.At(1)).Visit==2 && third.Stride>.6f)) yield return v;
            foreach(var v in Film("visit-film-third",Drawn(2),3)) yield return v;
            foreach(var v in Until("The second and third guest in line",180,()=>InLine(1,2) && s.Customer==BuyerStep.Waiting)) yield return v;
            NeedLine(1,2);
            Need(floor.Line.Counter.Visit==0 && bakery.Visitor==Drawn(0) && s.Wanted!=Bread.None,"Nobody at the counter");
            Photo("visit-3-line");
            Debug.Log($"Bakery visit {Screen.width} open taps={opened} counter={Who(0)} line={Who(1)},{Who(2)} ms={s.Elapsed}");

            // Both stand there while the first bread is in the oven. The one who twitches the ear on the
            // side of the camera is filmed.
            int Twitching()
            {
                for(int visit=1;visit<=2;visit++)
                {
                    if (swaying[(int)Who(visit)].quiet<15) continue;
                    var near=bakery.GuestRig(SellingFloor.Look(Who(visit))).Soft.Where(one=>one.Part.Kind==SoftKind.Ear)
                        .OrderBy(one=>Vector3.Dot(one.Joint.position,lens.transform.forward)).First();
                    if (near.Out>0) return visit;
                }
                return -1;
            }
            foreach(var v in Until("A guest in line twitches an ear",420,()=>Twitching()>0)) yield return v;
            foreach(var v in Film("visit-film-waiting",Drawn(Twitching()),2,.46f,.98f)) yield return v;
            foreach(var v in Until("The first bread",600,()=>s.Step==BakeStep.Ready)) yield return v;
            Need(InLine(1,2),"Somebody left the line before the first bread");
            NeedSway(1);
            NeedSway(2);
            swaying=null;

            Touch("Shop door","꺼내기","지금 꺼내기");
            foreach(var v in Until("The first sale",240,()=>s.Served==1)) yield return v;
            foreach(var v in Until("The thanks of the first guest",30,()=>floor.Line.Counter.Stride==0 && s.VisitTime>-BakeryBusiness.Exit*.86f)) yield return v;
            Need(s.Missed==0 && s.Sales>0 && s.Goal(0),"The first receipt");
            Photo("visit-4-sale");
            // Bread is left, so this guest pays a second after arriving. The game ends before that.
            foreach(var v in Until("The second guest at the counter",240,()=>floor.Line.Counter.Visit==1 && s.Customer==BuyerStep.Looking)) yield return v;
            Need(bakery.Visitor==Drawn(1),"Another guest came to the counter");
            Debug.Log($"Bakery visit {Screen.width} sale taps={visitTaps} ms={s.Elapsed} sales={s.Sales} cash={s.Cash} next={Who(1)}");
            Debug.Log($"Bakery visit {Screen.width} first complete shots={visitShots} strips=3");
        }

        IEnumerable<string> ReturnVisit()
        {
            var s=owner.Store;
            NeedShop();
            Need(savedBefore,"The first visit was not saved");
            Need(s.Day==1 && s.Hours==ShopHours.Open && s.Served==1 && s.Sales>0 && !hud.Blocked,"Another shop came back");
            yield return null;
            // Everybody is where they were: nobody comes in at the door again.
            Need(floor.Line.Counter.Visit==1 && bakery.Visitor==Drawn(1),"The second guest went home");
            NeedLine(2,3);
            Photo("visit-5-again");
            Debug.Log($"Bakery visit {Screen.width} again day={s.Day} sales={s.Sales} cash={s.Cash} line={Who(2)},{Who(3)}");

            // Switched off while the game was in the background, as on a phone.
            PlayerPrefs.SetInt(TownEntry.ReducedKey,1);
            OnApplicationPause(true);
            OnApplicationPause(false);
            Need(floor.Calm,"Less motion is not read on return");
            yield return null; yield return null;
            float calm=0;
            for(int i=0;i<120;i++)
            {
                for(int look=0;look<=SellingFloor.Look(CustomerKind.Foodie);look++)
                    foreach(var one in bakery.GuestRig(look).Soft)
                        if (one.Joint.gameObject.activeInHierarchy) calm=Mathf.Max(calm,Mathf.Max(Mathf.Abs(one.Out),Mathf.Abs(one.Side)));
                yield return null;
            }
            Need(calm==0,"Less motion still swings "+calm);
            Debug.Log($"Bakery visit {Screen.width} return complete shots={visitShots} calm={calm:F1}");
        }
    }
}
#endif
