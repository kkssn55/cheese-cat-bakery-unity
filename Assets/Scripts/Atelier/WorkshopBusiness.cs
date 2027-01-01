using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        const string StoreKey = "cheesecat.bakery.business.v1";
        readonly ShopStorage storage = new ShopStorage(StoreKey);
        [Serializable]
        sealed class ShopSave
        {
            public ShopBook book;
            public float x,z,yaw;
            public long revision;
        }
        [Serializable]
        sealed class V5Save
        {
            public V5Book book = null;
        }
        // JsonUtility can materialize missing inline objects with their field
        // initializers. ShopBook's initializers describe a valid new shop, so
        // read the required wire fields without those defaults first.
        [Serializable]
        sealed class ShopHeader
        {
            [Serializable]
            public sealed class Record
            {
                public int version=0, day=0, portions=0;
                public int[] stock=null, price=null, made=null, sold=null, takings=null;
                public bool Complete(int slots) => day>0 && portions>0 && stock?.Length==slots &&
                    price?.Length==slots && made?.Length==slots && sold?.Length==slots && takings?.Length==slots;
            }
            public Record book = null;
        }
        BakehouseView bakery;
        SellingFloor floor;
        ShopControls bakeryInput;
        ShopRun owner;
        bool managing;
        bool readOnlyBook => storage.ReadOnly;
        float shopTime, shopPartial;
        readonly List<RaycastResult> touchHits = new List<RaycastResult>(6);

        static ShopSave Envelope(ShopRun run)
        {
            var floor = run.Cook;
            return new ShopSave { book=run.Store.Snapshot(), x=floor.X, z=floor.Z, yaw=floor.Yaw };
        }
        public static string Serialize(ShopRun run) => JsonUtility.ToJson(Envelope(run));

        // Resume what was physically in hand/sold, never replay outstanding taps after a reload.
        public static ShopRun ReadShop(string raw, out bool future) => ReadShop(raw, out future, out _, out _);
        static ShopRun ReadShop(string raw, out bool future, out int version, out long revision)
        {
            future = false;
            version = 0;
            revision = 0;
            if (string.IsNullOrEmpty(raw)) return null;
            try
            {
                var header = JsonUtility.FromJson<ShopHeader>(raw)?.book;
                if (header == null) return null;
                version = header.version;
                future = version > 1 && version != 5 && version != ShopBook.Version;
                if (future || version<1 || !header.Complete(version==1 ? 9 : ShopMenu.Slots)) return null;
                var data = JsonUtility.FromJson<ShopSave>(raw);
                if (data?.book == null || data.book.version != version) return null;
                if (version == ShopBook.Version) revision = data.revision;
                if (revision < 0 || revision == long.MaxValue) return null;
                BakeryBusiness store;
                if (version == 5)
                {
                    var previous = JsonUtility.FromJson<V5Save>(raw);
                    if (!BakeryBusiness.TryImportV5(previous?.book, out store)) return null;
                }
                else if (!BakeryBusiness.TryRestore(data.book, out store)) return null;
                var run = new ShopRun(store);
                run.Cook.Place(data.x,data.z,data.yaw);
                if (store.Step == BakeStep.Kneading)
                    run.Cook.Place(ShopFloor.East,ShopFloor.BoardZ,-90);
                return run;
            }
            catch (ArgumentException) { return null; }
        }

        // Two writes in the same second can be either side of a claim. Compare
        // revisions, not wall clocks. Both old formats have revision zero and
        // used the primary key for the latest book.
        public sealed class ShopStorage
        {
            readonly string key, backup;
            long revision;
            string lastGood;
            public bool ReadOnly { get; private set; }

            public ShopStorage(string key)
            {
                this.key=key;
                backup=key+".backup";
            }

            public ShopRun Load()
            {
                string primary=PlayerPrefs.GetString(key), spare=PlayerPrefs.GetString(backup);
                var run=ReadShop(primary,out bool future,out int version,out revision);
                lastGood=null;
                string text=primary;
                if (!future && spare!=primary)
                {
                    var other=ReadShop(spare,out future,out int format,out long next);
                    if (other!=null && (run==null || next>revision))
                    {
                        run=other;
                        version=format;
                        revision=next;
                        text=spare;
                    }
                }
                ReadOnly=future || run==null && (PlayerPrefs.HasKey(key) || PlayerPrefs.HasKey(backup));
                if (ReadOnly || run==null) return new ShopRun(new BakeryBusiness());
                // Archives are never replayed as backups. Repair missing or stale
                // mirrors on the first checkpoint, even if the clock did not move.
                string source=key+".source.v"+version;
                if (version!=ShopBook.Version && !PlayerPrefs.HasKey(source)) PlayerPrefs.SetString(source,text);
                if (primary==spare) lastGood=text;
                return run;
            }

            public void Save(ShopRun run, long utc, bool allowReturn)
            {
                if (ReadOnly || run==null) return;
                run.Checkpoint(utc,allowReturn);
                var data=Envelope(run);
                data.revision=revision;
                if (lastGood!=null && JsonUtility.ToJson(data)==lastGood) return;
                data.revision=++revision;
                string current=JsonUtility.ToJson(data);
                PlayerPrefs.SetString(backup,current);
                PlayerPrefs.SetString(key,current);
                PlayerPrefs.Save();
                lastGood=current;
            }
        }

        static long UtcSeconds => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        void StoreShop() => SaveShopAt(UtcSeconds, true);
        void SaveShopAt(long utc, bool allowReturn)
        {
            if (!isolated) storage.Save(owner,utc,allowReturn);
        }

        bool ResumeBakery(bool onFloor)
        {
            if (isolated || readOnlyBook || owner == null) return false;
            long now=UtcSeconds;
            bool posted=owner.ResumeShop(now);
            if (owner.Store.VisitDay(now) && onFloor) hud.NewDate();
            // Post cash, stock, receipt and consumed time in a single save before showing it.
            SaveShopAt(now,onFloor);
            return posted;
        }

        void PrepareBakery()
        {
            owner = isolated ? new ShopRun(new BakeryBusiness()) : storage.Load();
            owner.Store.StartService();
            ResumeBakery(true);
            bakery = new BakehouseView(art,transform,lens,true);
            floor = new SellingFloor(bakery,art);
            bakery.Greeted=visitor=>
            {
                if (visitor==3) AddFriend(Familiar.Spectacles);
            };
            bakeryInput = new ShopControls(AimShop)
            {
                Begin=TakeHold, Gesture=RoomGesture, End=LetGoOfRoom
            };
            PreparePhotos();
            hud.ConnectBakery(owner,StoreShop,Tone,Tone,StartChallenge,ReturnToBakery,ToggleSound,
                music.Mix,music.SaveSettings);
            ReturnToBakery();
        }

        void ReturnToBakery()
        {
            if (inside) SetOpen(false);
            if (view != null)
            {
                view.Root.gameObject.SetActive(false);
                input.Release();
                StoreShop();
            }
            managing = true;
            bakery.Root.gameObject.SetActive(true);
            bakeryInput.Release();
            hud.MainStore(readOnlyBook);
            TickBakery(0);
        }

        void StartChallenge()
        {
            // Time spent playing Oven Rush is foreground time, even if the app crashes.
            SaveShopAt(UtcSeconds,false);
            managing = false;
            bakeryInput.Release();
            bakery.Root.gameObject.SetActive(false);
            if (view == null)
            {
                view = new BakehouseView(art,transform,lens);
                counter = new CounterScene(view,art.loaves);
                input = new ShopControls(view,path,Request);
            }
            view.Root.gameObject.SetActive(true);
            view.Frame(0,Safe,Screen.width,Screen.height,hud.PixelDensity);
            view.Pose.Play("Wave",0,0);
            view.Illuminate(0,false);
            clock=opening=0;
            hud.Challenge();
            ShowLessons();
        }

        bool HitsHud(Vector2 pixel)
        {
            if (hud.Blocked && (!hud.StreetOpen || hud.Strolling)) return true;
            touchHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position=pixel },touchHits);
            return touchHits.Count!=0;
        }

        // Each pickup owns a thumb-sized projected region even where the model is narrow.
        // A single tap selects the closest prop. A drag is never interpreted as a purchase.
        static readonly Plane ShopGround = new Plane(Vector3.up,Vector3.zero);
        WorkPlace CounterAt(Vector2 pixel)
        {
            var selected = WorkPlace.Floor;
            float best=1;
            float unit=Screen.height/(2*lens.orthographicSize);
            float finger=hud.FingerRadius;
            for (var i=WorkPlace.Flour;i<=WorkPlace.Display;i++)
            {
                Vector2 centre=lens.WorldToScreenPoint(BakehouseView.Centre(i));
                float dx=i==WorkPlace.Board ? 1.08f : i==WorkPlace.Oven ? 1.25f : .73f;
                float dz=i==WorkPlace.Display ? 1.68f : i==WorkPlace.Oven ? 1.24f :
                    i==WorkPlace.Board ? .94f : .81f;
                float d=Mathf.Max(Mathf.Abs(centre.x-pixel.x)/Mathf.Max(finger,unit*dx),
                    Mathf.Abs(centre.y-pixel.y)/Mathf.Max(finger,unit*dz));
                if (d>best || d==best && selected!=WorkPlace.Floor) continue;
                selected=i;
                best=d;
            }
            return selected==WorkPlace.Floor ? hud.MarkerAt(pixel) : selected;
        }

        void AimShop(Vector2 pixel,bool drag)
        {
            if (!managing || !Safe.Contains(pixel)) return;
            if (hud.StreetOpen)
            {
                if (!drag && !bakery.Greet(pixel)) hud.VisitDoor(bakery.Destination(pixel),pixel);
                return;
            }
            if (hud.Blocked) return;
            if (!drag)
            {
                for (int i=0;i<owner.Store.FloorLevel;i++)
                {
                    var wing=(Vector2)bakery.WindowPoint(BakehouseView.WingX(i),.74f,-1.99f);
                    if ((wing-pixel).magnitude<=Mathf.Max(hud.FingerRadius,.082f*Safe.height)) { hud.OpenWing(i); return; }
                }
                if (GuestAt(pixel)) { hud.CustomerPage(); return; }
                var slate=(Vector2)bakery.WindowPoint(2.04f,.526f,-1.935f);
                float finger=hud.FingerRadius;
                if (Mathf.Abs(pixel.x-slate.x)<=finger && Mathf.Abs(pixel.y-slate.y)<=finger)
                {
                    hud.Today();
                    return;
                }
                var stop=CounterAt(pixel);
                // The same small slip can end over the next jar on a narrow
                // phone, or in the gap between jars on a wide one. A tap or
                // measured hold belongs to the original jar in both cases.
                // Starting on bare counter must not add an ingredient on lift.
                if (owner.Store.Continuous && (stop==WorkPlace.Floor || ShopRun.Pantry(stop)))
                {
                    if (pressedBin!=WorkPlace.Floor) stop=pressedBin;
                    else if (stop!=WorkPlace.Floor) return;
                }
                if (stop!=WorkPlace.Floor) { hud.Order(stop,ShopRun.Pantry(stop) && bakeryInput.Held); return; }
            }
            var ray=lens.ScreenPointToRay(pixel);
            if (!ShopGround.Raycast(ray,out float hit)) return;
            var ground=ray.GetPoint(hit);
            if (!drag && (-ground.x>ShopFloor.Right+.36f || ground.z<ShopFloor.Back-.32f)) return;
            owner.Walk(-ground.x,ground.z);
        }

        long calendarSecond;
        void UpdateCalendar()
        {
            if (isolated || readOnlyBook) return;
            var utc=UtcSeconds;
            if (utc==calendarSecond) return;
            calendarSecond=utc;
            if (!owner.Store.VisitDay(utc)) return;
            SaveShopAt(utc,true);
            hud.NewDate();
        }

        void AddFriend(Familiar cat)
        {
            if (!owner.Store.Meet(cat)) return;
            StoreShop();
            hud.NewFriend(cat);
        }

        void PlayBakery(float dt)
        {
            UpdateCalendar();
            if (Input.GetKeyDown(KeyCode.Escape)) hud.BackPage();
            if (hud.Blocked && multi) ZoomRoom(0,default,default,true);
            if (hud.Strolling)
            {
                bakeryInput.Release();
                bakery.PanVillage(dt);
            }
            else if (hud.StreetOpen) bakeryInput.Read(Safe,HitsHud);
            else if (hud.Blocked) bakeryInput.Release();
            else
            {
                Vector2 axis=AdjustView() ? Vector2.zero : bakeryInput.Read(Safe,HitsHud);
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

        static Foley At(WorkPlace place) => place==WorkPlace.Flour ? Foley.Flour : place==WorkPlace.Milk ? Foley.Milk :
            place==WorkPlace.Egg ? Foley.Egg : place==WorkPlace.Board ? Foley.Dough :
            place==WorkPlace.Oven ? Foley.Oven : Foley.Plate;

        ShopRun goalShop;
        bool goalReady, reactionReady;
        void TickBakery(float dt)
        {
            AdvanceReviewTime(dt);
            hud.Fit(Safe,Screen.width,Screen.height,Screen.dpi/160);
            var store=owner.Store;
            if (hud.FrameTables()) CameraPlan.Home();
            if (!hud.Blocked) CameraPlan.Tick(dt);
            bakery.FitKitchen(store,Safe,Screen.width,Screen.height,hud.TryingStyle,hud.FingerRadius*2,hud.BenchArea,hud.SlipSpace);
            var investment=hud.TakeFocus();
            if (investment.HasValue) FollowInvestment(investment.Value);
            float outside=dt;
            if (hud.Blocked && !hud.Scheduling) dt=0;
            shopTime+=dt;
            shopPartial+=dt*1000;
            int ms=(int)shopPartial;
            shopPartial-=ms;
            var previous=store.Step;
            bool hadMail=store.HasLetter;
            var cookie=store.Record(0);
            var pepper=store.Record(1);
            int sales=store.Sales, dayBefore=store.Day, missed=store.Missed, priced=store.PriceLosses;
            bool changed=store.Advance(ms);
            // The counter may have just sold a milk set, paid wages, or
            // rolled over to tomorrow. Only count the kitchen's own spend.
            int beforeMix=store.Materials;
            owner.Tick(dt);
            if (owner.SideStarted || owner.Reached==WorkPlace.Board)
                hud.ShowBatchCost(store.Materials-beforeMix);
            if (!hadMail && store.HasLetter)
            {
                changed=true;
                hud.Notify("단골 편지가 왔어요. 장부를 열어 보세요.");
                Tone(Foley.Page);
            }
            if (changed || owner.SideStarted || owner.Reached!=WorkPlace.Floor)
            {
                if (dayBefore!=store.Day)
                {
                    hud.Notify(hud.EndNote());
                    Tone(Foley.Page);
                }
                else if (sales!=store.Sales) Tone(Foley.Coins);
                else if (missed!=store.Missed)
                {
                    hud.Notify(priced!=store.PriceLosses ? "비싸서 그냥 갔어요" : "빵이 없어 그냥 갔어요");
                    Tone(.74f);
                }
                else if (previous!=BakeStep.Ready && store.Step==BakeStep.Ready) Tone(1.54f);
                else if (owner.SideStarted) Tone(Foley.Oven);
                else if (owner.Reached!=WorkPlace.Floor) Tone(At(owner.Reached));
                StoreShop();
            }
            if (owner.Notice!=null) hud.Notify(owner.Notice);
            // Compared with the last look, not with the start of this tick: a price settled with a tap
            // completes a goal between two ticks.
            if (goalShop!=owner)
            {
                goalShop=owner;
                goalReady=store.Mission.Ready;
                reactionReady=store.RecentChange.Complete;
            }
            var sample=store.RecentChange;
            if (!reactionReady && sample.Complete && dayBefore==store.Day && !hud.Blocked)
            {
                string name=sample.kind==ChangeKind.Menu ? "새 메뉴" : ShopMenu.Get(sample.bread).Name;
                hud.Notify(sample.orders==0 ? $"{name} 주문이 없었어요 · 날짜 눌러 보기" :
                    $"{name} {sample.orders}건 중 {sample.bought}건 판매 · 날짜 눌러 보기");
            }
            reactionReady=sample.Complete;
            bool ready=goalReady;
            goalReady=store.Mission.Ready;
            if (!ready && goalReady)
            {
                hud.Notify($"목표 달성 · {store.Mission.Reward}골드 받기");
                Tone(Foley.Goal);
            }
            // Picking up a role is free. Only finishing a task can add a
            // stamp, so a new badge cannot pop again after a reload.
            for (int i=0;i<store.Staff;i++)
            {
                var job=store.Role(i);
                int grade=store.Record(i).Rank(job);
                if (grade<=(i==0 ? cookie : pepper).Rank(job)) continue;
                hud.NewPin(i,job,grade);
                Tone(Foley.Goal);
            }
            floor.Draw(owner,shopTime,dt,hud.Posing);
            if (hud.Posing)
            {
                var rotation=Quaternion.Euler(28,183,0);
                var point=bakery.Baker.position+Vector3.up*.85f;
                lens.orthographicSize=2.32f*Screen.height/Safe.height;
                lens.transform.SetPositionAndRotation(point+rotation*Vector3.back*16,rotation);
            }
            if (store.Visits.date!=0 && store.Customer==BuyerStep.Leaving && store.LastSale!=Bread.None && bakery.Visitor)
            {
                var cat=bakery.Visitor==bakery.Shopper(0) ? Familiar.Calico :
                    bakery.Visitor==bakery.Shopper(1) ? Familiar.Milk : Familiar.Choco;
                AddFriend(cat);
            }
            bakery.GreetingRadius=hud.FingerRadius;
            bakery.Street(hud.StreetOpen,hud.Strolling,Safe,Screen.width,Screen.height,outside,isolated);
            hud.DrawBakery(bakery,shopTime,dt,audible);
        }
    }
}
