using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        const string StoreKey = "cheesecat.bakery.business.v1";
        const string StoreBackup = StoreKey + ".backup";
        [Serializable]
        sealed class ShopSave
        {
            public ShopBook book;
            public float x,z,yaw;
        }
        BakehouseView bakery;
        SellingFloor floor;
        ShopControls bakeryInput;
        ShopRun owner;
        bool managing, readOnlyBook;
        string lastGood;
        float shopTime, shopPartial;
        readonly List<RaycastResult> touchHits = new List<RaycastResult>(6);

        static string Serialize(ShopRun run)
        {
            var floor = run.Cook;
            var data = new ShopSave { book=run.Store.Snapshot(), x=floor.X, z=floor.Z, yaw=floor.Yaw };
            return JsonUtility.ToJson(data);
        }

        // Resume what was physically in hand/sold, never replay outstanding taps after a reload.
        static ShopRun ReadShop(string raw, out bool future)
        {
            future = false;
            if (string.IsNullOrEmpty(raw)) return null;
            try
            {
                var data = JsonUtility.FromJson<ShopSave>(raw);
                if (data?.book == null) return null;
                future = data.book.version > ShopBook.Version;
                if (!BakeryBusiness.TryRestore(data.book,out var store)) return null;
                var run = new ShopRun(store);
                run.Cook.Place(data.x,data.z,data.yaw);
                if (store.Step == BakeStep.Kneading)
                    run.Cook.Place(ShopFloor.East,ShopFloor.BoardZ,-90);
                return run;
            }
            catch (ArgumentException) { return null; }
        }

        ShopRun LoadShop()
        {
            if (!isolated && (PlayerPrefs.HasKey(StoreKey) || PlayerPrefs.HasKey(StoreBackup)))
            {
                foreach (string key in new[] { StoreKey, StoreBackup })
                {
                    var text = PlayerPrefs.GetString(key);
                    var run = ReadShop(text,out bool future);
                    if (future) break;
                    if (run == null) continue;
                    lastGood = text;
                    return run;
                }
                readOnlyBook = true;
            }
            return new ShopRun(new BakeryBusiness());
        }

        float sinceCheckpoint;

        static long UtcSeconds() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // The device setting costs a system call on Android: ask on opening and on return only.
        // The practice rounds follow the same setting (WorkshopHistory.cs).
        bool LessMotion => !isolated && SystemMotion.Wanted(SystemMotion.Reduced(),
            PlayerPrefs.GetInt(TownEntry.ReducedKey)!=0);
        partial void PracticeMotion(bool calm);
        void ReadMotion()
        {
            bool calm=LessMotion;
            floor.Calm=calm;
            PracticeMotion(calm);
        }

        void ResumeShop()
        {
            ReadMotion();
            if (isolated || readOnlyBook || owner==null) return;
            // Read the previous checkpoint before touching its UTC watermark.
            owner.Store.ReturnAt(UtcSeconds());
            hud.CheckReturn();
            StoreShop();
        }

        void StoreShop()
        {
            if (isolated || readOnlyBook || owner == null || paused) return;
            sinceCheckpoint=0;
            // Consignment must not consume an ingredient promised by a
            // suspended purchase sheet or the baker's next walk.
            owner.Store.Stamp(UtcSeconds(),!hud.Blocked && owner.Pending==0 && !owner.IsWorking);
            var current = Serialize(owner);
            if (current == lastGood) return;
            PlayerPrefs.SetString(StoreBackup,lastGood ?? current);
            PlayerPrefs.SetString(StoreKey,current);
            PlayerPrefs.Save();
            lastGood = current;
        }

        void PrepareBakery()
        {
            owner = LoadShop();
            bakery = new BakehouseView(art,transform,lens,true);
            floor = new SellingFloor(bakery,art) { Chime=Ring };
            ReadMotion();
            bakeryInput = new ShopControls(AimShop);
            hud.ConnectBakery(owner,StoreShop,Tone,ToggleSound);
            ReturnToBakery();
            ResumeShop();
        }

        void ReturnToBakery()
        {
            managing = true;
            bakery.Root.gameObject.SetActive(true);
            bakeryInput.Release();
            hud.MainStore(readOnlyBook);
            TickBakery(0);
        }

        bool HitsHud(Vector2 pixel)
        {
            if (hud.Blocked) return true;
            touchHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position=pixel },touchHits);
            return touchHits.Count!=0;
        }

        // Each pickup owns a thumb-sized projected region even where the model is narrow.
        // A single tap selects the closest prop. A drag is never interpreted as a purchase.
        static readonly Plane ShopGround = new Plane(Vector3.up,Vector3.zero);
        // Projected centres have fractional pixels. Keep the entire boundary
        // pixel in the station so its far corner never opens the guest sheet.
        static bool ContainsStation(Vector2 centre,Vector2 point,float halfWidth,float halfHeight) =>
            point.x>=Mathf.Floor(centre.x-halfWidth) && point.x<=Mathf.Ceil(centre.x+halfWidth) &&
            point.y>=Mathf.Floor(centre.y-halfHeight) && point.y<=Mathf.Ceil(centre.y+halfHeight);

        WorkPlace CounterAt(Vector2 pixel)
        {
            var selected = WorkPlace.Floor;
            float best=1;
            float unit=Screen.height/(2*lens.orthographicSize);
            float finger=hud.StationHalfSize;
            var end=owner.Store.FloorLevel==2 ? WorkPlace.Dispatch :
                owner.Store.FloorLevel==1 ? WorkPlace.Stockroom : WorkPlace.Display;
            for (var i=WorkPlace.Flour;i<WorkPlace.Window+owner.Store.Tables;i++)
            {
                if (i>end && !ShopRun.TableStop(i)) continue;
                Vector2 centre=lens.WorldToScreenPoint(BakehouseView.Centre(i));
                float dx=ShopRun.TableStop(i) ? .94f : i==WorkPlace.Board ? 1.08f : i==WorkPlace.Oven ? 1.25f : .73f;
                float dz=i==WorkPlace.Display ? 1.68f : i==WorkPlace.Oven ? 1.24f :
                    i==WorkPlace.Board ? .94f : .81f;
                float w=Mathf.Max(finger,unit*dx), h=Mathf.Max(finger,unit*dz);
                if (!ContainsStation(centre,pixel,w,h)) continue;
                float d=Mathf.Max(Mathf.Abs(centre.x-pixel.x)/w,Mathf.Abs(centre.y-pixel.y)/h);
                if (selected!=WorkPlace.Floor && d>=best) continue;
                selected=i;
                best=d;
            }
            return selected==WorkPlace.Floor ? hud.MarkerAt(pixel) : selected;
        }

        // The front guest walks up to the till. A finger inside the display's
        // 44pt square must still put the pan down, even in a fully extended shop.
        bool GuestAt(Vector2 pixel)
        {
            if (!bakery.Visitor || owner.Store.Wanted==Bread.None) return false;
            var guest=(Vector2)lens.WorldToScreenPoint(bakery.Visitor.position+Vector3.up*.45f);
            if ((guest-pixel).magnitude >= .094f*Safe.height) return false;
            var at=(Vector2)lens.WorldToScreenPoint(BakehouseView.Centre(WorkPlace.Display));
            float radius=hud.StationHalfSize;
            return !ContainsStation(at,pixel,radius,radius);
        }

        static readonly float[] OrnamentNotes={ 1,1.122f,1.26f,1.498f };

        void AimShop(Vector2 pixel,bool drag)
        {
            if (!managing || hud.Blocked || !Safe.Contains(pixel)) return;
            if (!drag)
            {
                if (GuestAt(pixel)) { hud.CustomerPage(); return; }
                var slate=(Vector2)bakery.WindowPoint(BakehouseView.SignX,.526f,-1.935f);
                float finger=hud.StationHalfSize;
                if (ContainsStation(slate,pixel,finger,finger))
                {
                    hud.Today();
                    return;
                }
                var stop=CounterAt(pixel);
                if (stop!=WorkPlace.Floor) { hud.Order(stop,ShopRun.Pantry(stop) && bakeryInput.Held); return; }
            }
            var ray=lens.ScreenPointToRay(pixel);
            if (!ShopGround.Raycast(ray,out float hit)) return;
            var ground=ray.GetPoint(hit);
            if (!drag && (-ground.x>ShopFloor.Right+.36f || ground.z<ShopFloor.Back-.32f))
            {
                // Beyond the floor boards nothing is ordered. The ornaments there ring.
                int bell=bakery.TouchDecor(pixel,hud.StationHalfSize,floor.Calm);
                if (bell>=0) Ring(OrnamentNotes[bell],.2f);
                return;
            }
            owner.Walk(-ground.x,ground.z);
        }

        void PlayBakery(float dt)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) hud.BackPage();
            if (hud.Blocked) bakeryInput.Release();
            else
            {
                Vector2 axis=bakeryInput.Read(Safe,HitsHud);
                if (axis.sqrMagnitude>0)
                {
                    var c=owner.Cook;
                    owner.Walk(c.X+axis.x*.75f,c.Z+axis.y*.75f);
                }
            }
            // A slow foreground frame must not turn six seconds at the oven into
            // twelve. Unity bounds deltaTime on resume. Keep each steering step short.
            int steps=Mathf.Max(1,Mathf.CeilToInt(dt/.05f));
            for (int i=0;i<steps;i++) TickBakery(dt/steps);
        }

        void TickBakery(float dt)
        {
            hud.Fit(Safe,Screen.width,Screen.height,ShopDensity);
            var store=owner.Store;
            hud.CheckReturn();
            sinceCheckpoint+=dt;
            if (hud.Blocked) dt=0;
            bakery.FitKitchen(store,Safe,Screen.width,Screen.height,dt);
            shopTime+=dt;
            shopPartial+=dt*1000;
            int ms=(int)shopPartial;
            shopPartial-=ms;
            var hours=store.Hours;
            int sales=store.Sales, strayed=store.LeftLine;
            bool changed=store.Advance(ms);
            owner.Tick(dt);
            if (hours==ShopHours.Open && store.Hours==ShopHours.Closed)
            {
                bakeryInput.Release();
                hud.CloseDay();
                Tone(1.61f);
            }
            if (changed || owner.Reached!=WorkPlace.Floor || sinceCheckpoint>=10 && !isolated && !readOnlyBook)
            {
                if (sales!=store.Sales)
                {
                    Tone(1.75f);
                    if (ShopRun.TableStop(owner.Reached))
                        hud.Notify("테이블 매출 +"+store.Table(owner.Reached-WorkPlace.Window).paid+"G");
                }
                else if (owner.Reached!=WorkPlace.Floor) Tone(ShopRun.Pantry(owner.Reached) ? 1.12f : .86f);
                StoreShop();
            }
            if (store.LeftLine>strayed && store.Hours==ShopHours.Open)
            {
                Tone(.72f);
                hud.Notify("기다리던 손님이 갔어요");
            }
            if (owner.Notice!=null) hud.Notify(owner.Notice);
            if (ShopRun.Service(owner.Reached)) hud.VisitDesk(owner.Reached);
            floor.Draw(owner,shopTime,dt);
            hud.Cheer(floor.Praise,floor.GoldenRow,floor.Found);
            bakery.Street(hud.OnStreet,Safe,Screen.width,Screen.height);
            hud.DrawBakery(bakery,shopTime,dt,audible);
        }
    }
}
