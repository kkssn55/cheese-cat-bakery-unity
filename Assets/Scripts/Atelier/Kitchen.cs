using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        readonly bool overhead;
        internal readonly ShopCamera Framing=new ShopCamera();
        Transform secondShelf, flourBowl, ovenBadge;
        public const float CookScale = .80f;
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
                        PlaceTables(art,part);
                        part.gameObject.layer=GardenLayer;
                        t.localPosition += World(ShopFloor.Board + 2.485f,0,ShopFloor.BoardZ - .35f);
                        break;
                    case "Door": part.gameObject.layer=GardenLayer; break;
                    case "Fire":
                    case "Hearth":
                        SecondHearth(part);
                        t.localPosition += World(ShopFloor.Hearth - BakerPath.HearthX,0,OvenFront - BakerPath.TrayZ);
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
            FixedBackdrop(Prop(fixedArt[4],ShopFloor.Flour,PantryTop,ShopFloor.Bins,1.08f,7));
            MilkCrate(fixedArt[5]);
            Prop(fixedArt[0],2.16f,ShelfHeight,-.61f,.58f,-27);
            FixedBackdrop(Prop(fixedArt[3],4.84f,0,-1.17f,1.61f,-72));
            Prop(art.chalkboard,2.04f,0,-2.03f,1.12f,14);
            FixedBackdrop(Prop(art.sunflowers,5.09f,0,2.84f,1.0f,-30));
            FixedBackdrop(Prop(art.pot,5.02f,0,1.22f,.86f,27));
            secondShelf = Item("Tray");
            secondShelf.name = "Display extension";
            secondShelf.localScale = new Vector3(2.17f,1.6f,2.69f);
            secondShelf.position = World(2.14f,.543f,1.472f);
            flourBowl = Prop(art.mixingBowl,-3.28f,.564f,1.54f,.49f,-24);
            ovenBadge = Item("Medal");
            ovenBadge.localScale = Vector3.one*2.29f;
            ovenBadge.position = World(ShopFloor.Hearth,1.78f,-1.27f);
            // Continue the hand-painted village meadow outside the shop, also at 0.8x.
            // Sample the flowered north-west corner away from the river and road.
            var grass=new Material(art.villageGround) { name="Bakery garden", mainTexture=art.square };
            // The garden has no village tree or paw masks. Use the same painted
            // wash without sampling five empty shadow layers behind the shop.
            grass.EnableKeyword("BAKE_GARDEN");
            // Draw the meadow last so the shop floor and furniture reject hidden fragments.
            grass.renderQueue=(int)UnityEngine.Rendering.RenderQueue.GeometryLast;
            grass.SetTexture("_Paper",art.stationery);
            grass.SetVector("_Square",new Vector4(.225f,.785f,-.0125f,-.0166f));
            grass.SetVector("_Extent",new Vector4(0,0,.02f,.02f));
            gardenBase=grass;
            var lawn=Outdoor(Root,"Kitchen garden",art.village[0],grass).transform;
            lawn.localScale=new Vector3(60,.06f,48);
            lawn.localPosition=Vector3.down*.35f;
            Garden(art,lawn);
            PrepareGrowth(art);
            var pieces=new System.Collections.Generic.List<Transform>();
            foreach(var prop in Root.GetComponentsInChildren<MeshFilter>())
            {
                if(prop.name=="Kitchen garden" || prop.name=="Floorboards" || prop.name=="Saffron" || prop.name=="Fire" ||
                    prop.name=="Wainscoting" || prop.name=="Door" || prop.name=="Windows") continue;
                if (prop.GetComponent<Renderer>().sharedMaterial!=paperGhost) pieces.Add(prop.transform);
            }
            fixedPieces=pieces.ToArray();
        }

        public Transform MixingBowl(GameObject source)
        {
            var bowl=Prop(source,0,0,0,.39f,0);
            bowl.gameObject.SetActive(false);
            return bowl;
        }

        public void FitKitchen(BakeryBusiness store, Rect safe, float width, float height, WindowStyle? preview=null, float tapWidth=0)
        {
            // Move the camera, never the input hit geometry, when the notch changes sides.
            bool refit = FitGrowth(store);
            refit |= FitSeats(store,preview ?? store.Decor);
            float field = Mathf.Max(store.Continuous ? 9.67f : 7.54f,(12.30f+AddedWidth)*safe.height/safe.width);
            // The legacy manual counter still needs a full touch per jar. Let
            // its walls bleed behind the safe edges before two taps overlap.
            if (!store.Continuous && tapWidth>0)
                field=Mathf.Min(field,(ShopFloor.Milk-ShopFloor.Flour)*safe.height/(tapWidth+1f));
            if (!store.Continuous) Framing.Home();
            Framing.Fit(safe.height/field,safe.center.x,height-safe.center.y,AddedWidth);
            field/=Framing.Zoom;
            var rotation = Quaternion.Euler(Pitch,180,0);
            var shift = new Vector3(width*.5f-safe.center.x,height*.5f-safe.center.y,0);
            var centre = World(-AddedWidth*.5f,.58f,store.Continuous ? 1.03f : .54f) + rotation * shift * (field / safe.height);
            centre+=rotation*new Vector3(Framing.X,-Framing.Y,0);
            if (preview.HasValue)
            {
                // Frame the physical seats below the quote. Leave the owner's
                // zoom and pan untouched when they back out of the fitting.
                field=Mathf.Max(4.6f,9.3f*safe.height/safe.width);
                centre=World(-1.245f,.38f,3.53f)+rotation*(shift*(field/safe.height)+Vector3.up*.175f*field);
            }
            Camera.orthographicSize = field * .5f * height / safe.height;
            Camera.transform.SetPositionAndRotation(centre + rotation * Vector3.back * 16,rotation);
            Baker.localScale = Vector3.one * CookScale;
            bool repaint = refit || !sunlight || !sunlight.IsCreated() ||
                secondShelf.gameObject.activeSelf != store.Owns(FitOut.Showcase) ||
                flourBowl.gameObject.activeSelf != store.Owns(FitOut.Mixer) ||
                ovenBadge.gameObject.activeSelf != store.Owns(FitOut.Oven);
            secondShelf.gameObject.SetActive(store.Owns(FitOut.Showcase));
            flourBowl.gameObject.SetActive(store.Owns(FitOut.Mixer));
            ovenBadge.gameObject.SetActive(store.Owns(FitOut.Oven));
            if (repaint) CatchSunlight();
        }

        public static Vector3 Centre(WorkPlace stop)
        {
            switch (stop)
            {
                case WorkPlace.Flour: return World(ShopFloor.Flour,PantryTop+.22f,ShopFloor.Bins);
                case WorkPlace.Milk: return World(ShopFloor.Milk,PantryTop+.25f,ShopFloor.Bins);
                case WorkPlace.Egg: return World(ShopFloor.Egg,PantryTop+.25f,ShopFloor.Bins);
                case WorkPlace.Oven: return World(ShopFloor.Hearth,.88f,-1.56f);
                case WorkPlace.Board: return World(ShopFloor.Board,.43f,ShopFloor.BoardZ);
                case WorkPlace.Display: return World(ShopFloor.Counter,ShelfHeight,.87f);
                default: return Vector3.zero;
            }
        }
    }
}
