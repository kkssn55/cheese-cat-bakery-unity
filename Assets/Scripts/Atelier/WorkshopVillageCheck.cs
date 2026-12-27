#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        internal TownControls WalkingInput => gestures;
        internal Transform Neighbour(int i) => walkers[i];
    }

    public sealed partial class WorkshopEntry
    {
        int villageInk;

        void TapBuilding(int id)
        {
            var p=bakery.Door(id);
            Need(Safe.Contains(p) && !HitsHud(p) && bakery.Destination(p)==id,"Village door obscured "+id);
            bakeryInput.Pointer(p,true,false,Safe,HitsHud);
            bakeryInput.Pointer(p,false,true,Safe,HitsHud);
            TickBakery(0);
            Need(!hud.StreetOpen,"Building did not open "+id);
        }

        IEnumerable<string> InspectVillage()
        {
            var shop=new BakeryBusiness();
            shop.StartService();
            owner=new ShopRun(shop);
            hud.InspectBusiness(owner);
            TickBakery(0);
            yield return null;
            ShopClick("Village");
            foreach (var v in Shot("village-first")) yield return v;
            TapBuilding(1);
            Need(hud.Blocked && shop.Branches==0,"A platform tap bought a shop");
            yield return null;
            ShopClick("Close page");
            Need(!hud.Blocked,"No way back from proposed branch");
            Need(shop.Add(Ingredient.Flour) && shop.Add(Ingredient.Milk) && shop.Knead(),"Village dough");
            shop.Advance(shop.Remaining);
            Need(shop.UseOven() && owner.Prepare(Bread.Croissant),"Village prep");
            TickBakery(.05f);
            foreach (var v in Shot("village-entry")) yield return v;
            int pending=owner.Pending;
            string frozen=Serialize(owner);
            ShopClick("Village");
            yield return null;
            var start=bakery.Neighbour(2).position;
            for(int i=0;i<40;i++) TickBakery(.05f);
            Need(Vector3.Distance(start,bakery.Neighbour(2).position)>.5f,"No one crossed the bridge");
            ShopClick("Close page");
            Need(!hud.Blocked && Serialize(owner)==frozen && pending>0 && owner.Pending==pending,
                "A village visit changed the sale, oven, bowl or route");
            TickBakery(.05f);
            Need(shop.Step==BakeStep.InOven && shop.Remaining>0 && Serialize(owner)!=frozen,"Oven never resumed");
            RoundTrip();
            yield return null;
            ShopClick("Village");
            yield return null;
            TapBuilding(0);
            Need(!hud.Blocked && shop.Step==BakeStep.InOven,"Bakery door did not return to the same shop");
            yield return null;
        }

        IEnumerable<string> InspectWalk()
        {
            var scene=bakery.Root.Find("Riverside village");
            var frozen=Serialize(owner);
            ShopClick("Walk");
            Need(hud.Strolling,"Missing village walk");
            var controls=bakery.WalkingInput;
            float before=lens.orthographicSize;
            var mid=new Vector2(Safe.center.x,Screen.height-Safe.center.y);
            var span=new Vector2(60,0);
            controls.Feed(2,mid-span,mid+span,Step);
            controls.Feed(2,mid-1.16f*span,mid+1.16f*span,Step);
            TickBakery(0);
            Need(lens.orthographicSize<before,"Village pinch ignored");
            var eye=lens.transform.position;
            controls.Feed(1,mid,mid,Step);
            controls.Feed(1,mid+Vector2.right*(Safe.width*.23f),mid,Step);
            controls.Feed(0,mid,mid,Step);
            TickBakery(0);
            Need(Vector3.Distance(eye,lens.transform.position)>1,"Village drag ignored");
            foreach (var v in Shot("village-walk")) yield return v;
            controls.Feed(1,mid,mid,Step);
            controls.Feed(1,mid-Vector2.right*(Safe.width*.48f),mid,Step);
            controls.Feed(0,mid,mid,Step);
            TickBakery(.05f);
            foreach (var v in Shot("village-park")) yield return v;
            ShopClick("Walk");
            yield return null;
            ShopClick("Close page");
            Need(hud.Blocked && !hud.StreetOpen && !scene.gameObject.activeSelf,"No dispatch to return to");
            yield return null;
            ShopClick("Street");
            Need(scene==bakery.Root.Find("Riverside village"),"Village rebuilt");
            yield return null;
            TapBuilding(2);
            Need(Serialize(owner)==frozen,"Exploring a shop spent money or stock");
            yield return null;
            ShopClick("Street");
            yield return null;
        }
    }
}
#endif
