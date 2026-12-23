#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        IEnumerable<string> InspectCafe()
        {
            // Two quick taps while the baker is walking. Neither opening nor
            // dismissing the recipe editor may spend the player's ingredients.
            InspectShop(new ShopBook());
            yield return null;
            var s=owner.Store;
            ShopClick("Shop door"); yield return null;
            ShopClick("Buy packs"); yield return null;
            ShopClick("Shop door"); yield return null;
            Reach(WorkPlace.Flour); yield return null;
            string walk=Serialize(owner);
            Reach(WorkPlace.Flour,true); yield return null;
            foreach(var v in Shot("81-queued-excess")) yield return v;
            ShopClick("Mix recipe"); yield return null;
            foreach(var v in Shot("82-choose-bread")) yield return v;
            ShopClick("Choose mix Croissant"); yield return null;
            ShopClick("Add Milk"); yield return null;
            foreach(var v in Shot("83-new-formula")) yield return v;
            ShopClick("Close page"); yield return null;
            Need(walk==Serialize(owner) && owner.Pending==1,"Dismissed draft spent the walk");
            Reach(WorkPlace.Flour,true); yield return null;
            ShopClick("Fit recipe"); yield return null;
            ShopClick("Start mix"); yield return null;
            Need(s.Materials==0 && owner.Pending==3,"Committed an instant loaf");
            foreach(var v in ShopWait(480,()=>s.Step==BakeStep.InOven)) yield return v;
            Need(s.Materials==75 && s.Packs(Bread.Loaf)==0,"Duplicate deduction on correction");
            RoundTrip();

            var ready=new ShopBook { floor=2, openingPantry=25, materials=25, snacks=1 };
            ready.made[(int)Bread.Loaf]=ready.stock[(int)Bread.Loaf]=1;
            InspectShop(ready);
            yield return null;
            s=owner.Store;
            Reach(WorkPlace.Corner,true); yield return null;
            foreach(var v in Shot("84-reservation")) yield return v;
            ShopClick("Set menu"); yield return null;
            ShopClick("Choose mix Loaf"); yield return null;
            ShopClick("Close page"); yield return null;
            Need(s.TableMenu(2)==Bread.Loaf && s.Elapsed==0,"Reservation did not stick");
            ShopClick("Shop door"); yield return null;
            foreach(var v in ShopWait(8)) yield return v;
            foreach(var v in Shot("85-window-seats")) yield return v;
            Reach(WorkPlace.Corner,true); yield return null;
            ShopClick("Treat"); yield return null;
            foreach(var v in Shot("86-tea-order")) yield return v;
            ShopClick("Serve table"); yield return null;
            Need(s.TableRun==2 && s.PickingUp && s.OnDisplay==0 && s.Sales==0,"Missing reservation");
            foreach(var v in ShopWait(260,()=>!s.PickingUp)) yield return v;
            foreach(var v in ShopWait(28)) yield return v;
            RoundTrip();
            foreach(var v in Shot("87-serving")) yield return v;
            foreach(var v in ShopWait(400,()=>s.TableGuests==1)) yield return v;
            Need(s.Sales==66 && s.TableIncome==66 && s.UnitsSold==1 && s.Snacks==0 &&
                s.TableRun<0 && s.Served==0,"Single table did not reconcile");
            RoundTrip();
            foreach(var v in Shot("88-served")) yield return v;
            Reach(WorkPlace.Corner,true); yield return null;
            foreach(var v in Shot("89-tea-receipt")) yield return v;
            ShopClick("Table back"); yield return null;
            Debug.Log($"Bakery tea {Screen.width} corrected=75 visits={s.TableGuests} total={s.TableIncome}");
        }
    }
}
#endif
