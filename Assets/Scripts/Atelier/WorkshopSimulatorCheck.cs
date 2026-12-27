#if UNITY_IOS && BAKERY_SIMULATOR_REVIEW && !UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // The simulator first runs the normal launch, pause, return and restart.
    // Only the separate review launch is isolated from those saved books.
    public sealed partial class WorkshopEntry
    {
        partial void ConfigureCheck()
        {
            var folder=Path.Combine(Application.persistentDataPath,"BakerySimulatorReview");
            if (!Directory.Exists(folder)) return;
            isolated=true;
            testSafe=Screen.safeArea;
            StartCoroutine(SimulatorReview(folder));
        }

        IEnumerator SimulatorReview(string folder)
        {
            // Wait until the first landscape frame and the event system are ready.
            yield return new WaitForSecondsRealtime(1);
            testSafe=Screen.safeArea;
            Need(testSafe.width>testSafe.height && testSafe.height>0,"Missing landscape safe area");
            TickBakery(0);

            IEnumerator Hold(string name)
            {
                // simctl captures the display. It removes the marker after the
                // PNG has been written, so no tap can race the compositor.
                yield return null;
                yield return new WaitForEndOfFrame();
                string marker=Path.Combine(folder,name);
                string size=$"{Screen.width}x{Screen.height}";
                if (hud.StreetOpen)
                {
                    minTouch=minText1080=edgeLeft=float.PositiveInfinity;
                    edgeRight=float.NegativeInfinity;
                    CheckVisibleHud(Mathf.Max(1,Screen.dpi/160));
                    size+=$" safe={Safe.xMin:F0},{Safe.yMin:F0},{Safe.width:F0},{Safe.height:F0}"+
                        $" touchPx={minTouch:F1} text1080={minText1080:F1}"+
                        $" edges={edgeLeft:F0},{Screen.width-edgeRight:F0}";
                }
                File.WriteAllText(marker,size);
                while (File.Exists(marker)) yield return new WaitForSecondsRealtime(.1f);
            }

            ShopClick("Village");
            yield return Hold("village-first");
            ShopClick("Head office");
            yield return null;
            ShopClick("Recipes");
            yield return Hold("prep-book");
            ShopClick("Recipe Croissant");
            TickBakery(.05f);
            yield return null;
            ShopClick("Recipes");
            yield return null;
            ShopClick("Recipe Cheese");
            Need(hud.Blocked && owner.Pending==3,"Missing choice or lost pickups");
            yield return Hold("prep-choice");
            ShopClick("Choose Croissant");
            for (int i=0;i<180 && owner.Store.InBowl<3;i++) TickBakery(.05f);
            Need(owner.Store.MixResult?.Id==Bread.Croissant && owner.Store.Materials==0,
                "Croissant was changed or paid for before kneading");
            yield return Hold("prep-ready");

            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.day=12;
            book.cash=book.opening=2000;
            book.equipment=7;
            book.floor=book.staff=book.branches=2;
            Need(BakeryBusiness.TryRestore(book,out var expanded),"Missing village fixture");
            owner=new ShopRun(expanded);
            hud.InspectBusiness(owner);
            TickBakery(0);
            yield return null;
            var frozen=Serialize(owner);
            ShopClick("Village");
            for (int i=0;i<48;i++) TickBakery(WalkStep);
            yield return Hold("village-open");

            float due=Time.realtimeSinceStartup;
            int frames=0;
            foreach (string marker in VillageTour())
            {
                if (marker!=WalkFrame)
                {
                    yield return Hold(marker);
                    due=Time.realtimeSinceStartup;
                    continue;
                }
                frames++;
                due+=WalkStep;
                do { yield return null; } while (Time.realtimeSinceStartup<due);
            }
            Need(frames==WalkLength && hud.StreetOpen && !hud.Strolling && Serialize(owner)==frozen,
                "Incomplete walk or changed ledger while exploring");
            yield return Hold("village-back");
        }
    }
}
#endif
