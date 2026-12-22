using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using static CheeseCat.Tests.IngredientStockCoreTests;
using static CheeseCat.Tests.BakeryBusinessCoreTests;

namespace CheeseCat.Tests
{
    public sealed class SeasonSaveCoreTests
    {
        // Every field name in a version 4 save. That list is closed: whatever else a book
        // holds was added later, together with everything below it.
        static readonly HashSet<string> four=new HashSet<string>((
            "ledger bins discarded lastSeen mayTrade noConsignment away awayMoney note seconds sold baked income " +
            "ingredients recovery capped owned places goals today weekSales weekTrends weekMask career pending collected " +
            "earnedToday saleDays trendDays profitDays volumeWeeks trendWeeks paidTotal lifetimeSales bestRating chilled " +
            "coldTime wages team duty fatigue worked breaks tasks eventGuests eventReceipts localMilk reputation " +
            "reputationChange happiness opinions lastScore waited priceWait version day cash opening equipment unlocked " +
            "known regulars materials sales purchases completed missed substituted priceLosses stock price made takings " +
            "hours step bowl flour milk egg featured pinned batch lastSale hint portions count remaining batchTime " +
            "visitTime lastPrice assisted elapsed ordered openingPantry snacks goldenSales premium floor staff branches " +
            "station park stationSales parkSales clerkSales deliveries window menu paid total served readyAt flags snack " +
            "golden garden corner tableTrip addSnack delivery bread left duration age helperReturn expanded trayGolden " +
            "lastGolden packs soldGolden ovens carriedCost carriedRevenue carriedSales").Split(' '));
        static readonly Dictionary<Type,FieldInfo[]> known=new Dictionary<Type,FieldInfo[]>();
        static FieldInfo[] Fields(Type type)
        {
            if (!known.TryGetValue(type,out var fields))
                known[type]=fields=type.GetFields(BindingFlags.Public|BindingFlags.Instance);
            return fields;
        }

        // Each public field of a save as a number, in declaration order. The names are
        // only collected to explain a difference.
        static void Read(object value,List<long> into,bool old=false,List<string> names=null,string path="")
        {
            if (value is int[] row)
            {
                into.Add(row.Length);
                names?.Add(path+".Length");
                for(int i=0;i<row.Length;i++) { into.Add(row[i]); names?.Add(path+"["+i+"]"); }
            }
            else if (value is Array list)
            {
                into.Add(list.Length);
                names?.Add(path+".Length");
                for(int i=0;i<list.Length;i++) Read(list.GetValue(i),into,old,names,names==null ? "" : path+"["+i+"]");
            }
            else if (value==null || value is IConvertible)
            {
                into.Add(value==null ? long.MinValue : Convert.ToInt64(value));
                names?.Add(path);
            }
            else
                foreach(var f in Fields(value.GetType()))
                    if (!old || f.Name!="version" && four.Contains(f.Name))
                        Read(f.GetValue(value),into,old,names,names==null ? "" : path+"."+f.Name);
        }
        static List<long> Read(ShopBook book)
        {
            var values=new List<long>(420);
            Read(book,values);
            return values;
        }

        // The same comparison without the numbers. Structs compare all of their own fields.
        static bool Same(object a,object b)
        {
            if (a is int[] x && b is int[] y)
            {
                if (x.Length!=y.Length) return false;
                for(int i=0;i<x.Length;i++) if (x[i]!=y[i]) return false;
                return true;
            }
            if (a is Array left && b is Array right)
            {
                if (left.Length!=right.Length) return false;
                for(int i=0;i<left.Length;i++) if (!Equals(left.GetValue(i),right.GetValue(i))) return false;
                return true;
            }
            if (a==null || b==null || a is ValueType) return Equals(a,b);
            foreach(var f in Fields(a.GetType())) if (!Same(f.GetValue(a),f.GetValue(b))) return false;
            return true;
        }

        // The first field that differs, or null.
        static string Gap(ShopBook a,ShopBook b)
        {
            if (Same(a,b)) return null;
            var x=Read(a);
            var y=Read(b);
            for(int i=0;i<Math.Max(x.Count,y.Count);i++)
            {
                if (i<x.Count && i<y.Count && x[i]==y[i]) continue;
                var names=new List<string>();
                Read(a,new List<long>(),false,names,"book");
                return i<x.Count && i<y.Count ? $"{names[i]} {x[i]} -> {y[i]}" : "another shape";
            }
            return "a difference that Read does not see";
        }

        // An owner whose every choice comes from the seed, so that a failure repeats.
        // What the shop refuses is not done, as with a greyed-out button.
        sealed class Owner
        {
            public BakeryBusiness shop;
            readonly Action<Owner,string> after;
            readonly int effort;
            uint dice;
            long clock=1700000000;

            public Owner(BakeryBusiness shop,uint seed,int effort,Action<Owner,string> after)
            {
                this.shop=shop;
                this.effort=effort;
                this.after=after;
                dice=seed*2654435769u|1;
                for(int i=0;i<8;i++) Roll(2);
            }
            public int Roll(int n)
            {
                dice^=dice<<13;
                dice^=dice>>17;
                dice^=dice<<5;
                return (int)(dice%(uint)n);
            }
            Bread Menu()
            {
                Bread id;
                do id=(Bread)(1+Roll(BakeryMenu.Slots-1)); while(!shop.Known(id));
                return id;
            }
            void Done(string what,bool done) { if (done) after(this,what); }

            void Decide()
            {
                switch(Roll(20))
                {
                    case 0:
                        var kits=new int[BakeryMenu.Slots];
                        for(int i=0;i<3;i++) kits[(int)Menu()]=1+Roll(6);
                        Done("buy kits",shop.Buy(kits));
                        break;
                    case 1: Done("buy a supply",shop.BuySupply(Roll(IngredientStock.Count),1+Roll(9))); break;
                    case 2: Done("buy the market",shop.BuySupply(Roll(2),20+Roll(40))); break;
                    case 3: Done("refill",shop.Refill(Menu(),1+Roll(6))); break;
                    case 4: case 5: Done("price",shop.SetPrice(Menu(),Roll(3)-1)); break;
                    case 6: Done("role",shop.Assign(Roll(2),(Duty)(1+Roll(5)))); break;
                    case 7: Done("sign",shop.Promote(Menu())); break;
                    case 8: Done("table menu",shop.PlanTable(Roll(3),Menu())); break;
                    case 9: Done("furniture",shop.BuyFurniture((Furniture)(1+Roll(3)))); break;
                    case 10: Done("place",shop.PlaceFurniture(Roll(3),(Furniture)Roll(4))); break;
                    case 11:
                        bool accept=Roll(5)>0;
                        Done("party",shop.BookParty(accept));
                        break;
                    case 12: Done("repair",shop.Repair()); break;
                    case 13: Done("learn",shop.Learn((Bread)(1+Roll(BakeryMenu.Slots-1)))); break;
                    case 14: Done("hint",shop.FollowHint(Roll(2)==0 ? Bread.Pudding : Bread.Cookie)); break;
                    case 15: Done("scoop",shop.Add((Ingredient)Roll(3))); break;
                    case 16: Done("put back",shop.ReturnOne((Ingredient)Roll(3))); break;
                    case 17: Done("ship",shop.Ship(Roll(2))); break;
                    case 18:
                        if (Roll(3)==0) { shop.ToggleConsignment(); after(this,"consignment"); }
                        break;
                    default: if (Roll(2)==0) Leave(); break;
                }
            }

            // Close the app and come back after anything from a minute to four days.
            void Leave()
            {
                clock+=Roll(900);
                Done("leave",shop.Stamp(clock,Roll(4)>0));
                clock+=new[] {60,1800,5400,14400,30000,90000,300000}[Roll(7)];
                Done("return",shop.ReturnAt(clock));
                if (Roll(4)==0) return;
                shop.DismissReturn();
                after(this,"read the note");
            }

            void Plate()
            {
                if (!new ShopRun(shop).DeliverTo(Roll(3),Roll(2)==0)) return;
                after(this,"set aside");
                while(shop.TableRun>=0)
                {
                    // Pick the errand up again from the save, as after a reload.
                    var run=new ShopRun(shop);
                    run.ResumeTable();
                    bool fetching=shop.PickingUp;
                    for(int i=0;i<600 && shop.TableRun>=0 && shop.PickingUp==fetching;i++)
                    {
                        shop.Advance(50);
                        run.Tick(.05f);
                    }
                    after(this,fetching ? "fetch a plate" : "serve a plate");
                }
            }

            void Work()
            {
                if (shop.Step==BakeStep.OnTray) { Done("display",shop.Display()); return; }
                if (shop.Step==BakeStep.Dough) { Done("heat",shop.UseOven()); return; }
                if (shop.Step==BakeStep.Ready)
                    Done("take out",shop.UseOven(Roll(3)-1,Roll(3)>0 ? shop.Elapsed : -1));
                if (!shop.HandsFree || shop.FreeOven<0 || shop.Space<1) return;
                var next=shop.Trial ?? shop.NextBake();
                if (next==null) return;
                shop.ReturnIngredients();
                for(int kind=0;kind<3;kind++)
                    for(int i=ShopRun.Measure(next.Ingredients,(Ingredient)kind);i>0;i--) shop.Add((Ingredient)kind);
                int n=Math.Max(1,Math.Min(shop.Packs(next.Id),Math.Min(shop.Space,shop.BatchLimit)));
                shop.SetPortions(Roll(4)==0 ? 1+Roll(n) : n);
                Done("knead",shop.Knead());
            }

            public void Morning()
            {
                for(int n=2+Roll(7);n>0;n--) Decide();
                foreach(var r in BakeryMenu.All)
                    if (Roll(100)<effort) Done("restock",shop.Refill(r.Id,Math.Min(BakeryBusiness.MaxPacks,shop.Demand(r.Id)+Roll(3))));
                if (Roll(2)==0)
                {
                    shop.ReturnIngredients();
                    Done("two trays",shop.OpenWithTrays(Menu(),1+Roll(4),Menu(),1+Roll(4)));
                }
                if (shop.Hours==ShopHours.Preparing && !shop.CanOpen) Done("one loaf",shop.Refill(Bread.Loaf,1));
                if (shop.Hours==ShopHours.Preparing) Done("open",shop.Open());
            }

            public void Service()
            {
                while(shop.Hours==ShopHours.Open)
                {
                    if (Roll(6)==0) Decide();
                    if (Roll(16)==0) Done("substitute",shop.Offer(Menu()));
                    if (Roll(40)==0 || shop.Impatient && Roll(3)==0) Done("let go",shop.LetGo());
                    if (Roll(100)<effort)
                    {
                        if (shop.Wanted!=Bread.None && shop.Reserved(shop.Wanted)+shop.Packs(shop.Wanted)<shop.OrderSize(shop.Completed))
                            Done("fetch",shop.Refill(shop.Wanted,3));
                        if (Roll(6)==0) Plate();
                        if (Roll(12)==0) Done("ship",shop.Ship(Roll(2)));
                        Work();
                    }
                    if (shop.Hours!=ShopHours.Open) break;
                    int step=Roll(30)==0 ? 45000 : new[] {33,2000,6000,12000}[Roll(4)];
                    // Be at the oven for the bell.
                    if (Roll(3)>0 && (shop.Step==BakeStep.Kneading || shop.Step==BakeStep.InOven)) step=shop.Remaining;
                    shop.Advance(step);
                    after(this,"wait "+step);
                }
            }

            // The caller turns the page. The new day belongs to the new rules.
            public void Evening()
            {
                if (Roll(3)>0) Done("claim",shop.CollectRewards());
                if (Roll(3)==0) Done("extend",shop.Improve((FitOut)Roll(6)));
                if (Roll(6)==0) Leave();
            }
        }

        // What JsonUtility hands over for a version 4 save: no field of version 5 was in
        // the text, so each of them has the value a new object starts with.
        static ShopBook AsOld(ShopBook book)
        {
            book.version=4;
            book.since=1;
            return book;
        }
        static ShopBook Old(int day,int reputation)
        {
            var b=new ShopBook {version=4,day=day,cash=4000,opening=4000,floor=2,staff=2,branches=2,equipment=7,
                unlocked=8+16,regulars=day%5};
            b.ledger.reputation=reputation;
            b.ledger.owned=7;
            b.ledger.places=new[] {Furniture.Lamp,Furniture.Flowers,Furniture.Bench};
            return b;
        }

        // One whole day from a version 4 morning. The shop is saved as version 4 and imported
        // again after every step, so the update may arrive at any moment of that day. The
        // trace covers every version 4 field after every step.
        static string PlayOld(int day,int reputation,uint seed,out BakeryBusiness end)
        {
            ulong trace=14695981039346656037;
            var values=new List<long>();
            var owner=new Owner(Resume(Old(day,reputation)),seed,85,(o,what)=>
            {
                values.Clear();
                Read(o.shop.Snapshot(),values,true);
                foreach(long v in values) trace=(trace^(ulong)v)*1099511628211;
                o.shop=Resume(AsOld(o.shop.Snapshot()));
            });
            owner.Morning();
            owner.Service();
            owner.Evening();
            var s=end=owner.shop;
            return $"{s.Cash}G sales {s.Sales} profit {s.Profit} rating {s.Reputation} served {s.Served} missed {s.Missed} prizes {s.Rewards} trace {trace:x16}";
        }

        // Recorded from the rules before version 5 (commit 7caccc8), with this same owner.
        // The dates are those the calendar would have used: Monday, critic, picnic and
        // market, worn element and weekend, rent, and a worn element of the second season.
        [TestCase(3,50,1u,"4131G sales 798 profit 118 rating 51 served 5 missed 2 prizes 0 trace 75036d17e53838d7")]
        [TestCase(8,60,2u,"4356G sales 1392 profit 762 rating 62 served 15 missed 2 prizes 425 trace fca4aa0191df09dd")]
        [TestCase(10,85,3u,"3891G sales 977 profit 277 rating 87 served 10 missed 3 prizes 425 trace 8dae6157cedbcbbb")]
        [TestCase(12,50,4u,"3941G sales 800 profit 255 rating 52 served 9 missed 3 prizes 325 trace d1a66fee7606679a")]
        [TestCase(13,70,5u,"4535G sales 1439 profit 664 rating 74 served 16 missed 1 prizes 425 trace 1c55e8c7ba8dbb50")]
        [TestCase(20,92,6u,"4536G sales 1589 profit 759 rating 96 served 16 missed 0 prizes 0 trace 48bfaa31a9be36e1")]
        [TestCase(30,85,7u,"3529G sales 580 profit -60 rating 86 served 6 missed 2 prizes 400 trace 1a41604486ce9d47")]
        [TestCase(38,97,8u,"4609G sales 1664 profit 909 rating 99 served 12 missed 2 prizes 0 trace 7bdd4a75590a6abe")]
        [TestCase(60,40,9u,"3519G sales 980 profit 160 rating 42 served 10 missed 1 prizes 0 trace 247a3383da294b14")]
        public void AnImportedDayEndsExactlyAsUnderTheOldRules(int day,int reputation,uint seed,string expected)
        {
            Assert.That(PlayOld(day,reputation,seed,out var s),Is.EqualTo(expected));
            Assert.That(s.Hours==ShopHours.Closed && !s.Modern && s.Extras==s.FarmCredit && s.RentPaid==0);
            Untouched(s.Snapshot());
            // The next morning is the first one with a calendar.
            Assert.That(s.Tomorrow() && s.Modern && s.Seasoned==(day+1>BakeryBusiness.OpeningWeek));
            Assert.That(Gap(s.Snapshot(),Resume(s.Snapshot()).Snapshot()),Is.Null);
        }

        // A shop as the import leaves it: every field of version 5 is empty but its first day.
        static void Untouched(ShopBook book)
        {
            Assert.That(book.version==5 && book.since==book.day+1,$"since {book.since} on day {book.day}");
            var names=new List<string>();
            var values=new List<long>();
            Read(book,values,false,names);
            int added=0;
            for(int i=0;i<names.Count;i++)
                foreach(var part in names[i].Substring(1).Split('.'))
                {
                    if (names[i].EndsWith(".Length") || part=="since" || part.EndsWith("]") || four.Contains(part)) continue;
                    added++;
                    Assert.That(values[i],Is.Zero,names[i]);
                }
            Assert.That(added,Is.GreaterThan(25));
        }

        // Kits, one tray of three loaves, the first guests, the closed book.
        static ShopBook Record(int version,int day,ShopHours hours)
        {
            var s=Resume(new ShopBook {day=day,since=day+1});
            Assert.That(s.Buy(Packs(Bread.Loaf,6)));
            if (hours!=ShopHours.Preparing)
            {
                Assert.That(s.Promote(Bread.Loaf) && s.Open() && s.SetPortions(3) && s.Add(Ingredient.Flour) && s.Knead());
                s.Advance(BakeryBusiness.KneadTime);
                Assert.That(s.UseOven());
                s.Advance(6000);
                Assert.That(s.UseOven() && s.Display());
                s.Advance(hours==ShopHours.Open ? 1000 : s.TimeLeft);
            }
            var b=AsOld(s.Snapshot());
            b.version=version;
            if (version<4) b.ledger=null;
            return b;
        }

        // Nine kinds of bread and half-price ingredients. Every one of these days
        // had the same bill for a cheese roll.
        static ShopBook First(int day,ShopHours hours)
        {
            var b=new ShopBook {version=1,ledger=null,since=1,day=day,cash=35,opening=40,materials=15,sales=10,hours=hours,
                featured=Bread.Cheese,pinned=Bread.Cheese,lastSale=Bread.Cheese,lastPrice=10,completed=1,known=2,visitTime=-1900,
                stock=new int[9],made=new int[9],price=new int[9],sold=new int[9],takings=new int[9],packs=null,ovens=null};
            b.made[1]=3;
            b.stock[1]=2;
            b.takings[1]=10;
            b.sold[1]=1;
            if (hours==ShopHours.Open) return b;
            b.visitTime=0;
            if (hours==ShopHours.Closed) { b.completed=day==1 ? 5 : 7; b.missed=b.completed-1; return b; }
            b.cash=25;
            b.sales=b.takings[1]=b.sold[1]=b.completed=b.lastPrice=0;
            b.lastSale=Bread.None;
            b.stock[1]=3;
            return b;
        }

        [Test]
        public void EveryOlderVersionIsImportedIntoAnEmptySeasonThatStartsTomorrow()
        {
            foreach(int version in new[] {1,2,3,4})
            foreach(int day in new[] {1,7,10,13,31,1000})
            foreach(ShopHours hours in Enum.GetValues(typeof(ShopHours)))
            {
                var b=version==1 ? First(day,hours) : Record(version,day,hours);
                var was=Read(b);
                string at=$"version {version}, day {day}, {hours}";
                Assert.That(BakeryBusiness.TryRestore(b,out var s),at);
                Assert.That(Read(b),Is.EqualTo(was),"Import wrote into the old record: "+at);
                Assert.That(b.version==version && s.Day==day && s.Hours==hours && s.Cash==b.cash && s.Sales==b.sales,at);
                Untouched(s.Snapshot());
                Assert.That(!s.Modern && !s.Seasoned && s.MarketSlot<0 && !s.CriticDay && !s.RentDay && !s.OvenTrouble,at);
                Assert.That(Gap(s.Snapshot(),Resume(s.Snapshot()).Snapshot()),Is.Null,at);
                if (hours==ShopHours.Preparing) Assert.That(s.Open(),at);
                s.Advance(BakeryBusiness.ServiceMs);
                Assert.That(s.SeasonBook.days==0 && s.Career.served==0 && s.Buzz==0 && s.RentPaid+s.Arrears==0,at);
                Assert.That(s.Tomorrow() && s.Modern && s.Seasoned==day>=7 && s.SeasonBook.days==0,at);
                s=Resume(s.Snapshot());
                if (!s.CanOpen) Assert.That(s.Refill(Bread.Loaf,1),at);
                Assert.That(s.Open(),at);
                s.Advance(BakeryBusiness.ServiceMs);
                Assert.That(Resume(s.Snapshot()).SeasonBook.days,Is.EqualTo(1),at);
            }
        }

        [Test]
        public void AnOldSaveBringsNoSeasonOfItsOwn()
        {
            // The text of a version 4 save may have been edited by hand to hold the new fields.
            var b=Record(4,20,ShopHours.Closed);
            b.since=1;
            b.ledger.vip=2;
            b.ledger.gifted=true;
            b.ledger.verdict=Verdict.Praise;
            b.ledger.party=PartyOrder.Served;
            b.ledger.bargain=Bread.Cheese;
            b.ledger.season=new SeasonJournal {sales=9000,profit=9000,guests=10,days=10,best=900,praise=1};
            b.ledger.history=new CareerJournal {income=90000,served=1500,golden=200,praise=5,parties=5,rents=0,bestGrade=4};
            Untouched(Resume(b).Snapshot());
        }

        [Test]
        public void ANewerOrNonsenseVersionIsRefusedAndLeftAlone()
        {
            Assert.That(ShopBook.Version,Is.EqualTo(5));
            foreach(int version in new[] {6,7,int.MaxValue,0,-1,int.MinValue})
            {
                var b=Record(4,12,ShopHours.Open);
                b.version=version;
                var was=Read(b);
                Assert.That(!BakeryBusiness.TryRestore(b,out var s) && s==null,"version "+version);
                Assert.That(Read(b),Is.EqualTo(was));
            }
        }

        // Edits one field of a valid save at a time and lists the edits that were let in.
        sealed class Forger
        {
            readonly ShopBook valid;
            readonly string name;
            readonly List<string> passed;
            public Forger(string name,BakeryBusiness shop,List<string> passed)
            {
                valid=shop.Snapshot();
                this.name=name;
                this.passed=passed;
                Assert.That(BakeryBusiness.TryRestore(valid,out _),name);
            }
            public void Try(string what,Action<ShopBook> edit)
            {
                var bad=valid.Copy();
                edit(bad);
                Assert.That(Gap(valid,bad),Is.Not.Null,"Nothing was edited: "+what);
                var was=Read(bad);
                if (BakeryBusiness.TryRestore(bad,out var s)) passed.Add(name+": "+what);
                else Assert.That(s,Is.Null);
                Assert.That(Read(bad),Is.EqualTo(was),"A failed load wrote into its input: "+what);
            }
            public void Each(string field,Action<ShopBook,int> set,params int[] values)
            {
                foreach(int v in values) Try(field+"="+v,b => set(b,v));
            }
            // The two ends of every number that version 4 did not have. A structure is
            // read, changed and put back.
            public void Extremes(Type type,string path,bool added,Func<ShopBook,object> open,Action<ShopBook,object> close)
            {
                foreach(var field in Fields(type))
                {
                    var kind=field.FieldType;
                    bool late=added || !four.Contains(field.Name);
                    void Set(ShopBook b,object v)
                    {
                        var holder=open(b);
                        field.SetValue(holder,v);
                        close(b,holder);
                    }
                    if (kind.IsArray || kind==typeof(bool)) continue;
                    if (!kind.IsPrimitive && !kind.IsEnum)
                        Extremes(kind,path+field.Name+".",late,b => field.GetValue(open(b)),Set);
                    else if (late)
                        foreach(object v in kind==typeof(long) ? new object[] {long.MinValue,long.MaxValue} : new object[] {int.MinValue,int.MaxValue})
                            Try(path+field.Name+"="+v,b => Set(b,kind.IsEnum ? Enum.ToObject(kind,v) : v));
                }
            }
        }

        static BakeryBusiness Shop(int day,Action<ShopBook> edit=null)
        {
            var b=new ShopBook {day=day,cash=4000,opening=4000,floor=2,staff=2};
            edit?.Invoke(b);
            return Resume(b);
        }
        static BakeryBusiness Closed(int day,Action<ShopBook> edit=null)
        {
            var s=Shop(day,edit);
            Assert.That(s.Buy(Packs(Bread.Loaf,3)) && s.Open());
            s.Advance(BakeryBusiness.ServiceMs);
            return s;
        }

        [Test]
        public void EveryNewFieldRefusesAValueNoShopCanHave()
        {
            var passed=new List<string>();
            var states=new Dictionary<string,BakeryBusiness>
            {
                ["first morning"]=new BakeryBusiness(), ["day 9"]=Shop(9), ["day 10"]=Shop(10), ["day 12"]=Shop(12),
                ["day 13"]=Shop(13), ["closed day 6"]=Closed(6), ["closed day 20"]=Closed(20), ["closed day 30"]=Closed(30),
                ["day 31"]=Shop(31), ["just imported"]=Resume(Record(4,40,ShopHours.Open))
            };
            foreach(var state in states)
            {
                var f=new Forger(state.Key,state.Value,passed);
                f.Extremes(typeof(ShopBook),"",false,b => b,(b,v) => {});
                f.Each("since",(b,v)=>b.since=v,-1,0,state.Value.Day+2);
                f.Each("marketUnits",(b,v)=>b.ledger.marketUnits=v,-1);
                f.Each("repair",(b,v)=>b.ledger.repair=v,-1,1);
                f.Each("rentPaid",(b,v)=>b.ledger.rentPaid=v,-1);
                f.Each("vip",(b,v)=>b.ledger.vip=v,-3,3);
                f.Each("verdict",(b,v)=>b.ledger.verdict=(Verdict)v,-1,4);
                f.Each("party",(b,v)=>b.ledger.party=(PartyOrder)v,-1,4);
                f.Each("bargain",(b,v)=>b.ledger.bargain=(Bread)v,-1,3,10);
                f.Each("season.sales",(b,v)=>b.ledger.season.sales=v,-1);
                f.Each("season.guests",(b,v)=>b.ledger.season.guests=v,-1);
                f.Each("season.days",(b,v)=>b.ledger.season.days=v,-1,31);
                f.Each("season.best",(b,v)=>b.ledger.season.best=v,-1);
                f.Each("season.praise",(b,v)=>b.ledger.season.praise=v,-1,4);
                f.Each("season.grade",(b,v)=>b.ledger.season.grade=v,-1,5);
                f.Each("history.income",(b,v)=>b.ledger.history.income=v,-1);
                f.Each("history.bestSales",(b,v)=>b.ledger.history.bestSales=v,-1);
                f.Each("history.served",(b,v)=>b.ledger.history.served=v,-1);
                f.Each("history.golden",(b,v)=>b.ledger.history.golden=v,-1);
                f.Each("history.clean",(b,v)=>b.ledger.history.clean=v,-1);
                f.Each("history.praise",(b,v)=>b.ledger.history.praise=v,-1);
                f.Each("history.parties",(b,v)=>b.ledger.history.parties=v,-1);
                f.Each("history.rents",(b,v)=>b.ledger.history.rents=v,-1,3);
                f.Each("history.seasons",(b,v)=>b.ledger.history.seasons=v,-1,2);
                f.Each("history.lastGrade",(b,v)=>b.ledger.history.lastGrade=v,-1,5);
                f.Each("history.bestGrade",(b,v)=>b.ledger.history.bestGrade=v,-1,5);
                f.Each("history.arrears",(b,v)=>b.ledger.history.arrears=v,-1);
                f.Each("goals.gifts",(b,v)=>b.ledger.goals.gifts=v,-20,20);
                f.Each("note.gift",(b,v)=>b.ledger.note.gift=v,-20,7,20,320);
            }
            new Forger("just imported",states["just imported"],passed).Try("gifted",b => b.ledger.gifted=true);
            Assert.That(passed,Is.Empty,string.Join("\n",passed));
        }

        // The till is made to agree, so that nothing but the rule itself can refuse the edit.
        [Test]
        public void TheDateAndTheShopDecideWhatCanHaveHappened()
        {
            var passed=new List<string>();
            var f=new Forger("a day without a market",Shop(9),passed);
            f.Try("units",b => b.ledger.marketUnits=1);
            f.Try("repair",b => { b.ledger.repair=60; b.cash-=60; });
            f.Try("party",b => b.ledger.party=PartyOrder.Booked);
            f.Try("arrears",b => b.ledger.history.arrears=100);
            f.Try("rent before opening",b => { b.ledger.rentPaid=100; b.cash-=100; });

            f=new Forger("milk day",Shop(10),passed);
            f.Try("a rebate without a purchase",b => { b.ledger.marketUnits=40; b.cash+=80; });
            var market=Shop(10);
            Assert.That(market.BuySupply(IngredientStock.Milk,50) && market.MarketUnits==40);
            f=new Forger("milk day",market,passed);
            f.Try("the forty-first unit",b => { b.ledger.marketUnits=41; b.cash+=2; });
            f.Try("a verdict before opening",b => b.ledger.verdict=Verdict.Praise);
            f.Try("a price tag before opening",b => b.ledger.bargain=Bread.Loaf);

            f=new Forger("picnic",Shop(12),passed);
            f.Try("served before opening",b => b.ledger.party=PartyOrder.Served);
            f.Try("failed before opening",b => b.ledger.party=PartyOrder.Failed);
            f=new Forger("closed picnic",Closed(12),passed);
            f.Try("still booked",b => b.ledger.party=PartyOrder.Booked);
            f.Try("served without three loaves",b => b.ledger.party=PartyOrder.Served);

            f=new Forger("worn element",Shop(13),passed);
            f.Try("half a repair",b => { b.ledger.repair=30; b.cash-=30; });
            f.Try("the fee of a later season",b => { b.ledger.repair=120; b.cash-=120; });

            f=new Forger("closed day 20",Closed(20),passed);
            f.Try("rent before any was due",b => { b.ledger.rentPaid=100; b.cash-=100; });
            f.Try("a grade in the middle of a season",b => b.ledger.season.grade=b.ledger.history.lastGrade=b.ledger.history.bestGrade=2);
            f.Try("the grade of a season still running",b => b.ledger.history.lastGrade=b.ledger.history.bestGrade=2);
            f.Try("a visit by nobody",b => { b.ledger.vip=1; b.ledger.reputation++; b.ledger.reputationChange++; });
            f=new Forger("imported in the second season",Shop(41,b => b.since=41),passed);
            f.Try("the grade of a season before the update",b => b.ledger.history.lastGrade=b.ledger.history.bestGrade=2);
            f=new Forger("closed first week",Closed(6),passed);
            f.Try("a verdict",b => b.ledger.verdict=Verdict.Fair);
            f.Try("rent",b => { b.ledger.rentPaid=100; b.cash-=100; });

            // The till holds 850G of the 2,400G rent.
            f=new Forger("closed day 30",Closed(30,b => b.cash=b.opening=1000),passed);
            f.Try("another grade",b => b.ledger.season.grade=b.ledger.history.lastGrade=b.ledger.history.bestGrade=4);
            f.Try("the debt is gone",b => b.ledger.history.arrears=0);
            Assert.That(passed,Is.Empty,string.Join("\n",passed));
        }

        // Prizes are read from these totals at the next close, so a season that never
        // ended or clean days from before the update would be money.
        [Test]
        public void NoPrizeCanBeBackedByATimeThatHasNotPassed()
        {
            var passed=new List<string>();
            var f=new Forger("day 9",Shop(9),passed);
            f.Try("a grade before the first season ended",b => b.ledger.history.bestGrade=4);
            f.Try("a best season before the first ended",b => b.ledger.history.income=b.ledger.history.bestSales=60000);
            f=new Forger("imported yesterday",Shop(20,b => b.since=20),passed);
            f.Try("clean days before the update",b => b.ledger.history.clean=14);
            f.Try("the prize for two clean weeks",b =>
            {
                b.ledger.goals.career|=1<<(int)Milestone.Clean14;
                b.ledger.goals.pending+=BakeryBusiness.CareerPrize(Milestone.Clean14);
            });
            foreach(var state in new[] {Shop(9),Closed(12)})
                foreach(Milestone item in Enum.GetValues(typeof(Milestone)))
                    if (item>=Milestone.FirstGolden)
                        new Forger("day "+state.Day,state,passed).Try("the prize "+item,b =>
                        {
                            b.ledger.goals.career|=1<<(int)item;
                            b.ledger.goals.pending+=BakeryBusiness.CareerPrize(item);
                        });
            Assert.That(passed,Is.Empty,string.Join("\n",passed));
        }

        // The old rules knew four prizes. A version 4 save with a fifth was never written.
        [Test]
        public void AVersionFourSaveCannotHoldAPrizeOfVersionFive()
        {
            var passed=new List<string>();
            foreach(Milestone item in Enum.GetValues(typeof(Milestone)))
            {
                if (item<Milestone.FirstGolden) continue;
                var b=AsOld(Resume(Old(20,96)).Snapshot());
                b.ledger.goals.career|=1<<(int)item;
                b.ledger.goals.pending+=BakeryBusiness.CareerPrize(item);
                var was=Read(b);
                if (BakeryBusiness.TryRestore(b,out _)) passed.Add(item.ToString());
                Assert.That(Read(b),Is.EqualTo(was));
            }
            Assert.That(passed,Is.Empty,string.Join(", ",passed));
        }

        // What the random owners below have met. A rule nobody met was not tested.
        sealed class Sights
        {
            readonly Dictionary<string,int> seen=new Dictionary<string,int>();
            public void Note(string what,bool met=true)
            {
                seen.TryGetValue(what,out int n);
                seen[what]=n+(met ? 1 : 0);
            }
            public string Missing()
            {
                var gone=new List<string>();
                foreach(var s in seen) if (s.Value==0) gone.Add(s.Key);
                return string.Join(", ",gone);
            }
            public override string ToString()
            {
                var all=new List<string>();
                foreach(var s in seen) all.Add(s.Key+" "+s.Value);
                return string.Join(", ",all);
            }
        }

        static BakeryBusiness Start(int seed)
        {
            int day=1+seed*7%40;
            var rich=new ShopBook {cash=60000,opening=60000,floor=2,staff=2,branches=2,equipment=7,unlocked=8+16+32+64};
            switch(seed%8)
            {
                case 0: return new BakeryBusiness();
                case 1: return Resume(Old(day,20+seed%80));
                case 2: rich.ledger.reputation=90; return Resume(rich);
                case 3: return Resume(Record(seed%16<8 ? 2 : 3,day,(ShopHours)(seed/8%3)));
                case 4: rich.day=rich.since=day; rich.ledger.reputation=97; return Resume(rich);
                // Large rooms and an empty till: the rent cannot be paid.
                case 5: return Resume(new ShopBook {cash=300,opening=300,floor=2,staff=1,day=18});
                case 6: return Resume(First(1+3*(seed%5),(ShopHours)(seed/8%3)));
                // Twenty good days behind it: the season can still end with an A.
                default:
                    rich.ledger.reputation=62;
                    rich.day=21;
                    rich.ledger.season=new SeasonJournal {days=20,sales=30000,profit=15000,best=2000,guests=300};
                    rich.ledger.history.income=30000;
                    rich.ledger.history.served=300;
                    return Resume(rich);
            }
        }

        // The cash, the stock and the units, each from its own side of the book.
        static string Unbalanced(BakeryBusiness s,ShopBook b)
        {
            long till=(long)s.Opening+s.Sales+s.Refunded+s.Collected-s.Ordered-s.Purchases-b.ledger.wages-s.MarketGap-s.RepairPaid-s.RentPaid;
            if (till!=s.Cash) return $"cash {s.Cash}, book {till}";
            if ((long)b.openingPantry+s.Ordered!=(long)s.PantryValue+s.Materials+s.WasteCost) return "stock value";
            int party=s.PartyState==PartyOrder.Served ? BakeryBusiness.PartySize-1 : 0;
            if (s.UnitsSold!=s.Served+party+s.Shipped+s.TableGuests+s.AwaySold) return "units sold";
            if (s.Customers!=s.Served+s.TableGuests) return "customers";
            int takings=s.ServiceTips;
            foreach(var r in BakeryMenu.All)
            {
                takings+=s.Revenue(r.Id);
                if (s.Hours!=ShopHours.Closed && s.Made(r.Id)!=s.Stock(r.Id)+s.Sold(r.Id)) return "made "+r.Id;
            }
            if (takings!=s.Sales) return "takings";
            int extras=s.FarmCredit-s.MarketGap-s.RepairPaid;
            return s.Extras!=extras || s.Profit!=s.Sales+extras-s.Materials-s.WasteCost-s.Wages ? "profit" : null;
        }

        [Test]
        public void EverySnapshotOfSixtyFourRandomShopsLoadsBackIdentically()
        {
            var faults=new List<string>();
            var sights=new Sights();
            int actions=0;
            for(int seed=0;seed<64;seed++)
            {
                string fault=null;
                var owner=new Owner(Start(seed),(uint)seed+1,seed%8==5 ? 15 : 70+seed%4*10,(o,what)=>
                {
                    actions++;
                    var s=o.shop;
                    var b=s.Snapshot();
                    fault=!BakeryBusiness.TryRestore(b,out var twin) ? "refused" : Gap(b,twin.Snapshot()) ?? Unbalanced(s,b);
                    if (fault!=null) throw new OperationCanceledException($"seed {seed}, day {s.Day} {s.Hours} at {s.Elapsed} ms, after \"{what}\": {fault}");
                    Look(s,sights);
                    // Play on from the loaded shop as often as from the running one.
                    if (o.Roll(2)==0) o.shop=twin;
                });
                try
                {
                    for(int day=seed==2 ? 135 : 45;day>0;day--)
                    {
                        owner.Morning();
                        Assert.That(owner.shop.Hours,Is.Not.EqualTo(ShopHours.Preparing),$"seed {seed}: no way to open on day {owner.shop.Day}");
                        owner.Service();
                        owner.Evening();
                        Turn(owner.shop,sights);
                        Assert.That(owner.shop.Tomorrow());
                    }
                }
                catch(OperationCanceledException e) { faults.Add(e.Message); }
            }
            TestContext.WriteLine(actions+" actions; "+sights);
            Assert.That(faults,Is.Empty,string.Join("\n",faults));
            Assert.That(sights.Missing(),Is.Empty);
        }

        static void Look(BakeryBusiness s,Sights seen)
        {
            seen.Note("slow tray",s.Oven(0).duration%1000!=0);
            seen.Note("both ovens",!s.Oven(0).Empty && !s.Oven(1).Empty);
            seen.Note("order of three waiting",s.WillLeave && s.OrderSize(s.Completed)>1);
        }
        static void Turn(BakeryBusiness s,Sights seen)
        {
            seen.Note("full discount",s.MarketUnits==BakeryBusiness.MarketLimit && s.MarketGap<0);
            seen.Note("surcharge",s.MarketGap>0);
            seen.Note("repair",s.RepairPaid>0);
            seen.Note("trouble all day",s.OvenTrouble);
            seen.Note("party served",s.PartyState==PartyOrder.Served);
            seen.Note("party failed",s.PartyState==PartyOrder.Failed);
            seen.Note("party declined",s.PartyOffered && s.PartyState==PartyOrder.None);
            foreach(Verdict v in Enum.GetValues(typeof(Verdict))) seen.Note("verdict "+v,s.Seasoned && s.TodaysVerdict==v);
            seen.Note("vip pleased",s.VipMood>0);
            seen.Note("vip lost",s.VipMood<0);
            seen.Note("rent paid",s.RentDay && s.RentPaid>0 && s.Arrears==0);
            seen.Note("rent waived",s.RentDay && s.RentPaid==0 && s.Arrears==0);
            seen.Note("arrears",s.Arrears>0);
            seen.Note("arrears collected",!s.RentDay && s.RentPaid>0);
            for(int grade=BakeryBusiness.GradeC;grade<=BakeryBusiness.GradeA;grade++) seen.Note("grade "+grade,s.SeasonBook.grade==grade);
            seen.Note("third season",s.Season>=3);
            seen.Note("gift",s.Snapshot().ledger.gifted);
            seen.Note("consignment",s.AwaySold>0);
            seen.Note("plates",s.TableGuests>0);
            seen.Note("set of three",s.Seasoned && s.FurnitureSet==3);
            seen.Note("shipments",s.Shipped>0);
            seen.Note("golden",s.GoldenSales>0);
            seen.Note("claim",s.Collected>0);
            seen.Note("extension",s.Expanded);
        }
    }
}
