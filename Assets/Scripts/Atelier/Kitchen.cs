using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        readonly bool overhead;
        Transform secondShelf, flourBowl;
        public const float CookScale = .80f;
        public const float SignX = 2.18f;
        public const float Pitch = 51;
        const float PantryTop = .59f;
        public const float OvenFront = -1.25f;
        public const float ShelfHeight = .706f;
        public const float WorkSurface = .224f;

        // Back wall: ingredients and oven. Centre: a freestanding kneading island.
        // Right aisle: the only route for customers. All furniture is imported art.
        void Kitchen(WorkshopArt art, GameObject room)
        {
            foreach (var part in room.GetComponentsInChildren<MeshFilter>())
            {
                Transform t = part.transform;
                switch (part.name)
                {
                    case "KneadingTable":
                        EggDish(part);
                        FurnishCafe(part,art);
                        t.localPosition += World(ShopFloor.Board + 2.485f,0,ShopFloor.BoardZ - .35f);
                        break;
                    case "Fire":
                    case "Hearth":
                        InstallHearth(t);
                        break;
                    case "Service":
                        t.localPosition += World(.07f,0,.08f);
                        t.localScale = new Vector3(1,1,1.51f);
                        break;
                    case "BackDresser": PantryShelf(part); break;
                    case "Wainscoting": WidenAisle(part); break;
                    case "MarketBasket":
                    case "Lighting":
                        t.gameObject.SetActive(false);
                        break;
                    case "Floorboards": Parquet(part); planks=t; break;
                    case "Saffron": t.localPosition += World(3.75f,0,-.94f); break;
                }
            }
            var fixedArt = art.furniture;
            stations[(int)WorkPlace.Flour]=new Toy(Prop(fixedArt[4],ShopFloor.Flour,PantryTop,ShopFloor.Bins,1.08f,7));
            stations[(int)WorkPlace.Milk]=new Toy(MilkCrate(fixedArt[5]));
            till=new Toy(Prop(fixedArt[0],TillX,ShelfHeight,TillZ,.58f,-27));
            decor[0]=new Toy(Prop(fixedArt[3],4.84f,0,-1.17f,1.61f,-72));
            Prop(art.chalkboard,SignX,0,-2.03f,1.12f,14);
            decor[1]=new Toy(Prop(art.sunflowers,4.92f,0,2.53f,1.13f,-30));
            decor[2]=new Toy(Prop(art.pot,4.89f,0,1.22f,.93f,27));
            decor[3]=till;
            secondShelf = Item("Tray");
            secondShelf.name = "Display extension";
            secondShelf.localScale = new Vector3(2.17f,1.6f,2.69f);
            secondShelf.position = World(2.14f,.543f,1.472f);
            flourBowl = Prop(art.mixingBowl,-3.28f,.564f,1.54f,.49f,-24);
            Garden(art);
            PrepareGrowth(art);
            var pieces=new System.Collections.Generic.List<Transform>();
            foreach(var prop in Root.GetComponentsInChildren<MeshFilter>())
            {
                if(prop.transform.IsChildOf(staff[0]) || prop.transform.IsChildOf(staff[1]) ||
                    prop.name=="Floorboards" || prop.name=="Saffron" || prop.name=="Fire" ||
                    prop.name=="Wainscoting" || prop.name=="Door" || prop.name=="Windows") continue;
                pieces.Add(prop.transform);
            }
            fixedPieces=pieces.ToArray();
        }

        public Transform MixingBowl(GameObject source)
        {
            var bowl=Prop(source,0,0,0,.39f,0);
            bowl.gameObject.SetActive(false);
            return bowl;
        }

        public void FitKitchen(BakeryBusiness store, Rect safe, float width, float height, float dt)
        {
            bool repaint = !sunlight || !sunlight.IsCreated() ||
                secondShelf.gameObject.activeSelf != store.Owns(FitOut.Showcase) ||
                flourBowl.gameObject.activeSelf != store.Owns(FitOut.Mixer) ||
                NeedsRefit(store);
            secondShelf.gameObject.SetActive(store.Owns(FitOut.Showcase));
            flourBowl.gameObject.SetActive(store.Owns(FitOut.Mixer));
            if (repaint) Refit(store);
            if (opening<1)
            {
                opening=store.Hours==ShopHours.Closed ? Mathf.Min(1,opening+dt/OpeningSeconds) : 1;
                OpenWing(opening);
                repaint=opening>=1;
            }
            if (repaint) CatchSunlight();
            // Move the camera, never the input hit geometry, when the notch changes sides.
            float extra = ShopFloor.Frontage+AddedWidth;
            float field = Mathf.Max(7.54f,(12.30f+extra)*safe.height/safe.width);
            var rotation = Quaternion.Euler(Pitch,180,0);
            var shift = new Vector3(width*.5f-safe.center.x,height*.5f-safe.center.y,0);
            var centre = World(-extra*.5f,.58f,.54f) + rotation * shift * (field / safe.height);
            Camera.orthographicSize = field * .5f * height / safe.height;
            Camera.transform.SetPositionAndRotation(centre + rotation * Vector3.back * 16,rotation);
            Baker.localScale = Vector3.one * CookScale;
        }

        public static Vector3 Centre(WorkPlace stop)
        {
            switch (stop)
            {
                case WorkPlace.Stockroom: return World(ShopFloor.Warehouse,.59f,-1.92f);
                case WorkPlace.Dispatch: return World(ShopFloor.Dispatch,.59f,-1.92f);
                case WorkPlace.Flour: return World(ShopFloor.Flour,PantryTop+.22f,ShopFloor.Bins);
                case WorkPlace.Milk: return World(ShopFloor.Milk,PantryTop+.25f,ShopFloor.Bins);
                case WorkPlace.Egg: return World(ShopFloor.Egg,PantryTop+.25f,ShopFloor.Bins);
                case WorkPlace.Oven: return World(ShopFloor.Hearth,.88f,-1.56f);
                case WorkPlace.Board: return World(ShopFloor.Board,.43f,ShopFloor.BoardZ);
                case WorkPlace.Window:
                case WorkPlace.Garden:
                case WorkPlace.Corner: return World(ShopFloor.TableX(stop-WorkPlace.Window),.52f,2.14f);
                case WorkPlace.PickUp:
                case WorkPlace.Display: return World(ShopFloor.Counter,ShelfHeight,.87f);
                default: return Vector3.zero;
            }
        }
    }
}
